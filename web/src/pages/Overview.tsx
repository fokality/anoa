import { createMemo, createSignal, For, Show, type JSX } from "solid-js";
import { api, type Band, type MeshNode, type Overview as OverviewData } from "../api";
import { t } from "../i18n";
import { bandLabel, dateTime, relative } from "../format";
import { usePolling } from "../poll";
import { RouterCard } from "../components/RouterCard";
import { CollectorCard } from "../components/CollectorCard";
import { BandBadge } from "../components/Bits";
import { LogLine, RawToggle } from "../components/LogLine";
import { Icon } from "../components/Icon";
import { NetworkMap } from "../components/NetworkMap";
import { stateLabel } from "../components/Units";
import { TrafficCard } from "../components/Traffic";

const bands: Band[] = ["Wired", "Ghz2_4", "Ghz5", "Ghz6"];

export function Overview() {
  const [data, { refetch, mutate }] = usePolling(true, () => api.overview(), 15_000);
  // Bumped when a unit is renamed, so the map reloads too.
  const [labels, setLabels] = createSignal(0);

  return (
    <Show when={data.latest} fallback={<Show when={data.error} fallback={<p class="muted">{t("common.loading")}</p>}><div class="error">{String(data.error)}</div></Show>}>
      {(d) => (
        <>
          <div class="page-head">
            <h1>{t("nav.overview")}</h1>
            <span class="muted small">{d().asOf ? t("common.updated", { t: relative(d().asOf) }) : t("common.noData")}</span>
          </div>
          <div class="stack">
            <div class="grid">
              <RouterCard data={d()} onChanged={() => void refetch()} />
              <CollectorCard state={d().collector} onChange={(s) => mutate({ ...d(), collector: s })} />
              <ClientsSummary data={d()} />
            </div>
            <div class="grid two">
              <Network data={d()} />
              <Mesh nodes={d().mesh} onChanged={() => { void refetch(); setLabels((n) => n + 1); }} />
            </div>
            <NetworkMap version={labels()} />
            <TrafficCard units={d().mesh} />
            <Events data={d()} />
          </div>
        </>
      )}
    </Show>
  );
}

function ClientsSummary(props: { data: OverviewData }) {
  const total = () => props.data.clients.online;
  const count = (b: Band) => props.data.clients.byBand[b] ?? 0;
  return (
    <section class="card">
      <h2>{t("clients.title")}<a class="right small" href="#/clients">{t("nav.clients")} →</a></h2>
      <div class="big">{total()}</div>
      <div class="muted">{t("clients.online", { n: total() })}</div>
      <div class="bandbar" role="img" aria-label={t("clients.byBand")}>
        <For each={bands}>{(b) => <span class={b} style={{ width: `${total() ? (count(b) / total()) * 100 : 0}%` }} />}</For>
      </div>
      <div class="legend small">
        <For each={bands.filter((b) => count(b) > 0)}>{(b) => <span><BandBadge band={b} /> {count(b)}</span>}</For>
      </div>
    </section>
  );
}

function Network(props: { data: OverviewData }) {
  const n = () => props.data.network;
  const row = (k: string, v: JSX.Element) => <><dt>{k}</dt><dd>{v}</dd></>;
  return (
    <section class="card">
      <h2>
        {t("wan.title")}
        <Show when={n()}>
          <span class={`pill ${n()!.wan.connected ? "ok" : "bad"}`}><span class="dot" />{n()!.wan.connected ? t("wan.connected") : t("wan.disconnected")}</span>
        </Show>
      </h2>
      <Show when={n()} fallback={<p class="muted">{t("common.noData")}</p>}>
        {(s) => (
          <dl class="kv">
            {row(t("wan.type"), s().wan.connectionType ?? "—")}
            {row(t("wan.address"), <span class="mono">{s().wan.address ?? "—"}</span>)}
            {row(t("wan.gateway"), <span class="mono">{s().wan.gateway ?? "—"}</span>)}
            {row(t("wan.dns"), <span class="mono">{s().wan.dnsServers.join(", ") || "—"}</span>)}
            <Show when={s().ipv6}>
              {(v6) => (
                <>
                  {row(t("ipv6.title"), <span class={`pill ${v6().connected ? "ok" : "bad"}`}><span class="dot" />{v6().mode ?? (v6().connected ? t("wan.connected") : t("wan.disconnected"))}</span>)}
                  <Show when={v6().globalAddresses.length}>{row(t("ipv6.addresses"), <span class="mono">{v6().globalAddresses.join(", ")}</span>)}</Show>
                </>
              )}
            </Show>
            {row(t("lan.title"), <span class="mono">{s().lan.address ?? "—"}{s().lan.subnetMask ? ` / ${s().lan.subnetMask}` : ""}</span>)}
            <Show when={s().lan.dhcpServerEnabled != null}>{row(t("lan.dhcp"), s().lan.dhcpServerEnabled ? t("common.yes") : t("common.no"))}</Show>
          </dl>
        )}
      </Show>
    </section>
  );
}

