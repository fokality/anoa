import { createMemo, createResource, createSignal, For, Show } from "solid-js";
import { api, ApiError, type ConfigChange, type ConfigFormat, type ConfigItem, type ConfigSubgroup, type LocalText } from "../api";
import { lang, t, type I18nKey } from "../i18n";
import { dateTime, relative } from "../format";
import { admin, adminExpired } from "../store";
import { Icon } from "../components/Icon";

export function Config(props: { query: URLSearchParams }) {
  const tab = () => (props.query.get("tab") === "changes" ? "changes" : "current");
  return (
    <>
      <div class="page-head">
        <h1>{t("config.title")}</h1>
        <span class="segmented">
          <a class={`seg ${tab() === "current" ? "on" : ""}`} href="#/config">{t("config.current")}</a>
          <a class={`seg ${tab() === "changes" ? "on" : ""}`} href="#/config?tab=changes">{t("config.changes")}</a>
        </span>
      </div>
      <Show when={tab() === "current"} fallback={<Changes />}><Current group={props.query.get("group")} /></Show>
    </>
  );
}

const groupLabel = (id: string) => t(`config.group.${id}` as I18nKey) === `config.group.${id}` ? id : t(`config.group.${id}` as I18nKey);
const local = (x?: LocalText) => (x ? (lang() === "ja" ? x.ja : x.en) : undefined);
const unit = (u?: string) => (u ? (t(`unit.${u}` as I18nKey) === `unit.${u}` ? u : t(`unit.${u}` as I18nKey)) : "");

/** A value as people read it; undefined when it reads the same as stored. */
function formatValue(s: { format: ConfigFormat; unit?: string; choices?: Record<string, LocalText> }, v: string): string | undefined {
  switch (s.format) {
    case "OnOff": return v === "1" ? t("config.on") : v === "0" ? t("config.off") : undefined;
    case "Choice": return local(s.choices?.[v]);
    case "Number": return s.unit && v !== "" ? `${v} ${unit(s.unit)}` : undefined;
    default: return undefined;
  }
}

function Value(props: { item: ConfigItem }) {
  const i = () => props.item;
  return (
    <Show when={!i().secret} fallback={<Secret section={i().section} item={i()} />}>
      <Show when={i().value} fallback={<span class="muted">—</span>}>
        {(v) => {
          const shown = () => formatValue(i(), v());
          return (
            <Show when={shown()} fallback={<span class={i().format === "Address" || i().undescribed ? "mono" : ""}>{v()}</span>}>
              <span class={i().format === "OnOff" ? (v() === "1" ? "on" : "off") : ""} title={t("config.storedAs", { v: v() })}>{shown()}</span>
            </Show>
          );
        }}
      </Show>
    </Show>
  );
}

function Settings(props: { items: ConfigItem[]; showKeys?: boolean }) {
  return (
    <dl class="settings">
      <For each={props.items}>
        {(i) => (
          <div>
            <dt title={i.key}>
              {local(i.label)}
              <Show when={props.showKeys && !i.undescribed}><span class="key">{i.key}</span></Show>
              <Show when={local(i.note)}><span class="note">{local(i.note)}</span></Show>
            </dt>
            <dd><Value item={i} /></dd>
          </div>
        )}
      </For>
    </dl>
  );
}

function Subgroup(props: { sub: ConfigSubgroup; open?: boolean; showKeys?: boolean }) {
  return (
    <details class="card section" open={props.open ?? !props.sub.raw}>
      <summary>
        <h2>{props.sub.raw ? t("config.raw") : local(props.sub.label) ?? t("config.general")}</h2>
        <span class="muted small">{props.sub.items.length}</span>
      </summary>
      <Show when={props.sub.raw}><p class="muted small" style={{ margin: "0 0 8px" }}>{t("config.rawHint")}</p></Show>
      <Settings items={props.sub.items} showKeys={props.showKeys} />
    </details>
  );
}

