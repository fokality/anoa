# How Anoa works

Anoa is a self-hosted dashboard for Buffalo AirStation routers. It reads the router on a schedule, keeps history in SQLite and shows it in a bilingual (English / 日本語) web UI with light and dark themes. It runs beside the router's own admin page rather than replacing it, and it is read-only: it never changes router settings.

The [README](../README.md) covers what Anoa does and how to run it. This page covers the design and the reasons behind it.

## Goals

- Show status, clients, logs and configuration more clearly than the stock admin page.
- Keep the **history** the router doesn't: when devices were online, signal over time, traffic, logs and configuration changes.
- Keep the load on the router low, with a short "boost" for troubleshooting.
- Be easy to run: one container and one `.env` file.
- Keep router-specific code in **connectors**, so other routers can be supported without touching the core.

Not goals, for now: changing router settings, replacing the firmware or admin page, and access from outside the LAN.

## How the Buffalo router serves its data (firmware 1.30)

The admin page has no JSON API. [research/buffalo-fw130/NOTES.md](../research/buffalo-fw130/NOTES.md) has the full protocol notes. In short:

- **Login:** the password is RSA-encrypted with the key from `/cgi/cgi_rsa.js` and posted to `/login.cgi`, which sets the `as_session` cookie. Pages are EUC-JP.
- **Data:** each page loads `/cgi/cgi_<name>.js?_tn=<token>`, which is JavaScript (`var x = ...;`), not JSON. The token is hidden in each page's 1×1 GIF, and the request needs a `Referer` for that page, or the router answers 404.
- **One admin session at a time.** A new login silently ends the previous one, from any device. The router reports only on the session that asks, so Anoa can't see whether someone else is logged in.

Main data files:

| File | Contents |
|---|---|
| `cgi_easymesh_show_device.js` | Every client and mesh node: name, IP, MAC, parent node, band, RSSI, PHY rate |
| `cgi_info.js` | WAN, LAN, IPv6, DNS, DHCP, firmware and mode, plus secrets such as Wi-Fi keys |
| `cgi_dhcps_lease.js` | DHCP leases (MAC, IP, time left) |
| `cgi_log_disp.js` | The router log, `date \t CATEGORY \t message` |
| `cgi_packet.js` | Packet and error counters per port and band (packets only, reset on reboot) |

Each mesh unit has its own admin login and reports signal only for the clients connected to it, so Anoa polls each unit.

## Architecture

```
┌──────────────── anoa container ────────────────┐
│  Collector (vendor-neutral)                    │
│   └─ IRouterConnector ◄── Buffalo / Demo       │
│            │                                   │
│            ▼                                   │
│  SQLite (/data/anoa.db) + retention job        │
│            │                                   │
│            ▼                                   │
│  ASP.NET Core minimal API (/api)               │
│   + the SolidJS dashboard (static files)       │
└────────────────────────────────────────────────┘
        ▲ HTTP (LAN)              ▲ HTTP (LAN)
     router(s)               browser on the LAN
```

- **Backend:** .NET 10, one process. The core (collector, storage, retention, API) knows nothing about any router brand.
- **Buffalo connector:** logs in the way the browser does, reads the page token, fetches the `cgi_*.js` files and evaluates them in **Jint**, an embedded JavaScript interpreter. That is sturdier than parsing them with regular expressions.
- **Frontend:** SolidJS, Vite and TypeScript, with uPlot for charts. Times are stored in UTC and shown in the browser's time zone.

### Connectors

A connector implements `IRouterConnector` from `Anoa.Connectors.Abstractions`. `OpenSessionAsync` logs in and returns an `IRouterSession`, which reads identity, status, clients, mesh nodes, counters, logs and configuration. Disposing the session logs out.

- Connectors map router data to shared models (client, mesh node, band, signal, counters, log entry). Vendor-specific values go in an `Extra` dictionary.
- A connector declares its **capabilities**, so the collector only asks for what the router supports and the UI hides the rest.
- Configuration varies too much between routers to normalise, so it is a tree of sections and key/value pairs. An optional `IConfigCatalogue` gives settings readable names, groups and notes. An optional `ILogInterpreter` turns log lines into events such as "joined 5 GHz Wi-Fi".
- Connectors flag secrets (Wi-Fi keys, PINs, passwords) so Anoa can mask them.
- Connectors are tested against recorded router responses with personal data scrubbed by [scrub.py](../research/buffalo-fw130/scrub.py).
- `ROUTER_TYPE` picks the connector. `demo` generates a home network for development and screenshots.

Connectors are built into the image for now. Loading third-party connectors at runtime may come later.

## The one-session problem

Because the router allows a single admin login, Anoa and a person using the stock admin page would keep logging each other out. Anoa deals with this in three ways:

- **Short sessions.** In normal mode Anoa logs in, reads and logs out on every poll, so it holds the session for a few seconds every few minutes.
- **Pause.** "Pause Anoa and open router admin" logs out, stops polling and opens the stock page. Polling resumes on its own after 15 minutes, so a forgotten pause doesn't stop history for good.
- **Takeover detection.** During boost Anoa keeps its session open. If the session is lost mid-poll, someone else has logged in, so Anoa pauses itself instead of logging straight back in.

## Polling

| Mode | Clients, status, counters | Logs and configuration |
|---|---|---|
| **Normal** (default) | every 3 minutes (1 to 15, set in the UI) | every 15 minutes |
| **Boost** | every 15 seconds | every minute |

Boost turns itself off after 30 minutes. Logs are read incrementally. When the router is unreachable, the collector backs off and the UI shows when data was last fresh. A device online for less than one interval may be missed, and DHCP and log events help fill those gaps.

## History and retention

| Data | First 31 days | After that |
|---|---|---|
| Client samples (online, signal, band, router) | every poll | hourly rollups for a year, then daily rollups kept for good |
| Packet counters | every poll | hourly, then daily |
| Configuration | stored only when it changes | kept |
| Router log | every line | routine debug lines (DHCP, NTP, NAT) deleted, the rest kept |
| Devices (MAC, names, first and last seen) | kept | kept |

The tidy-up runs hourly. A home network uses tens of MB a year.

## Security model

- Anoa is meant for the LAN only, so viewing needs no login.
- Secrets are stored but masked in the UI and API, including in configuration diffs.
- An optional `ANOA_ADMIN_PASSWORD` enables admin mode: an HttpOnly, SameSite=Strict cookie that ends after 30 minutes idle, with rate-limited, constant-time password checks. Admin mode reveals one secret at a time, and can show the router password next to the "open router admin" link.
- Router passwords live in `.env`, which is never committed.

## Possible later work

- Receiving the router's syslog for live log lines. Turning it on is a router setting, so it would be opt-in.
- Loading third-party connectors at runtime.
- An optional login for viewing.
- Carefully scoped write actions, behind admin mode.
