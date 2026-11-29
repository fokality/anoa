import { createEffect, createMemo, createSignal, For, on, onCleanup, onMount, Show } from "solid-js";
import { api, type Band, type MapDevice, type MeshNode, type NetworkMap as MapData } from "../api";
import { t } from "../i18n";
import { bandLabel, dateTime, relative } from "../format";
import { usePolling } from "../poll";
import { BandBadge } from "./Bits";
import { Icon } from "./Icon";

/** Groups under a router, in drawing order. */
const bandOrder: Band[] = ["Wired", "Ghz6", "Ghz5", "Ghz2_4", "Unknown"];
const bandColor: Record<Band, string> = {
  Wired: "var(--band-wired)", Ghz2_4: "var(--band-2)", Ghz5: "var(--band-5)", Ghz6: "var(--band-6)", Unknown: "var(--border)",
};
/** Devices whose router is no longer in the mesh (or was never known) go under this pseudo unit. */
const ORPHAN = "\u0000orphan";

interface Group { id: string; band: Band; devices: MapDevice[] }
interface Column { unit?: MeshNode; id: string; groups: Group[] }
interface Zone { label?: string; columns: Column[] }
interface Line { d: string; color: string; dashed: boolean; opacity?: number; vertical?: boolean; label?: string; lx?: number; ly?: number }

function loadOffline(): boolean {
  try { return localStorage.getItem("anoa.map.offline") !== "0"; } catch { return true; }
}

/**
 * The network as a diagram: one box per location, each router in its box, and the devices on it grouped by
 * wired and Wi-Fi band. Boxes are laid out with CSS; the lines between them are drawn in an SVG behind,
 * measured from the boxes after each layout.
 */