function Current(props: { group: string | null }) {
  const [data] = createResource(() => api.config());
  const [search, setSearch] = createSignal("");
  const groups = () => data()?.groups ?? [];
  const selected = createMemo(() => groups().find((g) => g.id === props.group) ?? groups()[0]);
  const query = () => search().trim().toLowerCase();
  // Searching looks through every group, so nothing is hidden by the menu.
  const results = createMemo(() => {
    const q = query();
    if (!q) return [];
    const hit = (i: ConfigItem) =>
      [i.key, i.label.en, i.label.ja, i.note?.en, i.note?.ja, i.secret ? "" : i.value, i.value ? (formatValue(i, i.value) ?? "") : ""]
        .some((v) => v?.toLowerCase().includes(q));
    return groups()
      .map((g) => ({ group: g, subgroups: g.subgroups.map((s) => ({ ...s, items: s.items.filter(hit) })).filter((s) => s.items.length > 0) }))
      .filter((g) => g.subgroups.length > 0);
  });
  const go = (id: string) => { location.hash = `#/config?group=${id}`; };
  return (
    <div class="stack">
      <div class="row">
        <input type="search" placeholder={t("config.search")} aria-label={t("config.search")} value={search()}
          onInput={(e) => setSearch(e.currentTarget.value)} style={{ flex: "1 1 240px", "max-width": "360px" }} />
        <Show when={data()?.asOf}><span class="muted small">{t("common.updated", { t: relative(data()!.asOf) })}</span></Show>
      </div>
      <Show when={!admin().active}><p class="muted small" style={{ margin: 0 }}><Icon name="lock" /> {t("config.secretHint")}</p></Show>
      <Show when={!data.error} fallback={<div class="error">{String(data.error)}</div>}>
        <Show when={!data.loading} fallback={<p class="muted">{t("common.loading")}</p>}>
          <Show when={groups().length > 0} fallback={<p class="muted">{t("common.noData")}</p>}>
            <Show when={!query()} fallback={
              <div class="stack">
                <p class="muted small" style={{ margin: 0 }}>{t("config.results", { n: results().reduce((n, g) => n + g.subgroups.reduce((m, s) => m + s.items.length, 0), 0) })}</p>
                <For each={results()} fallback={<p class="muted">{t("config.empty")}</p>}>
                  {(r) => (
                    <section class="stack config-group">
                      <h2 style={{ margin: 0 }}>{groupLabel(r.group.id)}</h2>
                      <For each={r.subgroups}>{(s) => <Subgroup sub={s} open showKeys />}</For>
                    </section>
                  )}
                </For>
              </div>
            }>
              <div class="config-layout">
                <nav class="config-menu" aria-label={t("config.groups")}>
                  <For each={groups()}>
                    {(g) => (
                      <a href={`#/config?group=${g.id}`} class={selected()?.id === g.id ? "on" : ""} aria-current={selected()?.id === g.id ? "page" : undefined}>
                        <span>{groupLabel(g.id)}</span><span class="muted">{g.count}</span>
                      </a>
                    )}
                  </For>
                </nav>
                <select class="config-select" aria-label={t("config.groups")} value={selected()?.id} onChange={(e) => go(e.currentTarget.value)}>
                  <For each={groups()}>{(g) => <option value={g.id}>{groupLabel(g.id)} ({g.count})</option>}</For>
                </select>
                <div class="stack">
                  <Show when={selected()} keyed>
                    {(g) => <For each={g.subgroups}>{(s) => <Subgroup sub={s} />}</For>}
                  </Show>
                </div>
              </div>
            </Show>
          </Show>
        </Show>
      </Show>
    </div>
  );
}

function Secret(props: { section: string; item: ConfigItem }) {
  const [value, setValue] = createSignal<string>();
  const reveal = async () => {
    if (value() !== undefined) { setValue(undefined); return; }
    try {
      setValue((await api.configSecret(props.section, props.item.key)).value ?? "");
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) adminExpired();
    }
  };
  return (
    <span class="secret">
      <span class="value">{value() ?? (props.item.value || "—")}</span>
      <Show when={admin().active && props.item.value}>
        <button class="ghost icon" title={value() !== undefined ? t("common.hide") : t("common.show")} onClick={reveal}>
          <Icon name={value() !== undefined ? "eyeOff" : "eye"} />
        </button>
      </Show>
      <Show when={!admin().active}><Icon name="lock" size={13} /></Show>
    </span>
  );
}

function Changes() {
  const [data] = createResource(() => api.configHistory());
  const show = (c: ConfigChange, v?: string) =>
    v == null ? <span class="muted">({c.before == null ? t("config.added") : t("config.removed")})</span>
      : v === "" ? <span class="muted">""</span>
      : c.secret ? v
      : formatValue(c, v) ?? v;
  return (
    <Show when={data()} fallback={<Show when={data.error} fallback={<p class="muted">{t("common.loading")}</p>}><div class="error">{String(data.error)}</div></Show>}>
      {(versions) => (
        <Show when={versions().length > 1} fallback={<p class="muted">{t("config.noChanges")}</p>}>
          <div class="stack">
            <For each={versions()}>
              {(v) => (
                <section class="card">
                  <h2>{dateTime(v.firstSeen)}<span class="right muted small">{t("config.unchangedSince", { t: dateTime(v.lastSeen) })}</span></h2>
                  <Show when={v.changes.length} fallback={<p class="muted" style={{ margin: 0 }}>{t("config.firstVersion", { n: v.items })}</p>}>
                    <div class="table-wrap">
                      <table class="config">
                        <thead><tr><th>{t("config.key")}</th><th>{t("config.before")}</th><th>{t("config.after")}</th></tr></thead>
                        <tbody>
                          <For each={v.changes}>
                            {(c) => (
                              <tr>
                                <td class="key" title={c.key}>{local(c.label)}<span class="sub">{[groupLabel(c.group), local(c.subgroup)].filter(Boolean).join(" · ")}</span></td>
                                <td class="val del" title={c.before ?? ""}>{show(c, c.before)}</td>
                                <td class="val ins" title={c.after ?? ""}>{show(c, c.after)}</td>
                              </tr>
                            )}
                          </For>
                        </tbody>
                      </table>
                    </div>
                  </Show>
                </section>
              )}
            </For>
          </div>
        </Show>
      )}
    </Show>
  );
}
