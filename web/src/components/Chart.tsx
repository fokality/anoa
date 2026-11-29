import { createEffect, createSignal, onCleanup, onMount } from "solid-js";
import uPlot from "uplot";
import "uplot/dist/uPlot.min.css";
import { theme } from "../store";
import { lang } from "../i18n";

/** Time under the mouse (Unix seconds), shared so other views on the page (the online timeline) can follow the chart and lead it. */
export const [hoverAt, setHoverAt] = createSignal<number | null>(null);
/** Where the chart's plot area sits inside its box, so a view above it can line up its time axis. */
export const [plotInset, setPlotInset] = createSignal<{ left: number; right: number } | null>(null);

export interface Series { label: string; color: string; values: (number | null)[] }

/** Axis tick label in the UI language, 24-hour clock; shows the date at midnight or when ticks are a day apart. */
function tick(sec: number, incr: number) {
  const d = new Date(sec * 1000);
  const loc = lang() === "ja" ? "ja-JP" : "en-GB";
  const date = d.toLocaleDateString(loc, { month: "numeric", day: "numeric" });
  if (incr >= 86400) return date;
  const hm = d.toLocaleTimeString(loc, { hour: "2-digit", minute: "2-digit", hour12: false });
  return d.getHours() === 0 && d.getMinutes() === 0 ? `${hm}\n${date}` : hm;
}

function cssVar(name: string) {
  return getComputedStyle(document.documentElement).getPropertyValue(name).trim();
}

/** Line chart over time. `x` is Unix seconds. Colours may be CSS variables like "var(--band-5)". */
export function TimeChart(props: { x: number[]; series: Series[]; height?: number; min?: number; max?: number; from?: number; to?: number }) {
  let el!: HTMLDivElement;
  let plot: uPlot | undefined;

  let tip: HTMLDivElement | undefined;
  let external = false; // true while moving the cursor to follow hoverAt, so it isn't echoed back

  const measure = (u: uPlot) => {
    const box = el.getBoundingClientRect(), over = u.over.getBoundingClientRect();
    setPlotInset({ left: over.left - box.left, right: box.right - over.right });
  };

  /** Time and value(s) under the cursor, in a small box beside it. Hidden off the line or over a gap. */
  const showTip = (u: uPlot) => {
    if (!tip) return;
    const i = u.cursor.idx;
    const vals = i == null ? [] : props.series.map((s, n) => ({ s, v: u.data[n + 1][i] })).filter((p) => p.v != null);
    if (i == null || !vals.length) { tip.hidden = true; return; }
    const loc = lang() === "ja" ? "ja-JP" : "en-GB";
    const when = new Date(u.data[0][i] * 1000).toLocaleString(loc, { month: "numeric", day: "numeric", hour: "2-digit", minute: "2-digit", hour12: false });
    tip.replaceChildren();
    const head = document.createElement("div"); head.className = "muted"; head.textContent = when; tip.appendChild(head);
    for (const p of vals) {
      const row = document.createElement("div");
      row.textContent = `${p.s.label} ${Math.round(p.v as number)}`;
      tip.appendChild(row);
    }
    tip.hidden = false;
    const left = u.cursor.left ?? 0, w = u.over.clientWidth;
    // Keep the box inside the plot: right of the cursor, or left of it near the right edge.
    tip.style.left = left + 12 + tip.offsetWidth > w ? `${left - 12 - tip.offsetWidth}px` : `${left + 12}px`;
    tip.style.top = "6px";
  };

  const resolve = (c: string) => (c.startsWith("var(") ? cssVar(c.slice(4, -1)) : c);

  const build = () => {
    plot?.destroy();
    const muted = cssVar("--muted");
    const grid = cssVar("--border");
    const axis = { stroke: muted, grid: { stroke: grid, width: 1 }, ticks: { stroke: grid, width: 1 } };
    const opts: uPlot.Options = {
      width: el.clientWidth || 600,
      height: props.height ?? 220,
      scales: {
        x: { time: true, range: props.from != null && props.to != null ? [props.from, props.to] : undefined },
        y: { range: (_u, lo, hi) => [props.min ?? Math.min(lo, 0), props.max ?? Math.max(hi + 5, 10)] },
      },
      axes: [{ ...axis, values: (_u, splits, _i, _space, incr) => splits.map((s) => tick(s, incr)) }, { ...axis, size: 40 }],
      series: [
        {},
        ...props.series.map((s) => ({ label: s.label, stroke: resolve(s.color), width: 2, spanGaps: false, points: { show: false } })),
      ],
      legend: { show: props.series.length > 1 },
      cursor: { drag: { x: false, y: false } },
      hooks: {
        init: [(u) => { tip = document.createElement("div"); tip.className = "chart-tip"; tip.hidden = true; u.over.appendChild(tip); }],
        setCursor: [(u) => {
          showTip(u);
          if (external) return;
          const left = u.cursor.left ?? -1;
          setHoverAt(left < 0 ? null : u.posToVal(left, "x"));
        }],
        ready: [(u) => measure(u)],
        setSize: [(u) => measure(u)],
      },
    };
    plot = new uPlot(opts, [props.x, ...props.series.map((s) => s.values)] as uPlot.AlignedData, el);
  };

  // Follow a hover on another view: move this chart's crosshair to the same time.
  createEffect(() => {
    const at = hoverAt();
    if (!plot || (plot.cursor.left ?? -1) >= 0 && at != null && Math.abs(plot.posToVal(plot.cursor.left!, "x") - at) < 1) return;
    external = true;
    try {
      plot.setCursor(at == null ? { left: -10, top: -10 } : { left: plot.valToPos(at, "x"), top: plot.over.clientHeight / 2 });
    } finally { external = false; }
  });

  onMount(() => {
    const ro = new ResizeObserver(() => plot?.setSize({ width: el.clientWidth, height: props.height ?? 220 }));
    ro.observe(el);
    onCleanup(() => { ro.disconnect(); plot?.destroy(); setPlotInset(null); setHoverAt(null); });
  });

  // Rebuild when data, theme or language change (theme colours are read from CSS variables).
  createEffect(() => {
    void props.x; void props.series; void theme(); void lang();
    build();
  });

  return <div class="chart" ref={el} />;
}
