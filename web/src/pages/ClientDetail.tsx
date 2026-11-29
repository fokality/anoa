import { createMemo, createResource, createSignal, For, Show } from "solid-js";
import { api, type ClientHistory, type Connection, type LogItem } from "../api";
import { t, type I18nKey } from "../i18n";
import { bandLabel, dateTime, duration, relative, time } from "../format";
import { usePolling } from "../poll";
import { BandBadge, SignalBars } from "../components/Bits";
import { hoverAt, plotInset, setHoverAt, TimeChart } from "../components/Chart";
import { Icon } from "../components/Icon";
import { LogLine, RawToggle } from "../components/LogLine";

const ranges: { hours: number; label: I18nKey }[] = [
  { hours: 1, label: "range.1h" },
  { hours: 24, label: "range.24h" },
  { hours: 24 * 7, label: "range.7d" },
  { hours: 24 * 31, label: "range.31d" },
  { hours: 24 * 365, label: "range.1y" },
];

export function ClientDetail(props: { mac: string }) {
  const [hours, setHours] = createSignal(24);
  const [data, { refetch }] = usePolling(() => ({ mac: props.mac, hours: hours() }), (s) => api.clientHistory(s.mac, s.hours), 60_000);

  return (
    <>
      <div class="page-head">
        <a href="#/clients" class="row small"><Icon name="back" />{t("client.back")}</a>
      </div>
      <Show when={data.latest} fallback={<Show when={data.error} fallback={<p class="muted">{t("common.loading")}</p>}><div class="error">{String(data.error)}</div></Show>}>
        {(d) => (
          <div class="stack">
            <Header data={d()} onSaved={() => void refetch()} />
            <Show when={!d().client.nickname}><Identify data={d()} /></Show>
            <section class="card">
              <h2>
                {t("client.presence")}
                <span class="right segmented">
                  <For each={ranges}>{(r) => <button class={hours() === r.hours ? "on" : ""} onClick={() => setHours(r.hours)}>{t(r.label)}</button>}</For>
                </span>
              </h2>
              <Presence data={d()} />
            </section>
            <section class="card">
              <h2>{t("client.signal")}</h2>
              <Signal data={d()} />
            </section>
            <Connections data={d()} />
            <Activity mac={props.mac} />
          </div>
        )}
      </Show>
    </>
  );
}

function Header(props: { data: ClientHistory; onSaved: () => void }) {
  const c = () => props.data.client;
  const [editing, setEditing] = createSignal(false);
  const [value, setValue] = createSignal("");
  const save = async (e: SubmitEvent) => {
    e.preventDefault();
    await api.setNickname(c().mac, value().trim() || null);
    setEditing(false);
    props.onSaved();
  };
  return (
    <section class="card">
      <div class="row" style={{ "margin-bottom": "12px" }}>
        <Show when={!editing()} fallback={
          <form class="row" onSubmit={save}>
            <input type="text" value={value()} placeholder={t("client.nicknamePlaceholder")} aria-label={t("client.nickname")}
              onInput={(e) => setValue(e.currentTarget.value)} autofocus maxLength={64} />
            <button type="submit" class="primary">{t("common.save")}</button>
            <button type="button" onClick={() => setEditing(false)}>{t("common.cancel")}</button>
          </form>
        }>
          <h1>{c().displayName}</h1>
          <button class="ghost icon" title={t("client.nickname")} onClick={() => { setValue(c().nickname ?? ""); setEditing(true); }}><Icon name="edit" /></button>
          <Show when={c().online} fallback={<span class="pill">{t("clients.offline")}</span>}>
            <span class="pill ok"><span class="dot" />{t("clients.onlineNow")}</span>
          </Show>
        </Show>
      </div>
      <dl class="kv">
        <Show when={c().nickname && c().name}><dt>{t("client.reportedName")}</dt><dd>{c().name}</dd></Show>
        <dt>{t("clients.mac")}</dt><dd class="mono">{c().mac}<Show when={c().randomMac}> <span class="muted small">({t("clients.randomMac")})</span></Show></dd>
        <dt>{t("hint.maker")}</dt>
        <dd title={c().hint.vendorOrganization}>{c().hint.vendor ?? <span class="muted">{c().randomMac ? "—" : t("hint.makerUnknown")}</span>}</dd>
        <Show when={c().hint.kind}>
          <dt>{t("hint.likely")}</dt>
          <dd>{t(`hint.kind.${c().hint.kind!}` as I18nKey)} <span class="muted small">({t(c().hint.source === "Name" ? "hint.fromName" : "hint.fromVendor")})</span></dd>
        </Show>
        <dt>{t("clients.address")}</dt><dd class="mono">{c().address ?? "—"}</dd>
        <Show when={c().online}>
          <dt>{t("clients.band")}</dt><dd><BandBadge band={c().band} /></dd>
          <dt>{t("clients.signal")}</dt><dd><SignalBars value={c().signal} /></dd>
          <dt>{t("clients.node")}</dt><dd>{c().nodeName ?? "—"}</dd>
        </Show>
        <dt>{t("clients.firstSeen")}</dt><dd>{dateTime(c().firstSeen)}</dd>
        <dt>{t("clients.lastSeen")}</dt><dd>{c().online ? relative(c().lastSeen) : dateTime(c().lastSeen)}</dd>
      </dl>
    </section>
  );
}

