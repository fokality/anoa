import { createSignal } from "solid-js";
import { lang, t } from "./i18n";
import type { Band } from "./api";

// A clock that ticks every 5 s so relative times stay fresh.
const [now, setNow] = createSignal(Date.now());
setInterval(() => setNow(Date.now()), 5000);
export { now };

export function relative(iso?: string): string {
  if (!iso) return t("common.never");
  const diff = Math.round((now() - Date.parse(iso)) / 1000);
  if (diff < -59) return t("time.inM", { n: Math.round(-diff / 60) });
  if (diff < 0) return t("time.inS", { n: -diff });
  if (diff < 10) return t("time.justNow");
  if (diff < 60) return t("time.sAgo", { n: diff });
  if (diff < 3600) return t("time.mAgo", { n: Math.floor(diff / 60) });
  if (diff < 86400) return t("time.hAgo", { n: Math.floor(diff / 3600) });
  return t("time.dAgo", { n: Math.floor(diff / 86400) });
}

const locale = () => (lang() === "ja" ? "ja-JP" : "en-GB");

export function dateTime(iso?: string): string {
  if (!iso) return "—";
  return new Date(iso).toLocaleString(locale(), { year: "numeric", month: "short", day: "numeric", hour: "2-digit", minute: "2-digit" });
}

export function time(iso?: string): string {
  if (!iso) return "—";
  return new Date(iso).toLocaleTimeString(locale(), { hour: "2-digit", minute: "2-digit" });
}

export function bandLabel(b: Band): string {
  return t(`band.${b}` as Parameters<typeof t>[0]);
}

/** Parses a .NET TimeSpan string ("00:03:00" or "1.00:00:00") into minutes. */
export function timeSpanMinutes(ts: string): number {
  const m = /^(?:(\d+)\.)?(\d+):(\d+):(\d+)/.exec(ts);
  if (!m) return 0;
  return (Number(m[1] ?? 0) * 24 + Number(m[2])) * 60 + Number(m[3]) + Number(m[4]) / 60;
}

/** Log timestamp: "27 Nov 14:03:22" (date omitted for today). */
export function logTime(iso: string): string {
  const d = new Date(iso);
  const sameDay = d.toDateString() === new Date(now()).toDateString();
  const t = d.toLocaleTimeString(locale(), { hour: "2-digit", minute: "2-digit", second: "2-digit", hour12: false });
  return sameDay ? t : `${d.toLocaleDateString(locale(), { month: "short", day: "numeric" })} ${t}`;
}

/** A length of time, e.g. "45 min", "2 h 5 min", "3 d 4 h". */
export function duration(ms: number): string {
  const m = Math.max(0, Math.round(ms / 60_000));
  if (m < 60) return t("dur.m", { m });
  const h = Math.floor(m / 60);
  if (h < 24) return t("dur.hm", { h, m: m % 60 });
  return t("dur.dh", { d: Math.floor(h / 24), h: h % 24 });
}
