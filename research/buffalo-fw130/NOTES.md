# Buffalo WNR-5400XE6P fw 1.30: login, token and session notes

These notes come from reading the saved files (`login.html`, `global.js`, `jsencrypt.js`,
`common.js`, `cookiectrl.js`) and from a few unauthenticated GETs made on 2026-11-27. No
login has been attempted yet. Keys and tokens are deliberately not copied here.

The server header is `Arcadyan httpd 1.0`, so the firmware comes from Arcadyan. Pages are
EUC-JP.

## 1. Page token (`getToken()`)

`global.js` keeps `getToken()` in an obfuscated string, `var enkripsi = "..."`. At load time
it is base64-decoded, every character is XORed with `3`, the result is passed through
`unescape()`, and the text is injected as a `<script>`. Decoded, it is:

```js
function getToken(){
  var objs = document.getElementsByTagName("img");
  for (var i = 0; i < objs.length; i++) {
    var x = objs[i].src;
    if (x.indexOf("data:") == 0) return ArcBase.decode(x.substring(78));
  }
  return "";
}
```

- The token is hidden inside the **first `<img>` whose `src` is a `data:` URI**. Every page
  has a 1x1 transparent GIF of the form `data:image/gif;base64,<56 fixed chars><token as base64>`.
  Characters 0 to 77 are the fixed prefix, and the rest is the token as base64.
- `ArcBase` is plain base64 followed by a UTF-8 decode. The token seen was 9 decimal digits.
- Each page load gets its own token. A token can be used more than once, for example the
  same token fetched `cgi_login.js` twice in a row.
- The token also acts as the AES-256-CBC key (IV of zeros) in `do_encode` / `do_decode`.
  Those are used for some encrypted form values on settings pages, so Anoa doesn't need them
  in v1.

### Data-file URLs

`URLToken(url)` adds `_tn=<token>` and `_t=<Date.now() ms>`. jQuery's `cache:false` adds
`_=<ms>` on AJAX calls. The CGI list for a page comes from that page's inline
`var CGIs = [...]`, and each entry is loaded as `/cgi/cgi_<name>.js?_tn=..&_t=..`.

**The server also requires a `Referer` header.** Without one it returns 404 with an empty
body, even with a valid token. With `Referer: http://192.168.11.1/<page>.html` it returns 200,
whether or not `_=` is present. Tested on `/cgi/cgi_login.js` before logging in.

So a client must:
1. GET the page HTML (for example `info.html`) and read the token from the data-URI image.
2. Read the `CGIs` array from the page.
3. GET `/cgi/cgi_<name>.js?_tn=<token>&_t=<ms>&_=<ms>`, with `Referer` set to the page URL.

## 2. Login flow

On `login.html`, `var CGIs=["login","rsa"]` loads two data files before login:

- `cgi_login.js`: `switch_mode`, `wst_enabled` and `wst_connecting`. If the router isn't a
  bridge and WPS/"wst" is connecting, the page goes to `wst_waiting.html` instead of
  submitting.
- `cgi_rsa.js`: `var publicKey_base64 = "..."`, `publicKey = ArcBase.decode(publicKey_base64)`
  (a PEM public key), and the function that encrypts the password:
  ```js
  function encode(str){ rsa.setPublicKey(publicKey); return rsa.encrypt(str); }
  ```
  `rsa` is a global `JSEncrypt` instance from `jsencrypt.js`. `encrypt()` is RSA with
  PKCS#1 v1.5 padding over the UTF-8 bytes of the string, and returns base64. Padding is
  random, so the result differs each time.

`handleSubmitOnClick()` fills a hidden form and POSTs it to `/login.cgi`
(`application/x-www-form-urlencoded`):

| Field | Value |
|---|---|
| `name` | username, **plain text** (not encrypted) |
| `pws` | `encode(password)`: RSA PKCS#1 v1.5, base64. Only the password is encrypted |
| `url` | next page: `/` normally, or `advanced.html?req=<page>` if a `url` cookie names a page. Cookies `auto_detect_*` have their own handling |
| `mobile` | `1` or `0` (the "mobile view" checkbox, also remembered in the `mobile` cookie) |
| `httoken` | `getToken()` of the **login page itself** |
| `i_filter_*` (6 fields) | disabled in the normal case, so they aren't sent |