/** Clues for a device the user hasn't named yet: what the maker means, what its pattern suggests, and how to confirm it. */
function Identify(props: { data: ClientHistory }) {
  const c = () => props.data.client;
  const [boosted, setBoosted] = createSignal(false);
  const uptime = () => (props.data.polls ? Math.round((props.data.seenPolls / props.data.polls) * 100) : 0);
  const online = () => props.data.connections.filter((r) => r.online);
  // Only ever on 2.4 GHz and nearly always online: how appliances and smart-home gadgets behave.
  const appliancePattern = () => online().length > 0 && online().every((r) => r.band === "Ghz2_4") && uptime() >= 90;
  const vendor = () => c().hint.vendor;
  const vendorKind = () => (c().hint.source === "Vendor" ? c().hint.kind : undefined);
  const url = () => (c().online && c().address && !c().address!.includes(":") ? `http://${c().address}/` : undefined);
  const boost = async () => { await api.boost(); setBoosted(true); };
  return (
    <section class="card">
      <h2>{t("hint.title")}</h2>
      <ul class="tips">
        <Show when={c().randomMac}><li>{t("hint.tipRandom")}</li></Show>
        <Show when={!c().randomMac}>
          <Show when={vendor()} fallback={<li>{t("hint.tipNoVendor")}</li>}>
            <li>{t(vendorKind() === "WifiModule" ? "hint.tipModule" : vendorKind() === "Appliance" ? "hint.tipAppliance" : "hint.tipVendor", { vendor: vendor()! })}</li>
          </Show>
        </Show>
        <Show when={appliancePattern()}><li>{t("hint.tipAppliancePattern", { p: uptime() })}</li></Show>
        <Show when={url()}>
          <li>{t("hint.tipWeb").split("{url}").map((part, i) => (i === 0 ? part : <><a href={url()} target="_blank" rel="noopener noreferrer" class="mono">{url()}</a>{part}</>))}</li>
        </Show>
        <li>
          {t("hint.tipPower")}{" "}
          <button class="small" disabled={boosted()} onClick={boost}>{boosted() ? t("hint.boosted") : t("hint.boost")}</button>
        </li>
      </ul>
    </section>
  );
}

