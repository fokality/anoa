#!/usr/bin/env python3
"""Scrub recorded Buffalo router responses for use as public test fixtures.

Usage: python3 -I scrub.py [fixtures-raw] [fixtures]

Copies every file from the raw folder to the output folder, keeping the EUC-JP
encoding, and replaces identifying or secret data:
  - MAC addresses: OUI kept, last 3 bytes replaced deterministically (keyed with a
    private random salt in <raw>/.scrub-salt, so fakes can't be brute-forced back).
    EUI-64 interface IDs in IPv6 addresses are rewritten the same way.
  - Host/client names -> device-01, device-02, ... (consistent everywhere).
    AirStation names (AP + 12 hex) -> AP000000000000, AP000000000001, ...
  - ISP IPv6 /56 (read from <raw>/.scrub-isp-prefix, never hard-coded here), subnet xx
    -> 2001:db8:0:(1 + xx); other public IPv6 ->
    2001:db8:ffff::N; public IPv4 -> 203.0.113.N. Private ranges, 1.1.1.1 and
    1.0.0.1 are kept.
  - Secret-looking values (keys, PSKs, passphrases, passwords, PINs, usernames) ->
    same-length "dummy-secret..." filler. SSIDs -> generic names.
  - RSA public key in cgi_rsa.js -> a freshly generated key of the same size.
  - Page tokens in the data-URI spacer image -> 123456789-style dummies.
  - cgi_log_disp.js: only the newest 300 log entries are kept.
manifest.json is copied and its byte counts are updated.
"""
import base64, hashlib, hmac, ipaddress, json, os, re, secrets, shutil, subprocess, sys

RAW = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures-raw")
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures")
ENC = "euc_jp"
KEEP_V4 = {"1.1.1.1", "1.0.0.1"}
LOG_KEEP = 300

salt_file = os.path.join(RAW, ".scrub-salt")
if not os.path.exists(salt_file):
    with open(salt_file, "w") as f:
        f.write(secrets.token_hex(32))
SALT = open(salt_file).read().strip().encode()


def read(path):
    return open(path, "rb").read().decode(ENC, errors="surrogateescape")


# ---------- MAC addresses ----------
MAC_RE = re.compile(r"(?<![0-9A-Fa-f:])([0-9A-Fa-f]{2})([:-])([0-9A-Fa-f]{2})\2([0-9A-Fa-f]{2})\2([0-9A-Fa-f]{2})\2([0-9A-Fa-f]{2})\2([0-9A-Fa-f]{2})(?![0-9A-Fa-f:])")


def fake_tail(tail_hex):
    """3 real bytes (hex, upper) -> 3 fake bytes, keyed by the salt."""
    return hmac.new(SALT, tail_hex.upper().encode(), hashlib.sha256).hexdigest()[:6].upper()


def fake_mac_bytes(b):
    """6 bytes -> 6 bytes, OUI kept."""
    t = fake_tail(b[3:].hex())
    return b[:3] + bytes.fromhex(t)


def sub_mac(m):
    g = m.groups()
    sep = g[1]
    octets = [g[0]] + list(g[2:])
    t = fake_tail("".join(octets[3:]))
    new = octets[:3] + [t[0:2], t[2:4], t[4:6]]
    lower = all(o == o.lower() for o in octets) and any(c.isalpha() for c in "".join(octets))
    new = [o.lower() if lower else o.upper() for o in new]
    return sep.join(new)


# ---------- IP addresses ----------
_isp_file = os.path.join(RAW, ".scrub-isp-prefix")  # one line, e.g. 2001:db8:aa:bb00::/56
ISP56 = ipaddress.ip_network(open(_isp_file).read().strip()) if os.path.exists(_isp_file) else None
v4_map, v6_map = {}, {}


