import { createSignal } from "solid-js";
import { api, type AdminSession } from "./api";

// ---- theme ----
export type ThemeChoice = "system" | "light" | "dark";

function initialTheme(): ThemeChoice {
  try {
    const v = localStorage.getItem("anoa.theme");
    if (v === "light" || v === "dark") return v;
  } catch { /* ignore */ }
  return "system";
}

const [theme, setThemeSignal] = createSignal<ThemeChoice>(initialTheme());
export { theme };

export function cycleTheme() {
  const next: ThemeChoice = theme() === "system" ? "light" : theme() === "light" ? "dark" : "system";
  setThemeSignal(next);
  if (next === "system") delete document.documentElement.dataset.theme;
  else document.documentElement.dataset.theme = next;
  try {
    if (next === "system") localStorage.removeItem("anoa.theme");
    else localStorage.setItem("anoa.theme", next);
  } catch { /* ignore */ }
}

// ---- admin mode ----
const [admin, setAdmin] = createSignal<AdminSession>({ enabled: false, active: false });
export { admin };

export async function refreshAdmin() {
  try { setAdmin(await api.adminSession()); } catch { /* server unreachable; keep last */ }
}

export async function adminLogin(password: string) {
  setAdmin(await api.adminLogin(password));
}

export async function adminLogout() {
  await api.adminLogout();
  setAdmin({ ...admin(), active: false, expiresAt: undefined });
}

/** Call when an admin-only request returns 401: the session expired on the server. */
export function adminExpired() {
  setAdmin({ ...admin(), active: false, expiresAt: undefined });
}

// ---- hash router ----
const [route, setRoute] = createSignal(location.hash.slice(1) || "/");
window.addEventListener("hashchange", () => setRoute(location.hash.slice(1) || "/"));
export { route };
