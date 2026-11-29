<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/banner-dark.png">
  <img alt="Anoa" src="docs/images/banner-light.png">
</picture>

**A self-hosted dashboard with history for Buffalo AirStation mesh routers.** Anoa reads your router every few minutes and shows who is connected, where, how well and since when, in a clean bilingual (English / 日本語) UI with light and dark themes.

[English](#why-anoa) · [日本語](#anoa-について) · [Quick start](#quick-start) · [Screenshots](#screenshots) · [License](#license)

> Anoa is an independent project. It is not affiliated with, endorsed by or supported by BUFFALO INC. "Buffalo" and "AirStation" are trademarks of their owner.

## Why Anoa

Anoa was built for the **Buffalo WNR-5400XE6P**, a Wi-Fi 6E router sold in Japan as a pre-paired two-unit EasyMesh set (for example the WNR-5400XE6P/2S, sold on Amazon Japan). The hardware is good. The built-in admin page is not:

- **No history.** It shows only this moment. You can't see when a device dropped off, how its signal changed overnight, or what was connected yesterday.
- **Hard to read.** Clients are listed by MAC address, logs are raw lines from the router's daemons, and settings use internal names spread across many pages.
- **One satellite at a time.** Each mesh unit has its own admin page and password, and each reports signal only for its own clients.
- **One login at a time.** Opening the admin page logs out anyone else, so you can't leave it open.

Anoa sits next to the stock admin page and doesn't replace it. It logs in briefly on a schedule, reads the data, logs out again, and keeps everything in a small local database. It is **read-only**: it never changes router settings.

## Anoa について

Anoa は、日本で販売されている **バッファロー WNR-5400XE6P**（Wi-Fi 6E ルーター）の、あらかじめペアリング済みの 2 台セット（EasyMesh、たとえば Amazon で販売されている WNR-5400XE6P/2S）向けに作りました。ハードウェアは優秀ですが、本体の管理画面には不満がありました。

- **履歴がない。** 表示されるのは「今」の状態だけです。いつ機器が切断されたか、夜のあいだに電波がどう変わったか、昨日何がつながっていたかは分かりません。
- **読みにくい。** 端末は MAC アドレスで並び、ログはルーター内部の生のメッセージ、設定項目は内部名のまま多くのページに分かれています。
- **中継機は別々。** メッシュの各ルーターに別の管理画面とパスワードがあり、電波強度はそれぞれ自分に接続している端末の分しか表示されません。
- **同時ログインは 1 人だけ。** 管理画面を開くと他の人はログアウトされるため、開いたままにしておけません。

Anoa は本体の管理画面を置き換えるものではなく、横に並べて使うものです。決まった間隔で短時間だけログインしてデータを読み取り、すぐにログアウトし、すべてを小さなローカルデータベースに保存します。**読み取り専用**で、ルーターの設定を変更することはありません。

画面は日本語と英語に対応しています。導入手順は [Quick start](#quick-start) をご覧ください。

## What it does

- **Overview:** WAN, IPv6 and LAN status, the mesh and its backhaul, clients by band, traffic per port, and recent events in plain words.
- **Network map:** every router and the devices on it, grouped by location and band, with recently offline devices faded in. Copy it as a Mermaid diagram.
- **Clients:** every device seen, with nicknames, maker hints from the MAC address, and search.
- **Device page:** online timeline coloured by router, signal graph, connection and roaming history, and the device's own log lines, from 1 hour up to 1 year.
- **Logs:** the router log turned into readable lines ("Phone joined 5 GHz Wi-Fi") with device names, filters and full history.
- **Configuration:** settings grouped with plain names and notes, a change history, and secrets masked unless you unlock admin mode.
- **Mesh satellites:** each unit is polled with its own login, so signal, logs and traffic cover the whole mesh.
- **Light on the router:** one short session every 3 minutes by default, a 15-second boost when you're troubleshooting, and a Pause button before you open the stock admin page.

## Screenshots

These use Anoa's built-in demo network, so the names and addresses are made up.

**Overview**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/screenshots/overview-dark.png">
  <img alt="Anoa overview page: router, polling, clients by band, WAN, mesh and the network map" src="docs/images/screenshots/overview-light.png">
</picture>

**Traffic**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/screenshots/traffic-dark.png">
  <img alt="Anoa traffic graph: packets per second through each port of the main router over 7 days, with totals, averages and errors per port" src="docs/images/screenshots/traffic-light.png">
</picture>

**Device page**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/screenshots/device-dark.png">
  <img alt="Anoa device page: details, identification hints, online timeline, signal graph and connection history" src="docs/images/screenshots/device-light.png">
</picture>

**Clients**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/screenshots/clients-dark.png">
  <img alt="Anoa clients list: every device with its maker hint, address, band, signal, router and status" src="docs/images/screenshots/clients-light.png">
</picture>

## Quick start

You need a computer on the same network as the router that stays on (a home server, NAS or Raspberry Pi-class machine with Docker or Podman), and the router's admin password.

**1. Create a folder with two files.** `docker-compose.yml`:

```yaml
services:
  anoa:
    image: ghcr.io/fokality/anoa:latest
    container_name: anoa
    restart: unless-stopped
    env_file: .env
    environment:
      ANOA_DATA_DIR: /data
      ANOA_PORT: "8080"
    ports:
      - "8080:8080"
    volumes:
      - anoa-data:/data
volumes:
  anoa-data:
```

and `.env` (see [.env.example](.env.example) for every option):

```sh
ROUTER_TYPE=buffalo
ROUTER_URL=http://192.168.11.1     # the main router's address
ROUTER_USERNAME=admin
ROUTER_PASSWORD=your-admin-password
ROUTER_TIMEZONE=Asia/Tokyo
TZ=Asia/Tokyo
# Optional: lets the dashboard reveal Wi-Fi keys after you enter this password
ANOA_ADMIN_PASSWORD=
```

**2. Start it.**

```sh
docker compose up -d
```

**3. Open `http://<that-computer>:8080`.** The first poll runs straight away. History builds up from there.

**4. Add the satellite (optional but recommended).** The second unit has its own admin password. Open **Settings → Routers** in Anoa: it lists each satellite it found and the exact line to add to `.env`, such as `ROUTER_UNIT_A1B2C3D4E5F6_PASSWORD=...`. Add it and run `docker compose up -d` again.

Things to know:

- **The router allows one admin login at a time.** When you want to use the stock admin page, press **Pause Anoa and open router admin** on the Overview first, or Anoa's next poll will log you out (and yours will log Anoa out). Pause lasts 15 minutes.
- **Run only one Anoa per router**, for the same reason.
- **Keep Anoa on your LAN.** Viewing needs no login, by design. Don't expose port 8080 to the internet.

<details>
<summary>Prefer Podman? Rootless Quadlet</summary>

[`deploy/podman/anoa.container`](deploy/podman/anoa.container) runs the published image as a rootless Quadlet. Data lives in `~/anoa-data` and settings in `~/.config/anoa/anoa.env`. The file's header has the install and update steps. Change the host side of `PublishPort` if 8080 is taken.
</details>

<details>
<summary>Build the image yourself</summary>

```sh
git clone https://github.com/fokality/anoa && cd anoa
cp .env.example .env    # fill it in
docker compose up -d --build
```

To use a bind mount instead of the named volume, make the host folder writable by uid 1654, the image's user.
</details>

### Updating

```sh
docker compose pull && docker compose up -d
```

Releases and their notes are on the [releases page](https://github.com/fokality/anoa/releases).

## Configuration

Everything is set in `.env`. The main settings:

| Setting | What it does |
|---|---|
| `ROUTER_TYPE` | `buffalo`, or `demo` for a generated network with no router |
| `ROUTER_URL`, `ROUTER_USERNAME`, `ROUTER_PASSWORD` | The main router's address and admin login |
| `ROUTER_UNIT_<MAC>_PASSWORD` | A satellite's admin password, keyed by its MAC without separators. Optional `_USERNAME` and `_URL` too |
| `ROUTER_SATELLITE_PASSWORD` | One password for every satellite without its own |
| `ROUTER_TIMEZONE`, `TZ` | The zone the router's clock uses, e.g. `Asia/Tokyo` |
| `ANOA_ADMIN_PASSWORD` | Enables admin mode, which can reveal masked secrets. Ends after 30 minutes idle |
| `ANOA_PORT` | Port to listen on (default 8080) |
| `ANOA_DATA_DIR` | Where the database lives (`/data` in the container) |

<details>
<summary>Mesh satellites in detail</summary>

Anoa finds the satellites in the main router's mesh list (by MAC) and polls each one too: its clients' signal (each router reports signal only for the clients connected to it), its log and its packet counters.

```sh
ROUTER_UNIT_A1B2C3D4E5F6_PASSWORD=...
# optional: ROUTER_UNIT_A1B2C3D4E5F6_USERNAME (default ROUTER_USERNAME), ROUTER_UNIT_A1B2C3D4E5F6_URL (default: the address the main router reports)
# or one password for every satellite without its own:
ROUTER_SATELLITE_PASSWORD=...
```

A satellite with no password is never contacted. A rejected password is tried once, then not again until Anoa restarts. An unreachable satellite is retried with a growing wait (up to 30 minutes). A satellite failing never fails the main router's poll, and Pause covers every router.
</details>

**History:** every poll is kept for 31 days, then rolled up into hourly rows kept for a year, then daily rows kept for good. Routine debug log lines (DHCP leases, NTP, NAT) are deleted after 31 days. The Settings page shows the database size and can compact it.

## Supported routers

| Router | Firmware | Status |
|---|---|---|
| Buffalo WNR-5400XE6P (Japan), single unit or EasyMesh pair | 1.30 | Tested daily |
| Other Buffalo AirStation models with the same web UI | | May work. Reports welcome |

Router support comes from connector plugins, so other brands can be added without touching the core. See [CONTRIBUTING.md](CONTRIBUTING.md#writing-a-connector).

## For Buffalo

If you work at Buffalo and would like to improve the AirStation admin page, or talk about anything Anoa does, please get in touch by [opening an issue](https://github.com/fokality/anoa/issues) or through the contact on [fokality's GitHub profile](https://github.com/fokality). We'd be glad to discuss it.

バッファロー社の方へ: AirStation の管理画面の改善や、Anoa についてお話しいただけることがあれば、[Issue](https://github.com/fokality/anoa/issues) または [GitHub プロフィール](https://github.com/fokality) の連絡先からお気軽にご連絡ください。

## More

- [CONTRIBUTING.md](CONTRIBUTING.md): building, the demo network, commits and releases, writing a connector
- [docs/api.md](docs/api.md): the HTTP API
- [docs/concept.md](docs/concept.md): the design
- [research/](research/): protocol notes on the Buffalo web UI
- [SECURITY.md](SECURITY.md): reporting a vulnerability

## License

Anoa is free for personal, hobby, research, educational and other noncommercial use under the [PolyForm Noncommercial License 1.0.0](LICENSE.md). You may use, change and share it, including your own modified versions, as long as it isn't for commercial purposes. Commercial use, including selling it, bundling it with a product or service, or building a commercial derivative, is not permitted under this license. If you'd like to use Anoa commercially, open an issue to ask.

Because it restricts commercial use, this license is "source-available" rather than open source in the [OSI](https://opensource.org/osd) sense.

Anoa bundles the IEEE MAC address registry (MA-L, MA-M, MA-S) to show device makers.

Anoa は個人・趣味・研究・教育などの非商用目的であれば、[PolyForm Noncommercial License 1.0.0](LICENSE.md) のもとで無料で利用・改変・再配布できます。商用利用（販売、製品やサービスへの組み込み、商用の派生物を含む）はこのライセンスでは認められていません。