def scrub_iid(addr):
    """Rewrite an EUI-64 interface ID (xx:xx:xx:ff:fe:xx:xx:xx) using the MAC mapping."""
    p = addr.packed
    iid = p[8:]
    if iid[3:5] != b"\xff\xfe":
        return addr
    mac = bytes([iid[0] ^ 0x02]) + iid[1:3] + iid[5:8]
    f = fake_mac_bytes(mac)
    new_iid = bytes([f[0] ^ 0x02]) + f[1:3] + b"\xff\xfe" + f[3:6]
    return ipaddress.IPv6Address(p[:8] + new_iid)


def map_v6(a):
    a = scrub_iid(a)
    if ISP56 is not None and a in ISP56:
        p = bytearray(a.packed)
        sub = p[7]  # the 8 bits below the /56
        new_prefix = ipaddress.IPv6Address("2001:db8:0:%x::" % (1 + sub)).packed[:8]
        return ipaddress.IPv6Address(bytes(new_prefix) + bytes(p[8:]))
    if a.is_global and a not in ipaddress.ip_network("2001:db8::/32"):
        key = str(a)
        if key not in v6_map:
            v6_map[key] = ipaddress.IPv6Address("2001:db8:ffff::%x" % (len(v6_map) + 1))
        return v6_map[key]
    return a


V6_RE = re.compile(r"(?<![0-9A-Za-z:.])([0-9A-Fa-f]{0,4}(?::[0-9A-Fa-f]{0,4}){2,7})(/\d{1,3})?(?![0-9A-Za-z:])")


def sub_v6(m):
    s, plen = m.group(1), m.group(2) or ""
    if s.count(":") < 7 and "::" not in s:
        return m.group(0)  # times like 26:54:52, MAC fragments etc.
    try:
        a = ipaddress.IPv6Address(s)
    except ValueError:
        return m.group(0)
    n = map_v6(a)
    if n == a:
        return m.group(0)
    out = str(n)
    if s.isupper():
        out = out.upper()
    return out + plen


V4_RE = re.compile(r"(?<![0-9.])(\d{1,3}(?:\.\d{1,3}){3})(?![0-9]|\.\d)")


def sub_v4(m):
    s = m.group(1)
    try:
        a = ipaddress.IPv4Address(s)
    except ValueError:
        return s
    if s in KEEP_V4 or not a.is_global:
        return s
    if s not in v4_map:
        v4_map[s] = "203.0.113.%d" % (len(v4_map) + 1)
    return v4_map[s]


# Bare EUI-64 interface IDs such as interface_id = "0211:22FF:FE33:4455"
IID_RE = re.compile(r"(?<![0-9A-Fa-f:])([0-9A-Fa-f]{1,4}):([0-9A-Fa-f]{2})(ff):(fe)([0-9A-Fa-f]{2}):([0-9A-Fa-f]{1,4})(?![0-9A-Fa-f:])", re.I)


def sub_iid(m):
    iid = bytes.fromhex(m.group(1).zfill(4) + m.group(2) + "fffe" + m.group(5) + m.group(6).zfill(4))
    a = scrub_iid(ipaddress.IPv6Address(b"\xfe\x80" + b"\0" * 6 + iid))
    g = str(a.exploded).split(":")[4:]
    out = ":".join(x.lstrip("0") or "0" for x in g)
    return out.upper() if m.group(3).isupper() else out


# Short MAC tails in default SSIDs: Buffalo-2G-ABCD, Guest-ABCD
SSID_TAIL_RE = re.compile(r"\b((?:Buffalo-[0-9A-Z]+|Guest)-)[0-9A-F]{4}\b")

# ---------- names ----------
AP_RE = re.compile(r"\bAP[0-9A-F]{12}\b")
ap_map = {}


def sub_ap(m):
    if m.group(0) not in ap_map:
        ap_map[m.group(0)] = "AP%012d" % len(ap_map)
    return ap_map[m.group(0)]


