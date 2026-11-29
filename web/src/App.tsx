import { createMemo, Match, onMount, Show, Switch } from "solid-js";
import { lang, setLang, t } from "./i18n";
import { admin, adminLogout, cycleTheme, refreshAdmin, route, theme } from "./store";
import { AdminDialog, openAdminDialog } from "./components/AdminDialog";
import { Icon } from "./components/Icon";
import { Overview } from "./pages/Overview";
import { Clients } from "./pages/Clients";
import { ClientDetail } from "./pages/ClientDetail";
import { Logs } from "./pages/Logs";
import { Config } from "./pages/Config";
import { Settings } from "./pages/Settings";

export function App() {
  onMount(() => {
    void refreshAdmin();
    setInterval(() => void refreshAdmin(), 60_000);
  });

  const path = createMemo(() => route().split("?")[0]);
  const query = createMemo(() => new URLSearchParams(route().split("?")[1] ?? ""));
  const clientMac = createMemo(() => /^\/clients\/(.+)$/.exec(path())?.[1]);

  return (
    <>
      <header class="topbar">
        <a class="brand" href="#/"><img src="/logo.png" alt="" width="28" height="28" />Anoa</a>
        <nav class="nav">
          <a href="#/" class={path() === "/" ? "active" : ""}>{t("nav.overview")}</a>
          <a href="#/clients" class={path().startsWith("/clients") ? "active" : ""}>{t("nav.clients")}</a>
          <a href="#/logs" class={path() === "/logs" ? "active" : ""}>{t("nav.logs")}</a>
          <a href="#/config" class={path() === "/config" ? "active" : ""}>{t("nav.config")}</a>
          <a href="#/settings" class={path() === "/settings" ? "active" : ""}>{t("nav.settings")}</a>
        </nav>
        <span class="spacer" />
        <div class="tools">
          <button class="ghost" onClick={() => setLang(lang() === "ja" ? "en" : "ja")} lang={lang() === "ja" ? "en" : "ja"}>{t("lang.switch")}</button>
          <button class="ghost icon" onClick={cycleTheme} title={t(`theme.${theme()}`)} aria-label={t(`theme.${theme()}`)}>
            <Icon name={theme() === "light" ? "sun" : theme() === "dark" ? "moon" : "monitor"} />
          </button>
          <Show when={admin().active} fallback={
            <button class="ghost" onClick={openAdminDialog} title={t("admin.enter")}><Icon name="lock" /><span class="hide-sm">{t("admin.enter")}</span></button>
          }>
            <button class="admin-on" onClick={() => void adminLogout()} title={t("admin.exit")}><Icon name="unlock" />{t("admin.active")}</button>
          </Show>
        </div>
      </header>
      <main>
        <Switch fallback={<Overview />}>
          <Match when={clientMac()}>{(mac) => <ClientDetail mac={decodeURIComponent(mac())} />}</Match>
          <Match when={path() === "/clients"}><Clients query={query()} /></Match>
          <Match when={path() === "/logs"}><Logs query={query()} /></Match>
          <Match when={path() === "/config"}><Config query={query()} /></Match>
          <Match when={path() === "/settings"}><Settings /></Match>
        </Switch>
      </main>
      <AdminDialog />
    </>
  );
}
