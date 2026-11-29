import { createEffect, createResource, createSignal, For, on, Show } from "solid-js";
import { api, type Band, type LogItem, type LogSeverity } from "../api";
import { unitLabel } from "../components/Units";
import { LogLine, RawToggle } from "../components/LogLine";
import { t, type I18nKey } from "../i18n";
import { dateTime, logTime } from "../format";

const severities: LogSeverity[] = ["Debug", "Info", "Notice", "Warning", "Error"];
const isSeverity = (v: string | null | undefined): v is LogSeverity => severities.includes(v as LogSeverity);
const PAGE = 200;
const bands: Band[] = ["Ghz2_4", "Ghz5", "Ghz6"];

export function Logs(props: { query?: URLSearchParams }) {
  const [devices] = createResource(() => api.clients(365).then((r) => [...r.clients].sort((a, b) => a.displayName.localeCompare(b.displayName))));
  const [device, setDevice] = createSignal(props.query?.get("device") ?? "");
  const [band, setBand] = createSignal<Band | "">("");
  // Routers, for the filter and to label each line; "main" picks the main router.
  const [units] = createResource(() => api.units());
  const [unit, setUnit] = createSignal(props.query?.get("unit") ?? "");
  const many = () => (units() ?? []).length > 1;
  const nameOf = (mac?: string) => {
    const u = (units() ?? []).find((x) => (x.unit ?? undefined) === mac);
    return u ? unitLabel(u) : mac ?? "";
  };
  const [categories] = createResource(() => api.logCategories());
  const [selected, setSelected] = createSignal<string[]>([]);
  const [severity, setSeverity] = createSignal<LogSeverity>(isSeverity(props.query?.get("severity")) ? props.query!.get("severity") as LogSeverity : "Info");
  const [search, setSearch] = createSignal("");
  const [query, setQuery] = createSignal("");
  const [items, setItems] = createSignal<LogItem[]>([]);
  const [loading, setLoading] = createSignal(false);
  const [done, setDone] = createSignal(false);
  const [error, setError] = createSignal<string>();

  let debounce: number | undefined;
  const onSearch = (v: string) => { setSearch(v); clearTimeout(debounce); debounce = window.setTimeout(() => setQuery(v.trim()), 300); };

  const load = async (more: boolean) => {
    setLoading(true);
    setError();
    try {
      const last = more ? items()[items().length - 1] : undefined;
      const batch = await api.logs({ categories: selected(), severity: severity(), q: query() || undefined, before: last?.timestamp, beforeId: last?.id, limit: PAGE, device: device() || undefined, band: band() || undefined, unit: unit() || undefined });
      setItems(more ? [...items(), ...batch] : batch);
      setDone(batch.length < PAGE);
    } catch (e) {
      setError(String(e));
    } finally {
      setLoading(false);
    }
  };

  createEffect(on([selected, severity, query, device, band, unit], () => void load(false)));

  const toggle = (c: string) => setSelected((s) => (s.includes(c) ? s.filter((x) => x !== c) : [...s, c]));
  const sevClass = (s: LogSeverity) => (s === "Error" ? "bad" : s === "Warning" ? "warn" : s === "Notice" ? "info" : "");

  return (
    <>
      <div class="page-head">
        <h1>{t("logs.title")}</h1>
      </div>
      <div class="card">
        <div class="row" style={{ "margin-bottom": "10px" }}>
          <input type="search" placeholder={t("logs.search")} aria-label={t("logs.search")} value={search()}
            onInput={(e) => onSearch(e.currentTarget.value)} style={{ flex: "1 1 240px", "max-width": "360px" }} />
          <select value={severity()} aria-label={t("logs.severity")} onChange={(e) => setSeverity(e.currentTarget.value as LogSeverity)}>
            <For each={severities}>{(s) => <option value={s}>{t(`logs.sev.${s}` as I18nKey)}</option>}</For>
          </select>
          <select value={device()} aria-label={t("logs.device")} onChange={(e) => setDevice(e.currentTarget.value)}>
            <option value="">{t("logs.allDevices")}</option>
            <For each={devices() ?? []}>{(c) => <option value={c.mac}>{c.displayName}</option>}</For>
            <Show when={device() && !devices()?.some((c) => c.mac === device())}><option value={device()}>{device()}</option></Show>
          </select>
          <select value={band()} aria-label={t("logs.band")} onChange={(e) => setBand(e.currentTarget.value as Band | "")}>
            <option value="">{t("logs.allBands")}</option>
            <For each={bands}>{(b) => <option value={b}>{t(`band.${b}` as I18nKey)}</option>}</For>
          </select>
          <Show when={many()}>
            <select value={unit()} aria-label={t("logs.router")} onChange={(e) => setUnit(e.currentTarget.value)}>
              <option value="">{t("logs.allRouters")}</option>
              <For each={units() ?? []}>{(u) => <option value={u.unit ?? "main"}>{unitLabel(u)}</option>}</For>
            </select>
          </Show>
          <button onClick={() => void load(false)} disabled={loading()}>{t("logs.refresh")}</button>
          <RawToggle style={{ "margin-left": "auto" }} />
        </div>
        <div class="chips" role="group" aria-label={t("logs.category")}>
          <button class={selected().length === 0 ? "chip on" : "chip"} onClick={() => setSelected([])}>{t("logs.allCategories")}</button>
          <For each={categories() ?? []}>
            {(c) => (
              <button class={selected().includes(c.category) ? "chip on" : "chip"} aria-pressed={selected().includes(c.category)} onClick={() => toggle(c.category)}>
                {c.category} <span class="muted">{c.count.toLocaleString()}</span>
              </button>
            )}
          </For>
        </div>
        <Show when={error()}><div class="error" style={{ margin: "12px 0" }}>{error()}</div></Show>
        <div class="table-wrap">
          <table class="logs">
            <thead><tr><th>{t("logs.time")}</th><th>{t("logs.category")}</th><th>{t("logs.message")}</th></tr></thead>
            <tbody>
              <For each={items()} fallback={<tr><td colspan="3" class="muted">{loading() ? t("common.loading") : t("logs.empty")}</td></tr>}>
                {(l) => (
                  <tr class={`sev-${l.severity}`}>
                    <td class="mono muted" title={dateTime(l.timestamp)}>{logTime(l.timestamp)}</td>
                    <td>
                      <span class={`pill ${sevClass(l.severity)}`}>{l.category}</span>
                      <Show when={many()}><div class="muted small">{nameOf(l.unit)}</div></Show>
                    </td>
                    <td class="msg"><LogLine item={l} onChanged={() => void load(false)} /></td>
                  </tr>
                )}
              </For>
            </tbody>
          </table>
        </div>
        <div class="row" style={{ "margin-top": "12px", "justify-content": "center" }}>
          <Show when={!done()} fallback={<Show when={items().length}><span class="muted small">{t("logs.end")}</span></Show>}>
            <button onClick={() => void load(true)} disabled={loading()}>{loading() ? t("common.loading") : t("logs.more")}</button>
          </Show>
        </div>
      </div>
    </>
  );
}