def collect_names(texts):
    names = []
    for t in texts:
        # getdevlist rows: [idx,"name","ip","mac",...]
        for m in re.finditer(r'\[\d+,"([^"]*)","[0-9.]*","', t):
            names.append(m.group(1))
        # 'name': '...' fields in easymesh dumps
        for m in re.finditer(r"'name':\s*'([^']*)'", t):
            names.append(m.group(1))
        # DHCP log lines: "... from|to|on <MAC> (<name>) via ..."
        for m in re.finditer(r"(?:[0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2} \(([^)]*)\)", t):
            names.append(m.group(1))
    out = []
    for n in names:
        if n and n not in ("Unknown", "unknown", "-") and not AP_RE.fullmatch(n) and n not in out:
            out.append(n)
    return out


# ---------- secrets ----------
SECRET_NAME = re.compile(r"key|psk|pass|pin|secret|pwd|username|wep", re.I)
NOT_SECRET = re.compile(r"interval|size|type|index|len|mode|enable|status|checkpass|keycode|^aoss_|_en$|support|method|rekey|keyformat|sel$", re.I)
SSID_NAME = re.compile(r"ssid|essid", re.I)
NOT_SSID = re.compile(r"enable|status|hide|isolation|nobssid|forwarding|default|_en$|interface", re.I)
ssid_map = {}


