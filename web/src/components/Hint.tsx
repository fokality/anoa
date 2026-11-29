import type { Client } from "../api";
import { t, type I18nKey } from "../i18n";

/** Short clue for lists: the maker, plus a kind guessed from the maker ("Daikin Industries · Home appliance?") when the user hasn't named the device. A guess from the name would only repeat the name. */
export function hintText(c: Client): string | undefined {
  const kind = !c.nickname && c.hint.kind && c.hint.source === "Vendor" ? `${t(`hint.kind.${c.hint.kind}` as I18nKey)}?` : undefined;
  return [c.hint.vendor, kind].filter(Boolean).join(" · ") || undefined;
}