Response: it can't be told from the code. Presumably a 302 to `url` on success and back to
`login.html` (maybe with an error flag) on failure. The first test client prints the status code,
`Location` and cookie **names** to find out.

Cookies: `login.html` sets no cookies through HTTP headers. The page script only uses
`mobile` and `url`. **There may be no session cookie at all.** Arcadyan httpd often tracks
the session by client IP. If so, this matters a lot for the "two admin logins" question:
- a browser and Anoa on the **same host** would share one session;
- a login from **another IP** may replace the first session or be refused.

The first test client reports which cookies (names only) come back from `/login.cgi`.

## 3. Session expiry detection

- Any protected page (`/`, `advanced.html`, `info.html`, `logout.html` and so on) returns
  **302 to `/login.html`** when not logged in.
- `/js/login_state.js` is readable without a login and returns
  `auto_state.LOGIN = parseInt("0"|"1")`. The UI polls it (`detectLoginStatus` →
  `handleLoginTimeout`) and goes to `/` when it is 0. It's a cheap session check.
- `login.html` reloads itself every 5 minutes (`setTimeout(Refresh, 300000)`).
- Data files return **404 / empty** with a bad token or no Referer. When logged out they
  probably return a 302 or 404 too. The first test client treats a 302 to login, a 404 or an empty body
  as "session lost".

## 4. Logout

The logout URL isn't in the files saved so far. It is probably linked from the
`advanced.html` menu. `/logout.html` and `/logout.cgi` both return 302 to login when not
logged in, so they can't be told apart yet. After logging in, the first test client looks for
"logout" in `advanced.html` and uses only a GET URL it actually finds there.

## 5. Open questions for the dual-login test

1. Is the session tied to a cookie or to the client IP? (Check the login response.)
2. Does a second login from another device end the first one, or is it refused?
3. How long is the idle timeout? (`--watch` measures it.)

## 6. Confirmed on the real router (2026-11-27)

- **Login works** exactly as in section 2. `POST /login.cgi` returns **302 to `/`** and sets
  the session cookie **`as_session`**. So the session is tied to a cookie, not to the client IP.
- `/js/login_state.js` gives `LOGIN = 1` with the session cookie. A request **without** the
  cookie, made at the same moment, gets `LOGIN = 0`. So it reports only *this* client's session.
  Anoa can't use it to see whether a person is logged in to the stock UI.
- **Only one admin session at a time.** Confirmed on the real router: a new login ends the previous
  one. Anoa logging in will kick out a person using the stock UI, and the other way round.
- **Logout:** `logout.html` (a GET) is a stub page. Its `onload` POSTs `logout.cgi` with
  `httoken` (that page's own token). The first test client does the same: `POST /logout.cgi` returns
  302 to `/login.html`, and after it `LOGIN = 0`.
- **Data files** call `addCfg(name, id, value)`, `getCfg(name)` and `HTML2str2(s)` from
  `global.js`. Stubs for these three are enough to evaluate them in Jint. `info.html` loads
  `info, wan, pppoe, lan, lan_bridge, guest_port, eco, v6mig` (about 300 `addCfg` entries plus
  about 120 plain vars). `WanIP` is an `addCfg` entry, while `FirmwareVersion` and `wan_status`
  are plain vars.
- **`cgi_easymesh_show_device.js`** defines:
  - `dump_topology["topology information"][]`: mesh nodes `{id, parent_id, mac, ip, role, conn_type, rssi}`
  - `dump_client["topology client"][]`: clients `{mac, ip, dev_mac (the node it's on), type: wifi2|wifi5|wifi6|eth…, rssi}`.
    A client can appear twice, once wired and once Wi-Fi. The page then keeps the Wi-Fi row.
  - `getdevlist[][]`: `[?, name, ip, mac, mac2, …]` (20 columns), used for names
  - `getmodelname[][]`: `[mac, model]` per mesh node.
  Node MACs are matched on `mac.substring(2,16)`.