function Mesh(props: { nodes: MeshNode[]; onChanged: () => void }) {
  const [editing, setEditing] = createSignal<string>();
  // Each refresh brings new node objects, which would rebuild an open form and lose what was typed.
  // While a form is open, keep showing the nodes as they were when it opened.
  const nodes = createMemo<MeshNode[]>((prev) => (editing() && prev ? prev : props.nodes));
  const roots = () => nodes().filter((n) => !n.parentId || !nodes().some((p) => p.id === n.parentId));
  const children = (id: string) => nodes().filter((n) => n.parentId === id);
  const locations = () => [...new Set(nodes().map((n) => n.location).filter((l): l is string => !!l))];

  const Node = (p: { node: MeshNode; child?: boolean }) => (
    <>
      <Show when={editing() === p.node.key} fallback={
        <div class={`node${p.child ? " child" : ""}`}>
          <div>
            <div class="name">{p.node.name ?? p.node.id}</div>
            <div class="muted small">
              <Show when={p.node.location}>{p.node.location} · </Show>
              {t(`mesh.${p.node.role}`)}
              <Show when={p.node.address}> · <span class="mono">{p.node.address}</span></Show>
              <Show when={p.child && p.node.backhaul !== "Unknown"}> · {t("mesh.backhaul")} {bandLabel(p.node.backhaul)}</Show>
            </div>
            <Show when={p.node.polling && p.node.polling !== "Ok" && p.node.polling !== "Waiting" && p.node.polling}>
              {(st) => (
                <div class={`small polling ${st() === "Rejected" ? "bad" : ""}`}>
                  {t("mesh.pollingIssue", { state: stateLabel(st()).toLowerCase() })} <a href="#/settings">{t("mesh.fix")} →</a>
                </div>
              )}
            </Show>
          </div>
          <button class="ghost icon" title={t("mesh.edit")} aria-label={t("mesh.edit")} onClick={() => setEditing(p.node.key)}><Icon name="edit" /></button>
          <div class="count"><a href={`#/clients?node=${encodeURIComponent(p.node.id)}`}>{t("mesh.clients", { n: p.node.clients })}</a></div>
        </div>
      }>
        <UnitForm node={p.node} child={p.child} locations={locations()} onDone={(saved) => { setEditing(undefined); if (saved) props.onChanged(); }} />
      </Show>
      <For each={children(p.node.id)}>{(c) => <Node node={c} child />}</For>
    </>
  );
  return (
    <section class="card">
      <h2>{t("mesh.title")}</h2>
      <Show when={nodes().length} fallback={<p class="muted">{t("common.noData")}</p>}>
        <div class="mesh"><For each={roots()}>{(n) => <Node node={n} />}</For></div>
      </Show>
    </section>
  );
}

function UnitForm(props: { node: MeshNode; child?: boolean; locations: string[]; onDone: (saved: boolean) => void }) {
  // The name field shows only a name the user set; the router's own name is the placeholder.
  const [name, setName] = createSignal(props.node.name !== props.node.reportedName ? props.node.name ?? "" : "");
  const [location, setLocation] = createSignal(props.node.location ?? "");
  const [error, setError] = createSignal<string>();
  const listId = `unit-locations-${props.node.id}`;
  const save = async (e: SubmitEvent) => {
    e.preventDefault();
    try {
      await api.setUnitLabel(props.node.key, name().trim() || null, location().trim() || null);
      props.onDone(true);
    } catch (err) { setError(String(err)); }
  };
  return (
    <form class={`node unit-form${props.child ? " child" : ""}`} onSubmit={save} onKeyDown={(e) => { if (e.key === "Escape") props.onDone(false); }}>
      <label>
        <span class="muted small">{t("mesh.name")}</span>
        <input type="text" value={name()} placeholder={props.node.reportedName ?? props.node.id} maxLength={64} autofocus
          onInput={(e) => setName(e.currentTarget.value)} />
      </label>
      <label>
        <span class="muted small">{t("mesh.location")}</span>
        <input type="text" value={location()} placeholder={t("mesh.locationPlaceholder")} maxLength={64} list={listId}
          onInput={(e) => setLocation(e.currentTarget.value)} />
        <datalist id={listId}><For each={props.locations}>{(l) => <option value={l} />}</For></datalist>
      </label>
      <div class="row">
        <button type="submit" class="primary">{t("common.save")}</button>
        <button type="button" onClick={() => props.onDone(false)}>{t("common.cancel")}</button>
      </div>
      <Show when={props.node.reportedName}><div class="muted small full">{t("mesh.reported", { name: props.node.reportedName! })}</div></Show>
      <Show when={error()}><div class="error full">{error()}</div></Show>
    </form>
  );
}

function Events(props: { data: OverviewData }) {
  return (
    <section class="card">
      <h2>{t("events.title")}<RawToggle small class="right" /></h2>
      <Show when={props.data.recentEvents.length} fallback={<p class="muted">{t("events.empty")}</p>}>
        <ul class="events">
          <For each={props.data.recentEvents}>
            {(e) => (
              <li>
                <span class="muted small" title={dateTime(e.timestamp)}>{relative(e.timestamp)}</span>
                <span class="msg">
                  <span class={`pill ${e.severity === "Error" ? "bad" : e.severity === "Warning" ? "warn" : ""}`}>{e.category}</span> <LogLine item={e} />
                </span>
              </li>
            )}
          </For>
        </ul>
      </Show>
    </section>
  );
}
