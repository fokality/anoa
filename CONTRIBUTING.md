# Contributing to Anoa

Thanks for your interest. Bug reports, router reports and pull requests are welcome.

- **Bugs and ideas:** [open an issue](https://github.com/fokality/anoa/issues/new/choose). Say which router model and firmware you have.
- **A different router:** a report on whether Anoa works with another Buffalo model is useful on its own. A new connector is even better (see below).
- **Pull requests:** keep them focused, add tests where it makes sense, and follow the commit convention below.

By contributing, you agree that your contribution is licensed under the project's [PolyForm Noncommercial License 1.0.0](LICENSE.md).

## Never commit personal data

Router responses contain MAC addresses, IP addresses, device names, SSIDs and Wi-Fi keys. Don't paste them into issues, tests or commits. Record raw captures under a gitignored `fixtures-raw/` folder and scrub them with [`research/buffalo-fw130/scrub.py`](research/buffalo-fw130/scrub.py) before committing, and trim router HTML pages as described in [tests/fixtures/README.md](tests/fixtures/README.md). `anoa-cli` masks MACs and public addresses in its output so you can paste it. Never commit `.env`.

## Layout

| Path | What it is |
|---|---|
| `src/Anoa.Connectors.Abstractions` | The connector contract (`IRouterConnector`, `IRouterSession`) and shared models |
| `src/Anoa.Connectors.Buffalo` | Buffalo AirStation connector (read-only) |
| `src/Anoa.Core` | Collector (polling schedule, boost, pause) and SQLite history |
| `src/Anoa.Server` | ASP.NET host: runs the collector, serves `/api` and the dashboard |
| `web/` | The dashboard: SolidJS + Vite, built into `src/Anoa.Server/wwwroot` |
| `src/Anoa.Cli` | `anoa-cli`: reads a router once through a connector and prints the result |
| `tests/fixtures/buffalo-fw130` | Recorded router responses with personal data scrubbed |
| `research/` | Protocol notes and the fixture scrub script |

## Build and test

Requires the .NET 10 SDK and Node.js 22.

```sh
dotnet build
dotnet test
cd web && npm ci && npm run build   # type-checks and builds the dashboard into src/Anoa.Server/wwwroot
```

For dashboard work, run the server and `npm run dev` in `web/`. Vite proxies `/api` to `http://localhost:8080` (override with `ANOA_API`).

## Run from source

```sh
cp .env.example .env    # fill in the router address and login, or set ROUTER_TYPE=demo
dotnet run --project src/Anoa.Server
```

It reads `.env` from the working directory (or `ANOA_ENV_FILE`), stores history in `data/anoa.db` (or `ANOA_DATA_DIR`) and listens on port 8080 (`ANOA_PORT`). Build `web/` first so the dashboard is served.

To read a router once and print everything (MACs and public addresses masked, so the output can be pasted):

```sh
dotnet run --project src/Anoa.Cli
dotnet run --project src/Anoa.Cli -- --only clients,mesh
```

The Buffalo router allows only one admin session, so this logs out anyone using the router's own web UI, including a running Anoa.

## Development without a router

`ROUTER_TYPE=demo` runs Anoa against a generated home network instead of a real router. It has two mesh nodes (the satellite at 192.168.11.2 is polled when `ROUTER_UNIT_02A00000FF02_PASSWORD` is set to anything but `wrong`) and about 15 devices that come and go on a daily rhythm. Signals drift, and the counters and log lines grow as they would on a real router. It needs no router address or password. On first start it fills an empty database with 45 days of history (`ANOA_DEMO_DAYS`), so every page and range has data.

```sh
ROUTER_TYPE=demo ANOA_DATA_DIR=data-demo dotnet run --project src/Anoa.Server   # http://localhost:8080
cd web && npm run dev                                                          # http://localhost:5173, hot reload
```

Use the demo for day-to-day work. The Buffalo router allows only one admin session, so a development copy polling the real router would keep logging out the live Anoa.

## Commits and releases

Commit messages follow the [Angular convention](https://github.com/angular/angular/blob/main/CONTRIBUTING.md#commit), e.g. `feat: add client search`, `fix(buffalo): parse empty lease time`, `docs: ...`, `chore: ...`. On every push to `main`, [semantic-release](https://semantic-release.gitbook.io/) works out the next version from them:

- `fix:` and `perf:` give a patch release.
- `feat:` gives a minor release.
- `BREAKING CHANGE:` in the footer gives a major release.

It then tags `vX.Y.Z`, publishes a GitHub release, and pushes `ghcr.io/fokality/anoa:X.Y.Z` and `:latest`. Commits such as `docs:` or `chore:` don't trigger a release. The whole pipeline lives in `.github/workflows/release.yml`.

## Writing a connector

Implement `IRouterConnectorFactory` and `IRouterConnector` from `Anoa.Connectors.Abstractions`:

- `OpenSessionAsync` logs in and returns an `IRouterSession`. Disposing the session logs out. Anoa opens one short session per poll.
- Map router data to the shared models. Put vendor-specific values in `Extra`.
- Declare what you support in `Capabilities`. Throw `NotSupportedException` for the rest.
- Flag credentials (Wi-Fi keys, PINs, passwords) with `NamedValue.IsSecret` so Anoa can mask them.
- Throw `RouterAuthenticationException`, `RouterUnreachableException`, `RouterSessionLostException` or `RouterProtocolException` so Anoa can react correctly.
- Test against recorded responses with personal data scrubbed. See `tests/Anoa.Connectors.Buffalo.Tests`.
