import { createSignal, Show } from "solid-js";
import { t } from "../i18n";
import { admin, adminExpired } from "../store";
import { api, ApiError, pauseBeforeRouterAdmin, type Overview } from "../api";
import { Icon } from "./Icon";

export function RouterCard(props: { data: Overview; onChanged: () => void }) {
  const [creds, setCreds] = createSignal<{ username?: string; password?: string }>();
  const [shown, setShown] = createSignal(false);
  const r = () => props.data.router;

  const reveal = async () => {
    if (shown()) { setShown(false); return; }
    try {
      setCreds(await api.routerPassword());
      setShown(true);
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) adminExpired();
    }
  };

  return (
    <section class="card">
      <h2><Icon name="router" />{t("router.title")}</h2>
      <dl class="kv">
        <dt>{t("router.model")}</dt><dd>{[r().vendor, r().model].filter(Boolean).join(" ") || "—"}</dd>
        <dt>{t("router.firmware")}</dt><dd>{r().firmware ?? "—"}</dd>
        <Show when={r().mode}><dt>{t("router.mode")}</dt><dd>{r().mode}</dd></Show>
        <Show when={admin().active}>
          <dt>{t("router.username")}</dt>
          <dd class="mono">{shown() ? creds()?.username ?? "—" : "••••••"}</dd>
          <dt>{t("router.password")}</dt>
          <dd class="secret">
            <span class="value">{shown() ? creds()?.password ?? "—" : "••••••"}</span>
            <button class="ghost icon" title={shown() ? t("common.hide") : t("common.show")} onClick={reveal}>
              <Icon name={shown() ? "eyeOff" : "eye"} />
            </button>
            <Show when={shown() && creds()?.password}>
              <button class="ghost icon" title={t("common.copy")} onClick={() => navigator.clipboard?.writeText(creds()!.password!)}>
                <Icon name="copy" />
              </button>
            </Show>
          </dd>
        </Show>
      </dl>
      <div class="row" style={{ "margin-top": "14px" }}>
        <a class="btn primary" href={r().adminUrl} target="_blank" rel="noopener"
          onClick={() => { pauseBeforeRouterAdmin(15); setTimeout(props.onChanged, 800); }}>
          <Icon name="pause" />{t("router.pauseOpen")}
        </a>
      </div>
      <p class="muted small" style={{ margin: "8px 0 0" }}>{t("router.pauseHint")}</p>
    </section>
  );
}
