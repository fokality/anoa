#!/usr/bin/env python3
"""Refresh the bundled MAC vendor list (src/Anoa.Core/Identify/oui.tsv.gz).

Source: the IEEE Registration Authority's public MA-L, MA-M and MA-S registries.
If standards-oui.ieee.org is unreachable, pass --npm to use the oui-data npm package
(the same IEEE data as JSON, BSD-2-Clause).

Output: gzip of "PREFIX<TAB>Organisation" lines, sorted, where PREFIX is 6, 7 or 9 hex digits.
Usage: python3 scripts/update-oui.py [--npm]
"""
import csv, gzip, io, json, pathlib, sys, tarfile, urllib.request

OUT = pathlib.Path(__file__).resolve().parent.parent / "src/Anoa.Core/Identify/oui.tsv.gz"
IEEE = ["https://standards-oui.ieee.org/oui/oui.csv",
        "https://standards-oui.ieee.org/oui28/mam.csv",
        "https://standards-oui.ieee.org/oui36/oui36.csv"]
NPM = "https://registry.npmjs.org/oui-data"


def fetch(url: str) -> bytes:
    req = urllib.request.Request(url, headers={"User-Agent": "anoa-oui-update"})
    with urllib.request.urlopen(req, timeout=60) as r:
        return r.read()


def from_ieee() -> dict[str, str]:
    out: dict[str, str] = {}
    for url in IEEE:
        for row in csv.DictReader(io.StringIO(fetch(url).decode("utf-8", "replace"))):
            out[row["Assignment"].strip().upper()] = row["Organization Name"]
    return out


def from_npm() -> dict[str, str]:
    meta = json.loads(fetch(NPM))
    tgz = fetch(meta["versions"][meta["dist-tags"]["latest"]]["dist"]["tarball"])
    with tarfile.open(fileobj=io.BytesIO(tgz)) as tar:
        data = json.load(tar.extractfile("package/index.json"))
    return {k.upper(): v.splitlines()[0] if v else "" for k, v in data.items()}


def main() -> None:
    entries = from_npm() if "--npm" in sys.argv else from_ieee()
    lines = sorted(f"{k}\t{' '.join(v.split())}" for k, v in entries.items()
                   if len(k) in (6, 7, 9) and v.strip() and "\t" not in k)
    body = ("\n".join(lines) + "\n").encode("utf-8")
    with open(OUT, "wb") as f, gzip.GzipFile(fileobj=f, mode="wb", compresslevel=9, mtime=0, filename="") as gz:
        gz.write(body)
    print(f"{len(lines)} prefixes -> {OUT} ({OUT.stat().st_size // 1024} KB)")


if __name__ == "__main__":
    main()
