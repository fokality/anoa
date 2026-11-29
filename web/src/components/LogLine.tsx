import { createSignal, For, JSX, Show } from "solid-js";
import { api, type Band, type LogItem, type LogRef } from "../api";
import { t, type I18nKey } from "../i18n";

/** Lines are readable (device names, plain words) unless the viewer switched to raw. Remembered per browser. */
const [rawLogs, setRawLogsSignal] = createSignal(load());
function load() { try { return localStorage.getItem("anoa.logs.raw") === "1"; } catch { return false; } }
export { rawLogs };
export function setRawLogs(v: boolean) {
  setRawLogsSignal(v);
  try { if (v) localStorage.setItem("anoa.logs.raw", "1"); else localStorage.removeItem("anoa.logs.raw"); } catch { /* ignore */ }
}

/** "Readable | As written" switch. One setting for every view that shows log lines. */
export function RawToggle(props: { small?: boolean; class?: string; style?: JSX.CSSProperties }) {
  return (
    <span class={`segmented${props.small ? " small" : ""}${props.class ? ` ${props.class}` : ""}`} style={props.style} role="group" aria-label={t("logs.view")}>
      <button class={!rawLogs() ? "on" : ""} aria-pressed={!rawLogs()} onClick={() => setRawLogs(false)}>{t("logs.readable")}</button>
      <button class={rawLogs() ? "on" : ""} aria-pressed={rawLogs()} onClick={() => setRawLogs(true)}>{t("logs.raw")}</button>
    </span>
  );
}

const phrased = new Set(["wifi.joined", "dhcp.discover", "dhcp.offer", "dhcp.request", "dhcp.ack", "dhcp.nak", "dhcp.release",
  "dhcp6.info-request", "dhcp6.reply", "dhcp6.unknown"]);

/** One log message: in plain words with device chips, or as the router wrote it. */
/** `self` is the device whose page this is: it is named but not linked. */
export function LogLine(props: { item: LogItem; onChanged?: () => void; self?: string }) {
  return (
    <Show when={!rawLogs()} fallback={<span title={props.item.message}>{props.item.message}</span>}>
      <Show when={props.item.event && phrased.has(props.item.event.kind)} fallback={<Annotated item={props.item} onChanged={props.onChanged} self={props.self} />}>
        <Phrase item={props.item} onChanged={props.onChanged} self={props.self} />
      </Show>
    </Show>
  );
}

/** "{device} got {ip}" with the placeholders filled in. The raw line is the tooltip. */
function Phrase(props: { item: LogItem; onChanged?: () => void; self?: string }) {
  const ev = () => props.item.event!;
  const subject = () => subjectRef(props.item);
  const key = () => {
    const k = `logev.${ev().kind}`;
    return (ev().kind === "wifi.joined" && !ev().args.band ? `${k}.noband` : k) as I18nKey;
  };
  const parts = () => t(key()).split(/(\{\w+\})/).filter((p) => p);
  const fill = (p: string): JSX.Element => {
    switch (p) {
      case "{device}": {
        const r = subject();
        return r ? <DeviceChip r={r} onChanged={props.onChanged} self={props.self} /> : <span class="mono">{ev().args.mac ?? ev().args.ip ?? "?"}</span>;
      }
      case "{ip}": return <span class="mono">{ev().args.ip}</span>;
      case "{band}": return <span>{t(`band.${ev().args.band as Band}` as I18nKey)}</span>;
      case "{iface}": return <span class="mono">{ev().args.iface}</span>;
      default: return p;
    }
  };
  return <span title={props.item.message}><For each={parts()}>{(p) => fill(p)}</For></span>;
}

/** The device a line is about: the MAC it names, else the address it came from. */
function subjectRef(item: LogItem): LogRef | undefined {
  const refs = item.refs ?? [];
  const mac = item.event?.args.mac?.toUpperCase();
  return (mac ? refs.find((r) => r.kind === "Mac" && r.mac === mac) : undefined)
    ?? refs.find((r) => r.kind === "Ipv6" && r.text === item.event?.args.ip)
    ?? refs.find((r) => r.kind === "Mac");
}

/** A line with no known phrasing: the router's text, with each MAC shown as its device. */
function Annotated(props: { item: LogItem; onChanged?: () => void; self?: string }) {
  const pieces = () => {
    const msg = props.item.message;
    const out: (string | LogRef)[] = [];
    let at = 0;
    for (const r of props.item.refs ?? []) {
      if (!r.mac || r.kind === "Ipv4") continue; // addresses stay as written; only hardware ids become names
      if (r.start > at) out.push(msg.slice(at, r.start));
      out.push(r);
      at = r.start + r.length;
    }
    out.push(msg.slice(at));
    return out;
  };
  return <span><For each={pieces()}>{(p) => (typeof p === "string" ? p : <DeviceChip r={p} onChanged={props.onChanged} self={props.self} />)}</For></span>;
}

/** A device name linking to its page; an unknown one can be named in place. */
export function DeviceChip(props: { r: LogRef; onChanged?: () => void; self?: string }) {
  const [editing, setEditing] = createSignal(false);
  const [value, setValue] = createSignal("");
  const [busy, setBusy] = createSignal(false);
  const title = () => (props.r.text.toUpperCase() === props.r.mac ? props.r.mac : `${props.r.text} · ${props.r.mac ?? ""}`);
  const save = async (e: SubmitEvent) => {
    e.preventDefault();
    if (!props.r.mac || !value().trim()) return;
    setBusy(true);
    try {
      await api.setNickname(props.r.mac, value().trim());
      setEditing(false);
      props.onChanged?.();
    } finally {
      setBusy(false);
    }
  };
  return (
    <Show when={!editing()} fallback={
      <form class="dev-name" onSubmit={save}>
        <input type="text" value={value()} maxLength={64} placeholder={t("client.nicknamePlaceholder")} aria-label={t("logs.nameDevice")}
          onInput={(e) => setValue(e.currentTarget.value)} ref={(el) => queueMicrotask(() => el.focus())} />
        <button type="submit" disabled={busy() || !value().trim()}>{t("common.save")}</button>
        <button type="button" class="ghost" onClick={() => setEditing(false)}>{t("common.cancel")}</button>
      </form>
    }>
      <Show when={props.r.mac !== props.self || !props.self} fallback={<strong title={title()}>{props.r.name ?? props.r.mac}</strong>}>
      <Show when={props.r.known && props.r.mac} fallback={
        <span class="dev unknown" title={title()}>
          {props.r.name ?? t("logs.unknownDevice")}
          <Show when={props.r.mac}>
            <button class="link" onClick={() => { setValue(props.r.name ?? ""); setEditing(true); }}>{t("logs.nameDevice")}</button>
          </Show>
        </span>
      }>
        <a class="dev" href={`#/clients/${encodeURIComponent(props.r.mac!)}`} title={title()}>{props.r.name ?? props.r.mac}</a>
      </Show>
      </Show>
    </Show>
  );
}
