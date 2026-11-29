# HTTP API

Anoa serves a small JSON API under `/api`, used by the dashboard. It is meant for your LAN only and has no login, except the admin endpoints, which need admin mode (`ANOA_ADMIN_PASSWORD`).

| Endpoint | What it does |
|---|---|
| `GET /api/health` | Connector info and router admin URL |
| `GET /api/collector` | Mode (normal, boost, paused), interval, last and next poll |
| `POST /api/collector/pause?minutes=15` | Log out and stop polling, e.g. while using the router's own admin UI |
| `POST /api/collector/resume` | Back to normal polling, starting straight away |
| `POST /api/collector/boost?minutes=30` | Poll every 15 seconds for a while |
| `PUT /api/collector/interval?minutes=3` | Normal polling interval, 1 to 15 minutes |
| `GET /api/collector/polls` | Recent polls and their outcome |
| `GET /api/status`, `GET /api/devices` | Latest status and every device seen |
| `GET /api/overview` | Router, WAN/LAN/IPv6, mesh, client counts, collector state and recent notable log entries |
| `GET /api/clients?days=7` | Online clients plus those seen in the last N days. Each has a `hint`: the MAC's registered maker (from the bundled IEEE list; refresh it with `scripts/update-oui.py`) and a guess at what kind of device it is |
| `GET /api/clients/{mac}/history?hours=24` | Samples (band, signal, node), online periods, and connection history (runs on one router and band, and offline gaps) for one client |
| `PUT /api/clients/{mac}/nickname` | Set or clear (`{"nickname": null}`) a client's nickname. Naming a MAC seen only in the logs adds it as a device |
| `GET /api/map` | The network map: routers with their names and locations, devices online now and those seen in the last 31 days (under the router they were last on), and the upstream router when the WAN address is private |
| `GET /api/units` | The main router and each satellite: whether Anoa can log in (`Ok`, `NoPassword`, `Rejected`, `Unreachable`, …), the `.env` setting for its password, last poll and error |
| `GET /api/traffic?hours=24` | Packets per second per router and port (up to 288 buckets), with packet and error totals over the range |
| `PUT /api/mesh/{key}` | Set or clear a router's name and location (`{"name": "Main", "location": "Upstairs · living room"}`). `key` is the router's MAC, as `/api/overview` gives it |
| `GET /api/logs?category=&severity=&q=&device=&band=&before=&beforeId=&limit=` | Stored router log, newest first. Pass the last entry's `timestamp` and `id` as `before`/`beforeId` for the next page. `device` (a MAC), `band` (`Ghz2_4`, `Ghz5`, `Ghz6`) and `unit` (`main` or a satellite's MAC) filter the lines; entries from a satellite carry its MAC in `unit`. Each entry carries `event` (what the line means, when the connector knows the format) and `refs` (the MACs and addresses in it, with the device and name each points to) |
| `GET /api/logs/categories` | Log categories with entry counts |
| `GET /api/config` | Latest router configuration in groups (internet, LAN, Wi-Fi, guest, router, other), with names and notes from the connector; secrets masked |
| `GET /api/config/history` | Configuration versions, newest first, with what changed in each (secrets masked) |
| `GET /api/storage` | Database size, row counts, retention policy and the last tidy-up |
| `POST /api/storage/retention` | Run the hourly tidy-up now |
| `POST /api/storage/compact` | `VACUUM` the database to return freed space to the disk |
| `GET/POST/DELETE /api/admin/session` | Admin mode status, unlock with `{"password": "..."}`, lock |
| `GET /api/admin/config/secret?section=&key=` | One secret value (admin mode only) |
| `GET /api/admin/router-password` | Router login from `.env` (admin mode only) |
