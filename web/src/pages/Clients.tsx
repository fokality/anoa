import { createMemo, createSignal, For, Show } from "solid-js";
import { api, type Band, type Client } from "../api";
import { t } from "../i18n";
import { relative } from "../format";
import { usePolling } from "../poll";
import { BandBadge, SignalBars } from "../components/Bits";
import { hintText } from "../components/Hint";

type SortKey = "name" | "address" | "band" | "signal" | "node" | "lastSeen";
const bandOrder: Record<Band, number> = { Wired: 0, Ghz6: 1, Ghz5: 2, Ghz2_4: 3, Unknown: 4 };

function ipKey(ip?: string) {
  if (!ip) return "~";
  const parts = ip.split(".");
  return parts.length === 4 ? parts.map((p) => p.padStart(3, "0")).join(".") : ip;
}

export function Clients(props: { query: URLSearchParams }) {
  const [data] = usePolling(true, () => api.clients(7), 30_000);
  const [search, setSearch] = createSignal("");
  const [showOffline, setShowOffline] = createSignal(true);
  const [sort, setSort] = createSignal<{ key: SortKey; desc: boolean }>({ key: "name", desc: false });
  const node = () => props.query.get("node");

  const rows = createMemo(() => {
    const list = data.latest?.clients ?? [];
    const q = search().trim().toLowerCase();
    const filtered = list.filter((c) =>
      (showOffline() || c.online) &&
      (!node() || c.nodeId === node()) &&
      (!q || [c.displayName, c.name, c.address, c.mac, c.nodeName, c.hint.vendor, c.hint.vendorOrganization].some((v) => v?.toLowerCase().includes(q))));
    const { key, desc } = sort();
    const val = (c: Client): string | number => {
      switch (key) {
        case "name": return c.displayName.toLowerCase();
        case "address": return ipKey(c.address);
        case "band": return bandOrder[c.band];
        case "signal": return c.signal ?? -1;
        case "node": return c.nodeName ?? "~";
        case "lastSeen": return -Date.parse(c.lastSeen);
      }
    };
    return filtered.sort((a, b) => {
      if (a.online !== b.online) return a.online ? -1 : 1;
      const x = val(a), y = val(b);
      const r = x < y ? -1 : x > y ? 1 : 0;
      return desc ? -r : r;
    });
  });

  const onlineCount = () => (data.latest?.clients ?? []).filter((c) => c.online).length;
  const header = (key: SortKey, label: string, cls?: string) => (
    <th class={`${sort().key === key ? "sorted" : ""} ${cls ?? ""}`}
      onClick={() => setSort((s) => ({ key, desc: s.key === key ? !s.desc : false }))}
      aria-sort={sort().key === key ? (sort().desc ? "descending" : "ascending") : "none"}>
      {label}{sort().key === key ? (sort().desc ? " ↓" : " ↑") : ""}
    </th>
  );

  return (
    <>
      <div class="page-head">
        <h1>{t("clients.title")}</h1>
        <span class="muted">{t("clients.online", { n: onlineCount() })}</span>
        <Show when={data.latest?.asOf}><span class="muted small">· {t("common.updated", { t: relative(data.latest!.asOf) })}</span></Show>
      </div>
      <div class="card">
        <div class="row" style={{ "margin-bottom": "12px" }}>
          <input type="search" placeholder={t("clients.search")} aria-label={t("clients.search")} value={search()}
            onInput={(e) => setSearch(e.currentTarget.value)} style={{ flex: "1 1 240px", "max-width": "360px" }} />
          <label class="check"><input type="checkbox" checked={showOffline()} onChange={(e) => setShowOffline(e.currentTarget.checked)} />{t("clients.showOffline")}</label>
          <Show when={node()}>
            <a class="btn" href="#/clients">{(data.latest?.clients.find((c) => c.nodeId === node())?.nodeName ?? node())} ✕</a>
          </Show>
        </div>
        <Show when={!data.error} fallback={<div class="error">{String(data.error)}</div>}>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  {header("name", t("clients.name"))}
                  {header("address", t("clients.address"))}
                  {header("band", t("clients.band"))}
                  {header("signal", t("clients.signal"), "hide-sm")}
                  {header("node", t("clients.node"), "hide-sm")}
                  {header("lastSeen", t("clients.lastSeen"))}
                </tr>
              </thead>
              <tbody>
                <For each={rows()} fallback={<tr><td colspan="6" class="muted">{data.loading ? t("common.loading") : t("clients.empty")}</td></tr>}>
                  {(c) => (
                    <tr class={c.online ? "" : "offline"} onClick={() => (location.hash = `#/clients/${encodeURIComponent(c.mac)}`)}>
                      <td>
                        <a href={`#/clients/${encodeURIComponent(c.mac)}`} onClick={(e) => e.stopPropagation()}>{c.displayName}</a>
                        <span class="sub">
                          <Show when={c.displayName !== c.mac}><span class="mono">{c.mac}</span></Show>
                          {c.randomMac ? " ⓡ" : ""}
                          <Show when={hintText(c)}>{(h) => <span class="hint" title={c.hint.vendorOrganization}>{c.displayName !== c.mac || c.randomMac ? " · " : ""}{h()}</span>}</Show>
                        </span>
                      </td>
                      <td class="mono">{c.address ?? "—"}</td>
                      <td><Show when={c.online} fallback={<span class="pill">{t("clients.offline")}</span>}><BandBadge band={c.band} /></Show></td>
                      <td class="hide-sm"><SignalBars value={c.signal} /></td>
                      <td class="hide-sm">{c.nodeName ?? "—"}</td>
                      <td>{c.online ? <span class="pill ok"><span class="dot" />{t("clients.onlineNow")}</span> : relative(c.lastSeen)}</td>
                    </tr>
                  )}
                </For>
              </tbody>
            </table>
          </div>
          <p class="muted small" style={{ margin: "10px 0 0" }}>ⓡ {t("clients.randomMac")}</p>
        </Show>
      </div>
    </>
  );
}