def dummy(n):
    base = "dummy-secret"
    return (base * (n // len(base) + 1))[:n]


def scrub_ssid(v):
    if not v:
        return v
    m = re.fullmatch(r"(Buffalo-[0-9A-Z]+-)[0-9A-F]{4}(.*)", v)
    if m:
        return m.group(1) + "0000" + m.group(2)
    if v not in ssid_map:
        ssid_map[v] = "ssid-%02d" % (len(ssid_map) + 1)
    return ssid_map[v]


def classify(name, ident=""):
    lab = name + " " + ident
    if SECRET_NAME.search(lab) and not NOT_SECRET.search(lab):
        return "secret"
    # SSID values: the ARC id ends in ESSID/_SSID, or (no id) the variable name says ssid
    if (re.search(r"(ESSID|_SSID)$", ident) or (not ident and SSID_NAME.search(name))) and not NOT_SSID.search(lab):
        return "ssid"
    return None


def scrub_value(kind, v):
    if kind == "secret":
        return dummy(len(v)) if v else v
    if kind == "ssid":
        return scrub_ssid(v)
    return v


# addCfg("name", "ARC_ID" | 0, "value" | HTML2str2("value"))
ADDCFG_RE = re.compile(r'(addCfg\(\s*"(?P<n>[^"]*)"\s*,\s*(?:"(?P<i>[^"]*)"|[0-9]+)\s*,\s*(?:HTML2str2\(\s*)?")(?P<v>[^"]*)(")')


def sub_addcfg2(m):
    kind = classify(m.group("n"), m.group("i") or "")
    return m.group(1) + scrub_value(kind, m.group("v")) + m.group(5) if kind else m.group(0)


VAR_RE = re.compile(r'(\bvar\s+(?P<n>[A-Za-z0-9_]+)\s*=\s*(?P<q>["\']))(?P<v>[^"\'\n]*)((?P=q))')


def sub_var(m):
    if m.group("n") in ("publicKey_base64",):
        return m.group(0)
    kind = classify(m.group("n"))
    return m.group(1) + scrub_value(kind, m.group("v")) + m.group(5) if kind else m.group(0)


# ---------- tokens and RSA ----------
IMG_RE = re.compile(r'(src\s*=\s*["\'])(data:[^"\']+)(["\'])', re.I)


def sub_token(m):
    uri = m.group(2)
    if len(uri) <= 78:
        return m.group(0)
    try:
        tok = base64.b64decode(uri[78:]).decode()
    except Exception:
        return m.group(0)
    fake = "".join(str((i + 1) % 10) for i in range(len(tok))) if tok.isdigit() else dummy(len(tok))
    return m.group(1) + uri[:78] + base64.b64encode(fake.encode()).decode() + m.group(3)


def fake_rsa(text):
    m = re.search(r'(publicKey_base64\s*=\s*")([^"]+)(")', text)
    if not m:
        return text
    pem = base64.b64decode(m.group(2)).decode()
    info = subprocess.run(["openssl", "pkey", "-pubin", "-noout", "-text"], input=pem.encode(), capture_output=True, check=True).stdout.decode()
    bits = int(re.search(r"\((\d+) bit\)", info).group(1))
    priv = subprocess.run(["openssl", "genrsa", str(bits)], capture_output=True, check=True).stdout
    pub = subprocess.run(["openssl", "rsa", "-pubout"], input=priv, capture_output=True, check=True).stdout.decode()
    if "\r\n" in pem:
        pub = pub.replace("\n", "\r\n")
    if not pem.endswith("\n"):
        pub = pub.rstrip("\r\n")
    return text[:m.start(2)] + base64.b64encode(pub.encode()).decode() + text[m.end(2):]


# ---------- log trimming ----------
LOG_ENTRY = re.compile(r'\["\d{4}/\d\d/\d\d [0-9:]+", "[^"]*", "(?:[^"\\]|\\.)*"\]')


def trim_log(text):
    ms = list(re.finditer(r"var syslog\s*=\s*\[", text))  # the live one is last; an older one sits in a comment
    m = ms[-1] if ms else None
    end = text.find("null];", m.end()) if m else -1
    if not m or end < 0:
        return text
    entries = LOG_ENTRY.findall(text[m.end():end])
    kept = entries[-LOG_KEEP:]
    return text[:m.end()] + " " + ", ".join(kept) + ",  " + text[end:]


# ---------- main ----------
def main():
    files = []
    for root, _, fs in os.walk(RAW):
        for f in fs:
            if f.startswith(".") or f == "manifest.json":
                continue
            files.append(os.path.relpath(os.path.join(root, f), RAW))
    files.sort()
    texts = {f: read(os.path.join(RAW, f)) for f in files}
    names = collect_names(texts.values())
    name_map = {n: "device-%02d" % (i + 1) for i, n in enumerate(names)}
    name_re = re.compile("|".join(r"(?<![A-Za-z0-9_-])" + re.escape(n) + r"(?![A-Za-z0-9_-])"
                                  for n in sorted(name_map, key=len, reverse=True))) if name_map else None

    if os.path.exists(OUT):
        shutil.rmtree(OUT)
    sizes = {}
    for f in files:
        t = texts[f]
        if f.endswith("cgi_log_disp.js"):
            t = trim_log(t)
        if f.endswith("cgi_rsa.js"):
            t = fake_rsa(t)
        t = IMG_RE.sub(sub_token, t)
        t = ADDCFG_RE.sub(sub_addcfg2, t)
        t = VAR_RE.sub(sub_var, t)
        t = AP_RE.sub(sub_ap, t)
        if name_re:
            t = name_re.sub(lambda m: name_map[m.group(0)], t)
        t = V6_RE.sub(sub_v6, t)   # before MACs: uses real bytes for EUI-64
        t = IID_RE.sub(sub_iid, t)
        t = SSID_TAIL_RE.sub(lambda m: m.group(1) + "0000", t)
        t = MAC_RE.sub(sub_mac, t)
        t = V4_RE.sub(sub_v4, t)
        dst = os.path.join(OUT, f)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        data = t.encode(ENC, errors="surrogateescape")
        open(dst, "wb").write(data)
        sizes[f] = len(data)

    mf = os.path.join(RAW, "manifest.json")
    if os.path.exists(mf):
        man = json.load(open(mf))
        for e in man:
            if e["file"] in sizes:
                e["bytes"] = sizes[e["file"]]
        man = [e for e in man if e["file"] in sizes]
        json.dump(man, open(os.path.join(OUT, "manifest.json"), "w"), indent=2)

    print(f"scrubbed {len(files)} files -> {OUT}")
    print(f"names mapped: {len(name_map)}, AP names: {len(ap_map)}, SSIDs: {len(ssid_map)}, "
          f"public IPv4: {len(v4_map)}, other public IPv6: {len(v6_map)}")


if __name__ == "__main__":
    main()
