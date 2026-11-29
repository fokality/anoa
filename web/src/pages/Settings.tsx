import { createResource, createSignal, Show } from "solid-js";
import { api, type Storage } from "../api";
import { t } from "../i18n";
import { dateTime, relative } from "../format";
import { usePolling } from "../poll";
import { admin } from "../store";
import { CollectorCard } from "../components/CollectorCard";
import { UnitsCard } from "../components/Units";

function bytes(n: number) {
  if (n < 1024) return `${n} B`;
  const units = ["KB", "MB", "GB"];
  let v = n / 1024, i = 0;
  while (v >= 1024 && i < units.length - 1) { v /= 1024; i++; }
  return `${v.toFixed(v < 10 ? 1 : 0)} ${units[i]}`;
}

export function Settings() {
  const [collector, { mutate }] = usePolling(true, () => api.collector(), 15_000);
  const [health] = createResource(() => api.health());
  const [units, { refetch: refetchUnits }] = usePolling(true, () => api.units(), 15_000);

  return (
    <>
      <div class="page-head"><h1>{t("settings.title")}</h1></div>
      <Show when={units.latest}>{(u) => <div style={{ "margin-bottom": "16px" }}><UnitsCard units={u()} onPaused={() => void refetchUnits()} /></div>}</Show>
      <div class="grid two">
        <div class="stack">
          <Show when={collector.latest}>{(s) => <CollectorCard state={s()} onChange={(n) => mutate(n)} />}</Show>
          <section class="card">
            <h2>{t("settings.about")}</h2>
            <dl class="kv">
              <dt>{t("settings.version")}</dt><dd class="mono">{health()?.version ?? "—"}</dd>
              <dt>{t("settings.connector")}</dt><dd>{health()?.connector.displayName ?? "—"}</dd>
              <dt>{t("settings.adminUrl")}</dt><dd><Show when={health()} fallback="—"><a href={health()!.adminUrl} target="_blank" rel="noopener">{health()!.adminUrl}</a></Show></dd>
              <dt>{t("settings.adminMode")}</dt><dd>{admin().enabled ? t("settings.adminOn") : t("settings.adminOff")}</dd>
            </dl>
          </section>
        </div>
        <StorageCard />
      </div>
    </>
  );
}

function StorageCard() {
  const [data, { mutate }] = createResource(() => api.storage());
  const [busy, setBusy] = createSignal<"run" | "compact">();
  const run = async (kind: "run" | "compact", f: () => Promise<Storage>) => {
    setBusy(kind);
    try { mutate(await f()); } finally { setBusy(); }
  };
  const rows = (...tables: string[]) => tables.reduce((n, tb) => n + (data()?.rows[tb] ?? 0), 0).toLocaleString();
  return (
    <section class="card">
      <h2>{t("settings.storage")}</h2>
      <Show when={data()} fallback={<p class="muted">{data.error ? String(data.error) : t("common.loading")}</p>}>
        {(s) => (
          <>
            <p class="muted small" style={{ "margin-top": 0 }}>
              {t("settings.policy", { full: s().policy.fullDetailDays, hourly: s().policy.hourlyDays, logs: s().policy.debugLogDays })}
            </p>
            <dl class="kv">
              <dt>{t("settings.size")}</dt><dd>{bytes(s().sizeBytes)}</dd>
              <dt>{t("settings.raw")}</dt>
              <dd>{rows("poll")} <Show when={s().oldestPoll}><span class="muted small">({t("settings.since", { t: dateTime(s().oldestPoll) })})</span></Show></dd>
              <dt>{t("settings.hourly")}</dt>
              <dd>{rows("poll_rollup")} <Show when={s().oldestHourly}><span class="muted small">({t("settings.since", { t: dateTime(s().oldestHourly) })})</span></Show></dd>
              <Show when={s().oldestDaily}>
                <dt>{t("settings.daily")}</dt><dd><span class="muted small">{t("settings.since", { t: dateTime(s().oldestDaily) })}</span></dd>
              </Show>
              <dt>{t("settings.logs")}</dt>
              <dd>{rows("log_entry")} <Show when={s().oldestLog}><span class="muted small">({t("settings.since", { t: dateTime(s().oldestLog) })})</span></Show></dd>
              <dt>{t("settings.devices")}</dt><dd>{rows("device")}</dd>
              <dt>{t("settings.lastRun")}</dt>
              <dd>
                <Show when={s().lastRun} fallback="—">
                  {(r) => t("settings.lastRunResult", {
                    t: relative(r().ranAt), hours: r().hoursRolledUp, days: r().daysRolledUp,
                    rows: (r().rawRowsDeleted + r().hourlyRowsDeleted + r().logsDeleted).toLocaleString(),
                  })}
                </Show>
              </dd>
            </dl>
            <div class="row" style={{ "margin-top": "14px" }}>
              <button disabled={!!busy()} onClick={() => run("run", api.runRetention)}>{busy() === "run" ? t("common.loading") : t("settings.runNow")}</button>
              <button disabled={!!busy()} onClick={() => run("compact", api.compact)}>{busy() === "compact" ? t("common.loading") : t("settings.compact")}</button>
            </div>
            <p class="muted small" style={{ margin: "8px 0 0" }}>{t("settings.compactHint")}</p>
          </>
        )}
      </Show>
    </section>
  );
}
