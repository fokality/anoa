import { Show } from "solid-js";
import type { Band } from "../api";
import { bandLabel } from "../format";

export function BandBadge(props: { band: Band }) {
  return (
    <Show when={props.band !== "Unknown"} fallback={<span class="muted">—</span>}>
      <span class={`band ${props.band}`}><span class="dot" />{bandLabel(props.band)}</span>
    </Show>
  );
}

/**
 * Signal bars for the router's RSSI value. Buffalo (Qualcomm) reports a positive number that behaves like
 * SNR in dB, so the thresholds are rough: 45+ excellent, 35+ good, 25+ fair, else weak.
 */
export function SignalBars(props: { value?: number }) {
  const level = () => {
    const v = props.value ?? 0;
    return v >= 45 ? 4 : v >= 35 ? 3 : v >= 25 ? 2 : v > 0 ? 1 : 0;
  };
  return (
    <Show when={props.value != null && props.value > 0} fallback={<span class="muted">—</span>}>
      <span class="signal" title={`RSSI ${props.value}`}>
        {[1, 2, 3, 4].map((i) => <i class={level() >= i ? "on" : ""} style={{ height: `${i * 25}%` }} />)}
      </span>
      {props.value}
    </Show>
  );
}
