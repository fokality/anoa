import { createMemo, createSignal, For, Show } from "solid-js";
import { api, type Band, type MeshNode, type TrafficInterface } from "../api";
import { t, type I18nKey } from "../i18n";
import { bandLabel } from "../format";
import { usePolling } from "../poll";
import { TimeChart } from "./Chart";

const ranges: { hours: number; label: I18nKey }[] = [
  { hours: 24, label: "range.24h" },
  { hours: 24 * 7, label: "range.7d" },
  { hours: 24 * 31, label: "range.31d" },
];

/** A port's name in the UI language: wan, lanN and wifi-* are the Buffalo connector's names; others are shown by band, else as reported. */
export function portLabel(name: string, band: Band) {
  if (name === "wan") return t("port.wan");
  const lan = /^lan(\d+)$/.exec(name);
  if (lan) return t("port.lan", { n: lan[1] });
  if (name.includes("guest")) return t("port.guest");
  if (band === "Ghz2_4" || band === "Ghz5" || band === "Ghz6") return t("port.wifi", { band: bandLabel(band) });
  return name;
}

const lanColours = ["#14b8a6", "#ec4899", "#64748b", "#84cc16"];
function portColour(name: string, band: Band) {
  if (name === "wan") return "var(--ok)";
  if (name.includes("guest")) return "#a16207";
  if (band === "Ghz2_4") return "var(--band-2)";
  if (band === "Ghz5") return "var(--band-5)";
  if (band === "Ghz6") return "var(--band-6)";
  const lan = /^lan(\d+)$/.exec(name);
  return lanColours[((lan ? Number(lan[1]) : 0) + lanColours.length - 1) % lanColours.length];
}

const order = (i: TrafficInterface) => (i.interface === "wan" ? 0 : i.interface.startsWith("lan") ? 1 : 2);

function count(n: number) {
  if (n >= 1e9) return `${(n / 1e9).toFixed(1)}G`;
  if (n >= 1e6) return `${(n / 1e6).toFixed(1)}M`;
  if (n >= 1e4) return `${(n / 1e3).toFixed(0)}k`;
  return n.toLocaleString();
}

/** Packets per second per port, for one router at a time, from the routers' cumulative packet counters. */
export function TrafficCard(props: { units: MeshNode[] }) {
  const [hours, setHours] = createSignal(24);
  const [data] = usePolling(hours, (h) => api.traffic(h), 60_000);
  // Routers with counters; undefined is the main router.
  const routers = createMemo(() => [...new Set((data.latest?.interfaces ?? []).map((i) => i.unit))]);
  const [picked, setPicked] = createSignal<string | undefined>();
  const unit = () => (routers().includes(picked()) ? picked() : routers()[0]);
  const routerName = (u: string | undefined) => {
    const node = u ? props.units.find((n) => n.key === u) : props.units.find((n) => n.role === "Controller");
    return node?.name ?? (u ? t("mesh.Agent") : t("mesh.Controller"));
  };

  const ports = createMemo(() => (data.latest?.interfaces ?? []).filter((i) => i.unit === unit())
    .sort((a, b) => order(a) - order(b) || a.interface.localeCompare(b.interface)));
  const active = () => ports().filter((p) => p.rxPackets + p.txPackets > 0);
  const idle = () => ports().filter((p) => p.rxPackets + p.txPackets === 0);
  const seconds = () => {
    const d = data.latest;
    return d ? (new Date(d.to).getTime() - new Date(d.from).getTime()) / 1000 : 1;
  };
  const x = createMemo(() => (data.latest?.buckets ?? []).map((b) => new Date(b).getTime() / 1000 + (data.latest!.bucketSeconds / 2)));
  const series = createMemo(() => active().map((p) => ({
    label: portLabel(p.interface, p.band),
    color: portColour(p.interface, p.band),
    values: p.rx.map((v, i) => (v == null && p.tx[i] == null ? null : (v ?? 0) + (p.tx[i] ?? 0))),
  })));
  const restarts = () => Math.max(0, ...ports().map((p) => p.restarts));

  return (
    <section class="card traffic">
      <h2>
        {t("traffic.title")}
        <span class="right segmented">
          <For each={ranges}>{(r) => <button class={hours() === r.hours ? "on" : ""} onClick={() => setHours(r.hours)}>{t(r.label)}</button>}</For>
        </span>
      </h2>
      <Show when={ports().length} fallback={<p class="muted">{data.loading && !data.latest ? t("common.loading") : t("traffic.empty")}</p>}>
        <div class="row" style={{ "margin-bottom": "8px" }}>
          <Show when={routers().length > 1}>
            <span class="segmented" role="group" aria-label={t("logs.router")}>
              <For each={routers()}>{(u) => <button class={unit() === u ? "on" : ""} onClick={() => setPicked(u)}>{routerName(u)}</button>}</For>
            </span>
          </Show>
          <span class="muted small">{t("traffic.hint")}</span>
        </div>
        <TimeChart x={x()} series={series()} height={200}
          from={data.latest ? new Date(data.latest.from).getTime() / 1000 : undefined}
          to={data.latest ? new Date(data.latest.to).getTime() / 1000 : undefined} />
        <div class="table-wrap">
          <table class="traffic-table">
            <thead>
              <tr>
                <th>{t("traffic.port")}</th><th class="num">{t("traffic.in")}</th><th class="num">{t("traffic.out")}</th>
                <th class="num">{t("traffic.rate")}</th><th class="num">{t("traffic.errors")}</th>
              </tr>
            </thead>
            <tbody>
              <For each={active()}>
                {(p) => (
                  <tr>
                    <td><span class="swatch" style={{ background: portColour(p.interface, p.band) }} />{portLabel(p.interface, p.band)}</td>
                    <td class="num">{count(p.rxPackets)}</td>
                    <td class="num">{count(p.txPackets)}</td>
                    <td class="num">{t("traffic.perSec", { n: ((p.rxPackets + p.txPackets) / seconds()).toFixed(1) })}</td>
                    <td class="num">
                      <Show when={p.rxErrors + p.txErrors > 0} fallback={<span class="muted">0</span>}>
                        <span class="pill warn">{count(p.rxErrors + p.txErrors)}</span>
                      </Show>
                    </td>
                  </tr>
                )}
              </For>
            </tbody>
          </table>
        </div>
        <Show when={idle().length}>
          <p class="muted small" style={{ margin: "8px 0 0" }}>{t("traffic.idle", { ports: idle().map((p) => portLabel(p.interface, p.band)).join(", ") })}</p>
        </Show>
        <Show when={restarts() > 0}><p class="muted small" style={{ margin: "4px 0 0" }}>{t("traffic.restarts", { n: restarts() })}</p></Show>
      </Show>
    </section>
  );
}
