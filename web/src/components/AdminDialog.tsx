import { createSignal, Show } from "solid-js";
import { t } from "../i18n";
import { admin, adminLogin } from "../store";
import { ApiError } from "../api";

let dialog: HTMLDialogElement | undefined;

export function openAdminDialog() {
  dialog?.showModal();
}

export function AdminDialog() {
  const [password, setPassword] = createSignal("");
  const [error, setError] = createSignal<string>();
  const [busy, setBusy] = createSignal(false);

  const submit = async (e: SubmitEvent) => {
    e.preventDefault();
    setBusy(true);
    setError();
    try {
      await adminLogin(password());
      setPassword("");
      dialog?.close();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : String(err));
    } finally {
      setBusy(false);
    }
  };

  return (
    <dialog ref={dialog} onClose={() => { setPassword(""); setError(); }}>
      <form onSubmit={submit}>
        <h2>{t("admin.title")}</h2>
        <Show when={admin().enabled} fallback={<p class="muted">{t("admin.disabled")}</p>}>
          <p class="muted small" style={{ margin: 0 }}>{t("admin.explain")}</p>
          <input type="password" autocomplete="current-password" placeholder={t("admin.password")} aria-label={t("admin.password")}
            value={password()} onInput={(e) => setPassword(e.currentTarget.value)} autofocus />
          <Show when={error()}><div class="error small">{error()}</div></Show>
        </Show>
        <div class="actions">
          <button type="button" onClick={() => dialog?.close()}>{t("common.cancel")}</button>
          <Show when={admin().enabled}>
            <button type="submit" class="primary" disabled={busy() || !password()}>{t("admin.submit")}</button>
          </Show>
        </div>
      </form>
    </dialog>
  );
}