function Presence(props: { data: ClientHistory }) {
  const from = () => Date.parse(props.data.from);
  const to = () => Date.parse(props.data.to);
  const pct = (iso: string) => ((Date.parse(iso) - from()) / (to() - from())) * 100;
  const uptime = () => (props.data.polls ? Math.round((props.data.seenPolls / props.data.polls) * 100) : 0);
  // Hover is shared with the signal chart below; the timeline lines up with the chart's plot area when there is one.
  const hoverPct = () => { const at = hoverAt(); return at == null ? null : ((at * 1000 - from()) / (to() - from())) * 100; };
  const onMove = (e: MouseEvent) => {
    const r = (e.currentTarget as HTMLElement).getBoundingClientRect();
    const f = Math.min(Math.max((e.clientX - r.left) / r.width, 0), 1);
    setHoverAt((from() + f * (to() - from())) / 1000);
  };
  const runAt = (ms: number) => props.data.connections.find((c) => c.online && Date.parse(c.from) <= ms && ms <= Date.parse(c.to));
  const colors = createMemo(() => routerColors(props.data.connections));
  const routers = createMemo(() => [...colors().entries()].map(([id, color]) => ({
    id, color, name: routerName(props.data.connections.find((c) => (c.nodeId ?? "") === id)!),
  })));
  return (
    <div style={{ "margin-left": `${plotInset()?.left ?? 0}px`, "margin-right": `${plotInset()?.right ?? 0}px` }}>
      <div class="timeline" role="img" aria-label={t("client.uptime", { p: uptime() })} onMouseMove={onMove} onMouseLeave={() => setHoverAt(null)}>
        <For each={props.data.connections.filter((c) => c.online)}>
          {(c) => (
            <span style={{ left: `${pct(c.from)}%`, width: `${Math.max(pct(c.to) - pct(c.from), 0.2)}%`, background: colors().get(c.nodeId ?? "") }}
              title={`${routerName(c)} · ${bandLabel(c.band)}\n${dateTime(c.from)} – ${time(c.to)}`} />
          )}
        </For>
        <Show when={hoverPct() != null && hoverPct()! >= 0 && hoverPct()! <= 100}><i class="cursor" style={{ left: `${hoverPct()}%` }} /></Show>
      </div>
      <div class="axis">
        <span>{dateTime(props.data.from)}</span>
        <Show when={hoverAt() != null} fallback={<span>{t("client.uptime", { p: uptime() })}</span>}>
          <span class="hover-at">{dateTime(new Date(hoverAt()! * 1000).toISOString())} · {((r) => (r ? `${routerName(r)} · ${bandLabel(r.band)}` : t("clients.offline")))(runAt(hoverAt()! * 1000))}</span>
        </Show>
        <span>{dateTime(props.data.to)}</span>
      </div>
      <Show when={routers().length > 0}>
        <div class="legend small router-legend">
          <For each={routers()}>{(r) => <span><i class="swatch" style={{ background: r.color }} />{r.name}</span>}</For>
        </div>
      </Show>
    </div>
  );
}

/** Router colours for the presence strip and the history list, stable for a router across pages (ordered by id). */
const routerPalette = ["var(--accent)", "var(--band-6)", "var(--band-2)", "var(--ok)", "var(--bad)"];
function routerColors(runs: Connection[]): Map<string, string> {
  const ids = [...new Set(runs.filter((c) => c.online).map((c) => c.nodeId ?? ""))]
    .sort((a, b) => (a === "" ? 1 : b === "" ? -1 : a.localeCompare(b, undefined, { numeric: true })));
  return new Map(ids.map((id, i) => [id, id === "" ? "var(--muted)" : routerPalette[i % routerPalette.length]]));
}

function routerName(c: Connection): string {
  return c.nodeName ?? (c.nodeId ? c.nodeId : t("client.unknownRouter"));
}

/** Where the device was, newest first: each router and band it was on, and each time it was offline. */
function Connections(props: { data: ClientHistory }) {
  const [all, setAll] = createSignal(false);
  const colors = createMemo(() => routerColors(props.data.connections));
  const runs = createMemo(() => [...props.data.connections].reverse());
  const shown = () => (all() ? runs() : runs().slice(0, 12));
  const summary = createMemo(() => {
    let moves = 0, drops = 0;
    let lastNode: string | undefined | null = null;
    const list = props.data.connections;
    list.forEach((c, i) => {
      if (!c.online) { if (i > 0) drops++; return; }
      if (lastNode !== null && lastNode !== c.nodeId) moves++;
      lastNode = c.nodeId;
    });
    return { moves, drops };
  });
  // The newest run is still going when it reaches the latest poll and the device is online.
  const ongoing = (c: Connection, i: number) => i === 0 && c.online === props.data.client.online;
  return (
    <section class="card">
      <h2>{t("client.connections")}</h2>
      <Show when={runs().length} fallback={<p class="muted">{t("client.noConnections")}</p>}>
        <p class="muted small" style={{ "margin-bottom": "10px" }}>{t("client.connectionsSummary", summary())}</p>
        <ul class="events conn-list">
          <For each={shown()}>
            {(c, i) => (
              <li class={c.online ? "" : "offline"}>
                <span class="muted small" title={dateTime(c.from)}>{relative(c.from)}</span>
                <span class="msg">
                  <Show when={c.online} fallback={<><i class="swatch hollow" />{t("client.offlineRun")}</>}>
                    <i class="swatch" style={{ background: colors().get(c.nodeId ?? "") }} />
                    <b>{routerName(c)}</b> <BandBadge band={c.band} />
                  </Show>
                  <span class="muted small conn-span">
                    {dateTime(c.from)} – {ongoing(c, i()) ? t("client.now") : time(c.to)}
                    {" · "}{duration((ongoing(c, i()) ? Date.now() : Date.parse(c.to)) - Date.parse(c.from))}
                  </span>
                </span>
              </li>
            )}
          </For>
        </ul>
        <Show when={!all() && runs().length > 12}>
          <button class="ghost small" onClick={() => setAll(true)}>{t("client.showAll", { n: runs().length })}</button>
        </Show>
      </Show>
    </section>
  );
}

