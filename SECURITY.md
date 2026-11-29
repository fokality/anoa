# Security

Anoa holds your router's admin password and reads your network's devices and settings, so please report security problems privately.

## Reporting a vulnerability

Use GitHub's [private vulnerability reporting](https://github.com/fokality/anoa/security/advisories/new) for this repository. Please don't open a public issue for a vulnerability. Include the version (shown on the Settings page), how to reproduce it and what an attacker could do.

You'll get a reply as soon as possible. This is a spare-time project, so please allow a few days.

## Supported versions

Only the latest release gets fixes. Update with `docker compose pull && docker compose up -d`.

## How Anoa is meant to be run

- **LAN only.** Viewing the dashboard needs no login, by design. Don't expose it to the internet or forward its port. Use a VPN if you need remote access.
- **Secrets stay masked** (Wi-Fi keys, PINs, passwords) unless admin mode is unlocked with `ANOA_ADMIN_PASSWORD`. Admin mode uses an HttpOnly, SameSite=Strict cookie, ends after 30 minutes idle and locks out after 5 wrong passwords.
- **Router passwords live in `.env`**, which is gitignored. Keep it readable only by the user that runs Anoa (`chmod 600`).
- **The database** (`/data/anoa.db`) contains your devices' MACs, names, addresses and router configuration including secrets. Treat backups of it as private.
- Anoa is read-only towards the router: it never changes router settings.
