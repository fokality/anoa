# Test fixtures

`buffalo-fw130/` holds responses recorded from a Buffalo WNR-5400XE6P (firmware 1.30). The Buffalo connector tests replay them through a fake router (`tests/Anoa.Connectors.Buffalo.Tests/FixtureRouter.cs`), so the connector can be tested without real hardware.

## Personal data

Everything that could identify the network it was recorded on was replaced by [`research/buffalo-fw130/scrub.py`](../../research/buffalo-fw130/scrub.py) before committing:

- MAC addresses keep their maker prefix, but the last three bytes are scrambled with a key that no longer exists.
- Device names, SSIDs, Wi-Fi keys, passwords and PINs are replaced with placeholders.
- Public IPv4 and IPv6 addresses are moved into the documentation ranges.
- The router's RSA key is a freshly generated one.
- Only the newest 300 log lines are kept.

## Buffalo's pages

The router's admin pages are BUFFALO INC.'s copyrighted work. They are **not** covered by Anoa's license. To keep as little of them as possible, the `.html` files here are trimmed to the two things the connector reads from each page: the token image and the list of data files (`var CGIs = [...]`). The `cgi/*.js` files are the router's responses to data requests and contain the recorded (scrubbed) values.

They are included only so the connector can be tested for interoperability. If Buffalo would like any of them removed, please [open an issue](https://github.com/fokality/anoa/issues) and they will be.

## Recording new fixtures

Record into a gitignored `fixtures-raw/` folder, run `scrub.py` on it, trim any `.html` page down to its token image and `CGIs` list, and check the result for anything personal before committing.