function Signal(props: { data: ClientHistory }) {
  const points = createMemo(() => props.data.samples.filter((s) => s.signal != null && s.signal > 0));
  // Break the line where samples are more than 20 min apart (offline, or Anoa was paused).
  const series = createMemo(() => {
    const x: number[] = [];
    const y: (number | null)[] = [];
    const s = points();
    for (let i = 0; i < s.length; i++) {
      const at = Date.parse(s[i].at) / 1000;
      const prev = i > 0 ? Date.parse(s[i - 1].at) / 1000 : at;
      // Points are per poll for short ranges, hourly beyond 7 days, and daily for data older than a year.
      const long = Date.parse(props.data.to) - Date.parse(props.data.from) > 7 * 86400_000;
      const maxGap = !long ? 20 * 60 : at < Date.now() / 1000 - 365 * 86400 ? 36 * 3600 : 2 * 3600;
      if (at - prev > maxGap) { x.push(at - 1); y.push(null); }
      x.push(at);
      y.push(s[i].signal!);
    }
    return { x, y };
  });
  return (
    <Show when={points().length > 1} fallback={<p class="muted">{t("client.noSignal")}</p>}>
      <TimeChart x={series().x} series={[{ label: "RSSI", color: "var(--accent)", values: series().y }]}
        from={Date.parse(props.data.from) / 1000} to={Date.parse(props.data.to) / 1000} min={0} />
    </Show>
  );
}

/** The latest log lines that mention this device, in plain words. Repeats in a row (lease renewals) are folded into one. */
function Activity(props: { mac: string }) {
  const [items, { refetch }] = createResource(() => props.mac, (mac) => api.logs({ device: mac, severity: "Debug", limit: 200 }).then(fold));
  return (
    <section class="card">
      <h2>
        {t("client.activity")}
        <span class="right row-inline">
          <RawToggle small />
          {/* Same severity as the list above, so the full log shows the lines summarised here. */}
          <a class="small" href={`#/logs?device=${encodeURIComponent(props.mac)}&severity=Debug`}>{t("client.activityAll")}</a>
        </span>
      </h2>
      <Show when={items()?.length} fallback={<p class="muted">{items.loading ? t("common.loading") : t("client.noActivity")}</p>}>
        <ul class="events">
          <For each={items()}>
            {(e) => (
              <li>
                <span class="muted small" title={e.oldest ? `${dateTime(e.oldest)} – ${dateTime(e.timestamp)}` : dateTime(e.timestamp)}>{relative(e.timestamp)}</span>
                <span class="msg">
                  <LogLine item={e} self={props.mac.toUpperCase()} onChanged={() => void refetch()} />
                  <Show when={e.times > 1}> <span class="muted small">{t("client.repeats", { n: e.times, since: relative(e.oldest!) })}</span></Show>
                </span>
              </li>
            )}
          </For>
        </ul>
      </Show>
    </section>
  );
}

type Folded = LogItem & { times: number; oldest?: string };

/** Newest first; a run of lines with the same meaning becomes one line with a count. Keeps the latest 12. */
function fold(items: LogItem[]): Folded[] {
  const out: Folded[] = [];
  const key = (l: LogItem) => (l.event ? `${l.event.kind}|${l.event.args.ip ?? ""}|${l.event.args.band ?? ""}` : `raw|${l.message}`);
  for (const l of items) {
    const last = out[out.length - 1];
    if (last && key(last) === key(l)) { last.times++; last.oldest = l.timestamp; continue; }
    out.push({ ...l, times: 1 });
  }
  return out.slice(0, 12);
}
