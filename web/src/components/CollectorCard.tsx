import { createSignal, For, Show } from "solid-js";
import { t } from "../i18n";
import { api, type CollectorState } from "../api";
import { relative, time, timeSpanMinutes } from "../format";
import { Icon } from "./Icon";

const intervals = [1, 2, 3, 5, 10, 15];

export function CollectorCard(props: { state: CollectorState; onChange: (s: CollectorState) => void }) {
  const [busy, setBusy] = createSignal(false);
  const s = () => props.state;
  const run = async (f: () => Promise<CollectorState>) => {
    setBusy(true);
    try { props.onChange(await f()); } finally { setBusy(false); }
  };
  const minutes = () => Math.round(timeSpanMinutes(s().interval));
  const pillClass = () => (s().mode === "Paused" ? "warn" : s().lastOutcome && s().lastOutcome !== "ok" ? "bad" : "ok");
  const takeover = () => s().mode === "Paused" && s().pauseReason === "Someone else logged in to the router admin.";

  return (
    <section class="card">
      <h2>
        {t("collector.title")}
        <span class={`pill ${pillClass()}`}><span class="dot" />{t(`collector.${s().mode}`)}</span>
        <Show when={s().modeUntil}><span class="muted small">{t("collector.until", { t: time(s().modeUntil) })}</span></Show>
      </h2>
      <Show when={takeover()}><div class="notice small">{t("collector.takeover")}</div></Show>
      <Show when={s().lastError}><div class="error small" style={{ "margin-bottom": "12px" }}>{s().lastError}</div></Show>
      <dl class="kv">
        <dt>{t("collector.every")}</dt>
        <dd>
          <select value={minutes()} disabled={busy()} aria-label={t("collector.every")}
            onChange={(e) => run(() => api.setInterval(Number(e.currentTarget.value)))}>
            <For each={intervals.includes(minutes()) ? intervals : [...intervals, minutes()].sort((a, b) => a - b)}>
              {(m) => <option value={m}>{t("collector.minutes", { n: m })}</option>}
            </For>
          </select>
        </dd>
        <dt>{t("collector.lastPoll")}</dt>
        <dd>{relative(s().lastPollAt)} <Show when={s().lastOutcome && s().lastOutcome !== "ok"}><span class="muted">({s().lastOutcome})</span></Show></dd>
        <Show when={s().mode !== "Paused"}>
          <dt>{t("collector.nextPoll")}</dt><dd>{relative(s().nextPollAt)}</dd>
        </Show>
      </dl>
      <div class="row" style={{ "margin-top": "14px" }}>
        <Show when={s().mode === "Normal"}>
          <button disabled={busy()} onClick={() => run(() => api.boost())}><Icon name="bolt" />{t("collector.boost")}</button>
          <button disabled={busy()} onClick={() => run(() => api.pause())}><Icon name="pause" />{t("collector.pause")}</button>
        </Show>
        <Show when={s().mode === "Boost"}>
          <button disabled={busy()} onClick={() => run(() => api.resume())}>{t("collector.stopBoost")}</button>
        </Show>
        <Show when={s().mode === "Paused"}>
          <button class="primary" disabled={busy()} onClick={() => run(() => api.resume())}><Icon name="play" />{t("collector.resume")}</button>
        </Show>
      </div>
    </section>
  );
}