export function NetworkMap(props: { version: number }) {
  const [data, { refetch }] = usePolling(true, () => api.map(), 30_000);
  createEffect(on(() => props.version, () => void refetch(), { defer: true }));
  const [showOffline, setShowOffline] = createSignal(loadOffline());
  const toggleOffline = () => {
    const v = !showOffline();
    setShowOffline(v);
    try { localStorage.setItem("anoa.map.offline", v ? "1" : "0"); } catch { /* ignore */ }
  };
  const [copied, setCopied] = createSignal(false);
  const copy = async () => {
    const d = data.latest;
    if (!d) return;
    try {
      await navigator.clipboard.writeText(mermaid(d, zones(), showOffline()));
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch { /* clipboard blocked (plain http on some browsers) */ }
  };

  const zones = createMemo(() => (data.latest ? layout(data.latest, showOffline()) : []));
  const offlineCount = () => data.latest?.devices.filter((d) => !d.online).length ?? 0;

  return (
    <section class="card">
      <h2 class="map-head">
        {t("map.title")}
        <span class="right row">
          <Show when={offlineCount() > 0}>
            <label class="check small" title={t("map.offlineHint", { n: data.latest?.offlineDays ?? 31 })}>
              <input type="checkbox" checked={showOffline()} onChange={toggleOffline} />
              {t("map.showOffline")} ({offlineCount()})
            </label>
          </Show>
          <button class="ghost small" onClick={copy} title={t("map.copyMermaid")}>
            <Icon name="copy" size={14} />{copied() ? t("map.copied") : t("map.copyMermaid")}
          </button>
        </span>
      </h2>
      <Show when={data.latest} fallback={<p class="muted">{data.error ? String(data.error) : t("common.loading")}</p>}>
        {(d) => (
          <Show when={d().units.length} fallback={<p class="muted">{t("common.noData")}</p>}>
            <Diagram data={d()} zones={zones()} />
          </Show>
        )}
      </Show>
    </section>
  );
}

function Diagram(props: { data: MapData; zones: Zone[] }) {
  let root!: HTMLDivElement;
  const [lines, setLines] = createSignal<Line[]>([]);
  const [size, setSize] = createSignal({ w: 0, h: 0 });

  const draw = () => {
    if (!root) return;
    const base = root.getBoundingClientRect();
    const box = (id: string) => {
      const el = root.querySelector<HTMLElement>(`[data-box="${CSS.escape(id)}"]`);
      if (!el) return undefined;
      const r = el.getBoundingClientRect();
      return { l: r.left - base.left, t: r.top - base.top, r: r.right - base.left, b: r.bottom - base.top, cy: (r.top + r.bottom) / 2 - base.top };
    };
    const out: Line[] = [];
    const units = props.data.units;
    const controller = units.find((u) => u.role === "Controller") ?? units.find((u) => !u.parentId);

    // Internet -> upstream router -> main unit.
    const inet = box("internet"), up = box("upstream");
    if (inet && up) out.push({ d: `M${inet.r},${inet.cy} H${up.l}`, color: "var(--muted)", dashed: false });
    const main = controller && box("u:" + controller.id);
    if (up && main) {
      const x1 = up.l + 24, x2 = main.l + 24, my = (up.b + main.t) / 2;
      out.push({ d: `M${x1},${up.b} V${my} H${x2} V${main.t}`, color: "var(--muted)", dashed: false, label: t("map.wan"), lx: x1 + 6, ly: (up.b + my) / 2 + 4 });
    }

    // Backhaul between routers.
    for (const u of units) {
      if (!u.parentId) continue;
      const a = box("u:" + u.parentId), b = box("u:" + u.id);
      if (!a || !b) continue;
      const color = bandColor[u.backhaul];
      const label = u.backhaul !== "Unknown" ? t("map.backhaul", { band: bandLabel(u.backhaul) }) : undefined;
      if (b.l >= a.r + 8) {
        const mx = (a.r + b.l) / 2;
        out.push({ d: `M${a.r},${a.cy} H${mx} V${b.cy} H${b.l}`, color, dashed: true, label, lx: mx + 4, ly: Math.min(a.cy, b.cy) - 6 });
      } else {
        // Stacked (narrow screens): go round the right-hand side.
        const x = Math.max(a.r, b.r) + 14;
        out.push({ d: `M${a.r},${a.cy} H${x} V${b.cy} H${b.r}`, color, dashed: true, label, lx: x + 4, ly: (a.cy + b.cy) / 2, vertical: true });
      }
    }

    // Each router to its groups of devices: a trunk down the left, a branch to each group.
    for (const zone of props.zones)
      for (const col of zone.columns) {
        const u = box("u:" + col.id);
        if (!u) continue;
        const x = u.l + 18;
        const ys = col.groups.map((g) => box(g.id)).filter((gb) => !!gb).map((gb) => ({ y: gb!.t + 15, l: gb!.l }));
        if (ys.length === 0) continue;
        // A neutral trunk, then a branch per group in the band's colour (dashed for Wi-Fi).
        const last = ys[ys.length - 1].y;
        out.push({ d: `M${x},${u.b} V${last - 6} Q${x},${last} ${x + 6},${last}`, color: "var(--muted)", dashed: false, opacity: 0.45 });
        col.groups.forEach((g, i) => {
          if (!ys[i]) return;
          out.push({ d: `M${x + (i === ys.length - 1 ? 6 : 0)},${ys[i].y} H${ys[i].l}`, color: bandColor[g.band], dashed: g.band !== "Wired" });
        });
      }

    setLines(out);
    setSize({ w: root.scrollWidth, h: root.scrollHeight });
  };

  onMount(() => {
    const ro = new ResizeObserver(() => draw());
    ro.observe(root);
    onCleanup(() => ro.disconnect());
  });
  // Redraw after the boxes change.
  createEffect(on(() => [props.zones, props.data], () => requestAnimationFrame(draw)));

  return (
    <div class="nmap" ref={root}>
      <svg class="nmap-lines" width={size().w} height={size().h} aria-hidden="true">
        <For each={lines()}>
          {(l) => (
            <>
              <path d={l.d} fill="none" stroke={l.color} stroke-opacity={l.opacity} stroke-width="2" stroke-dasharray={l.dashed ? "5 4" : undefined} stroke-linecap="round" />
              <Show when={l.label}>
                <text x={l.lx} y={l.ly} class="nmap-label" text-anchor={l.vertical ? "middle" : undefined}
                  transform={l.vertical ? `rotate(90 ${l.lx} ${l.ly})` : undefined}>{l.label}</text>
              </Show>
            </>
          )}
        </For>
      </svg>
      <Show when={props.data.upstream}>
        {(up) => (
          <div class="nmap-top">
            <div class="nm-box nm-cloud" data-box="internet">{t("map.internet")}</div>
            <div class="nm-box nm-upstream" data-box="upstream" title={t("map.upstreamHint", { wan: up().wanAddress ?? "?" })}>
              <div class="name">{t("map.upstream")}</div>
              <div class="muted small mono">{up().address ?? "—"}</div>
            </div>
          </div>
        )}
      </Show>
      <div class="nmap-zones">
        <For each={props.zones}>
          {(zone) => (
            <div class={`nm-zone${zone.label ? "" : " unset"}`}>
              <div class="nm-zone-label">{zone.label ?? t("map.noLocation")}</div>
              <div class="nm-zone-cols">
                <For each={zone.columns}>{(col) => <UnitColumn col={col} />}</For>
              </div>
            </div>
          )}
        </For>
      </div>
    </div>
  );
}

function UnitColumn(props: { col: Column }) {
  const u = () => props.col.unit;
  return (
    <div class="nm-col">
      <div class="nm-box nm-unit" data-box={"u:" + props.col.id}>
        <Icon name="router" size={18} />
        <div>
          <div class="name">{u()?.name ?? (u() ? u()!.id : t("map.unknownNode"))}</div>
          <Show when={u()}>
            <div class="muted small">{t(`mesh.${u()!.role}`)}<Show when={u()!.address}> · <span class="mono">{u()!.address}</span></Show></div>
          </Show>
        </div>
      </div>
      <For each={props.col.groups}>
        {(g) => (
          <div class="nm-group" data-box={g.id}>
            <div class="nm-group-head small"><BandBadge band={g.band} /><span class="muted">{g.devices.filter((d) => d.online).length}</span></div>
            <div class="nm-devices">
              <For each={g.devices}>{(d) => <DeviceChip d={d} />}</For>
            </div>
          </div>
        )}
      </For>
      <Show when={props.col.groups.length === 0}><div class="muted small nm-none">{t("map.empty")}</div></Show>
    </div>
  );
}

function DeviceChip(props: { d: MapDevice }) {
  const level = () => {
    const v = props.d.signal ?? 0;
    return v >= 35 ? "ok" : v >= 25 ? "warn" : v > 0 ? "bad" : "";
  };
  const tip = () => [
    props.d.displayName,
    props.d.address,
    props.d.mac,
    props.d.band !== "Unknown" ? bandLabel(props.d.band) : undefined,
    props.d.signal ? `RSSI ${props.d.signal}` : undefined,
    props.d.online ? undefined : t("map.lastSeen", { t: dateTime(props.d.lastSeen) }),
  ].filter(Boolean).join("\n");
  return (
    <a class={`nm-dev${props.d.online ? "" : " offline"}`} href={`#/clients/${encodeURIComponent(props.d.mac)}`} title={tip()}>
      <Show when={props.d.online && props.d.band !== "Wired" && level()}><span class={`sig ${level()}`} /></Show>
      <span class="nm-dev-name">{props.d.displayName}</span>
      <Show when={!props.d.online}><span class="muted nm-ago">{relative(props.d.lastSeen)}</span></Show>
    </a>
  );
}

// ---- layout ----

function layout(data: MapData, showOffline: boolean): Zone[] {
  const units = data.units;
  // Routers in tree order: the main unit first, then the ones under it.
  const ordered: MeshNode[] = [];
  const visit = (u: MeshNode) => { if (ordered.includes(u)) return; ordered.push(u); units.filter((c) => c.parentId === u.id).forEach(visit); };
  units.filter((u) => !u.parentId || !units.some((p) => p.id === u.parentId))
    .sort((a, b) => (a.role === "Controller" ? -1 : 0) - (b.role === "Controller" ? -1 : 0)).forEach(visit);
  units.forEach(visit);

  const devices = data.devices.filter((d) => d.online || showOffline);
  const known = new Set(units.map((u) => u.id));
  const byNode = new Map<string, MapDevice[]>();
  for (const d of devices) {
    const key = d.nodeId && known.has(d.nodeId) ? d.nodeId : ORPHAN;
    byNode.set(key, [...(byNode.get(key) ?? []), d]);
  }

  const column = (id: string, unit?: MeshNode): Column => {
    const list = byNode.get(id) ?? [];
    const groups = bandOrder
      .map((band) => ({
        id: `g:${id}:${band}`,
        band,
        devices: list.filter((d) => d.band === band || (band === "Unknown" && !bandOrder.includes(d.band)))
          .sort((a, b) => Number(b.online) - Number(a.online) ||
            (a.online ? a.displayName.localeCompare(b.displayName) : Date.parse(b.lastSeen) - Date.parse(a.lastSeen))),
      }))
      .filter((g) => g.devices.length > 0);
    return { unit, id, groups };
  };

  // One zone per location (same text, ignoring case); routers without one get a zone each.
  const zones: Zone[] = [];
  const byLocation = new Map<string, Zone>();
  for (const u of ordered) {
    const loc = u.location?.trim();
    const key = loc?.toLowerCase();
    let zone = key ? byLocation.get(key) : undefined;
    if (!zone) {
      zone = { label: loc || undefined, columns: [] };
      zones.push(zone);
      if (key) byLocation.set(key, zone);
    }
    zone.columns.push(column(u.id, u));
  }
  if (byNode.has(ORPHAN)) zones.push({ columns: [column(ORPHAN)] });
  return zones;
}

// ---- Mermaid export (for READMEs) ----

function mermaid(data: MapData, zones: Zone[], showOffline: boolean): string {
  const q = (s: string) => `"${s.replace(/"/g, "#quot;")}"`;
  const ids = new Map<string, string>();
  const id = (key: string, prefix: string) => {
    if (!ids.has(key)) ids.set(key, `${prefix}${ids.size + 1}`);
    return ids.get(key)!;
  };
  const lines = ["flowchart TB"];
  const edges: string[] = [];
  if (data.upstream) {
    lines.push(`    internet((${q(t("map.internet"))}))`);
    lines.push(`    upstream[${q(`${t("map.upstream")}<br/>${data.upstream.address ?? ""}`)}]`);
    edges.push("    internet --- upstream");
  }
  zones.forEach((zone, zi) => {
    lines.push(`    subgraph zone${zi + 1}[${q(zone.label ?? t("map.noLocation"))}]`);
    for (const col of zone.columns) {
      const u = id(col.id, "r");
      const name = col.unit?.name ?? col.unit?.id ?? t("map.unknownNode");
      const detail = col.unit ? `<br/>${t(`mesh.${col.unit.role}`)}${col.unit.address ? ` ${col.unit.address}` : ""}` : "";
      lines.push(`        ${u}[${q(`<b>${name}</b>${detail}`)}]`);
      for (const g of col.groups)
        for (const d of g.devices) {
          if (!d.online && !showOffline) continue;
          const n = id(d.mac, "d");
          lines.push(`        ${n}[${q(d.online ? d.displayName : `${d.displayName} (${t("clients.offline").toLowerCase()})`)}]`);
          edges.push(g.band === "Wired" ? `    ${u} --- ${n}` : `    ${u} -.-|${q(bandLabel(g.band))}| ${n}`);
        }
    }
    lines.push("    end");
  });
  const main = data.units.find((u) => u.role === "Controller") ?? data.units[0];
  if (data.upstream && main) edges.unshift(`    upstream ---|${q(t("map.wan"))}| ${id(main.id, "r")}`);
  for (const u of data.units)
    if (u.parentId && ids.has(u.parentId) && ids.has(u.id))
      edges.splice(data.upstream ? 2 : 0, 0, `    ${ids.get(u.parentId)} <-.->|${q(t("map.backhaul", { band: bandLabel(u.backhaul) }))}| ${ids.get(u.id)}`);
  return [...lines, ...edges, ""].join("\n");
}
