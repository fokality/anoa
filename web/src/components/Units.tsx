import { createSignal, For, Show } from "solid-js";
import { pauseBeforeRouterAdmin, type Unit, type UnitPollState } from "../api";
import { t, type I18nKey } from "../i18n";
import { relative } from "../format";
import { Icon } from "./Icon";

/** Pill colour for a router's polling state. */
export function stateClass(s: UnitPollState) {
  return s === "Ok" ? "ok" : s === "Rejected" ? "bad" : s === "Waiting" ? "" : "warn";
}

export const stateLabel = (s: UnitPollState) => t(`units.state.${s}` as I18nKey);

/** The name shown for a router: the user's name for it, else its role. */
export function unitLabel(u: Unit) {
  return u.name ?? (u.unit ? `${t("mesh.Agent")} ${u.unit}` : t("mesh.Controller"));
}

/** Which routers need a password in the .env file, as the lines to paste. */
function envLines(units: Unit[]) {
  return units
    .filter((u) => u.unit && (u.state === "NoPassword" || u.state === "Rejected"))
    .map((u) => `# ${unitLabel(u)} (${u.unit})\n${u.setting}=`)
    .join("\n");
}

/** Every router Anoa polls, how that is going, and what to add to .env for the ones it can't log in to. */
export function UnitsCard(props: { units: Unit[]; onPaused?: () => void }) {
  const [copied, setCopied] = createSignal(false);
  const missing = () => envLines(props.units);
  const needing = () => props.units.filter((u) => u.unit && (u.state === "NoPassword" || u.state === "Rejected")).length;
  const copy = () => {
    void navigator.clipboard?.writeText(missing() + "\n");
    setCopied(true);
    setTimeout(() => setCopied(false), 1500);
  };
  return (
    <section class="card units">
      <h2><Icon name="router" />{t("units.title")}</h2>
      <p class="muted small" style={{ "margin-top": 0 }}>{t("units.hint")}</p>
      <ul class="unit-list">
        <For each={props.units}>
          {(u) => (
            <li>
              <div class="unit-head">
                <span class="name">{unitLabel(u)}</span>
                <span class={`pill ${stateClass(u.state)}`}><span class="dot" />{stateLabel(u.state)}</span>
              </div>
              <div class="muted small">
                {u.unit ? t("mesh.Agent") : t("mesh.Controller")}
                <Show when={u.location}> · {u.location}</Show>
                <Show when={u.address}> · <span class="mono">{u.address}</span></Show>
                <Show when={u.unit}> · <span class="mono">{u.unit}</span></Show>
                <Show when={u.lastPollAt}> · {t("units.lastPoll", { t: relative(u.lastPollAt) })}</Show>
                <Show when={u.retryAt}> · {t("units.retry", { t: relative(u.retryAt) })}</Show>
              </div>
              <Show when={u.lastError && u.state !== "NoPassword"}><div class="muted small mono unit-error">{u.lastError}</div></Show>
              <Show when={u.unit && u.adminUrl}>
                <a class="small" href={u.adminUrl} target="_blank" rel="noopener" onClick={() => { pauseBeforeRouterAdmin(15); setTimeout(() => props.onPaused?.(), 800); }}>
                  {t("units.open")} <Icon name="external" size={12} />
                </a>
              </Show>
            </li>
          )}
        </For>
      </ul>
      <Show when={!props.units.some((u) => u.unit)}><p class="muted small">{t("units.noSatellites")}</p></Show>
      <Show when={missing()}>
        <div class="env-box">
          <div class="row">
            <strong>{t("units.envTitle")}</strong>
            <button class="ghost icon" style={{ "margin-left": "auto" }} title={t("common.copy")} aria-label={t("common.copy")} onClick={copy}>
              <Icon name="copy" />
            </button>
            <Show when={copied()}><span class="muted small">✓</span></Show>
          </div>
          <pre class="mono">{missing()}</pre>
          <p class="small" style={{ margin: 0 }}>{t("units.envHint")}</p>
          <Show when={needing() > 1}><p class="small muted" style={{ margin: "6px 0 0" }}>{t("units.envShared")}</p></Show>
        </div>
      </Show>
    </section>
  );
}
