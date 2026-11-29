// Typed client for the Anoa.Server /api endpoints. Property names are camelCase, enums are strings, nulls are omitted.

export type Band = "Unknown" | "Wired" | "Ghz2_4" | "Ghz5" | "Ghz6";
export type MeshRole = "Standalone" | "Controller" | "Agent";
export type LogSeverity = "Debug" | "Info" | "Notice" | "Warning" | "Error";
export type CollectorMode = "Normal" | "Boost" | "Paused";
/** Whether Anoa can log in to a router: NoPassword and Rejected wait for the .env file; Unreachable and Failed are retried. */
export type UnitPollState = "Waiting" | "Ok" | "NoPassword" | "Rejected" | "Unreachable" | "Failed" | "NoAddress";

export interface NamedValue { key: string; value?: string; isSecret?: boolean; label?: string }

export interface NetworkStatus {
  wan: { connected: boolean; connectionType?: string; address?: string; subnetMask?: string; gateway?: string; dnsServers: string[]; mtu?: number; leaseObtained?: string; leaseExpires?: string };
  lan: { address?: string; subnetMask?: string; dhcpServerEnabled?: boolean };
  ipv6?: { mode?: string; connected: boolean; globalAddresses: string[]; gateway?: string; dnsServers: string[] };
  extra: NamedValue[];
}

export interface RouterInfo { vendor?: string; model?: string; firmware?: string; hostname?: string; mode?: string; adminUrl: string; connector: string }
/** A router in the mesh. name is the user's name when set, else the router's; key identifies it for setUnitLabel. */
export interface MeshNode {
  id: string; key: string; name?: string; reportedName?: string; location?: string; role: MeshRole; address?: string; mac?: string;
  backhaul: Band; parentId?: string; clients: number;
  /** Satellites only: whether Anoa can log in to it for its signal data and logs. */
  polling?: UnitPollState;
}

/** A router Anoa polls. unit is absent for the main router and the MAC for a satellite; setting is the .env setting for its password. */
export interface Unit {
  unit?: string; key?: string; name?: string; location?: string; role: MeshRole; address?: string; state: UnitPollState; setting: string;
  lastPollAt?: string; lastOkAt?: string; lastError?: string; retryAt?: string; adminUrl?: string;
}

/** Packets per second per bucket (null where there's no data), and totals over the range. unit is absent for the main router. */
export interface TrafficInterface {
  unit?: string; interface: string; band: Band; rx: (number | null)[]; tx: (number | null)[];
  rxPackets: number; txPackets: number; rxErrors: number; txErrors: number; restarts: number;
}
export interface Traffic { from: string; to: string; bucketSeconds: number; buckets: string[]; interfaces: TrafficInterface[] }

/** Inferred: present when the main unit's WAN address is private, so another router sits in front of it. */
export interface Upstream { address?: string; wanAddress?: string; connected: boolean }
export interface MapDevice { mac: string; displayName: string; address?: string; band: Band; signal?: number; nodeId?: string; online: boolean; lastSeen: string; randomMac: boolean }
export interface NetworkMap { asOf?: string; upstream?: Upstream; units: MeshNode[]; devices: MapDevice[]; offlineDays: number }

export interface CollectorState {
  mode: CollectorMode;
  modeUntil?: string;
  pauseReason?: string;
  interval: string; // TimeSpan "hh:mm:ss"
  lastPollAt?: string;
  lastOutcome?: string;
  lastError?: string;
  nextPollAt?: string;
  holdingSession: boolean;
}

/** What a line means, in a router-neutral vocabulary; args hold mac, ip, host, iface and band as written. */
export interface LogEvent { kind: string; args: Record<string, string> }
/** An address in the message, the device it points to, and that device's name when known. */
export interface LogRef { start: number; length: number; kind: "Mac" | "Ipv4" | "Ipv6"; text: string; mac?: string; name?: string; known: boolean }
/** unit: the satellite the line came from (its MAC); absent for the main router. */
export interface LogItem { id: number; timestamp: string; category: string; severity: LogSeverity; message: string; event?: LogEvent; refs?: LogRef[]; unit?: string }

export interface Overview {
  asOf?: string;
  router: RouterInfo;
  network?: NetworkStatus;
  mesh: MeshNode[];
  clients: { online: number; byBand: Record<string, number>; byNode: Record<string, number> };
  collector: CollectorState;
  recentEvents: LogItem[];
}

export interface Client {
  mac: string;
  displayName: string;
  name?: string;
  nickname?: string;
  address?: string;
  band: Band;
  signal?: number;
  nodeId?: string;
  nodeName?: string;
  online: boolean;
  firstSeen: string;
  lastSeen: string;
  linkType?: string;
  randomMac: boolean;
  hint: DeviceHint;
}

export type DeviceKind = "Phone" | "Computer" | "Tablet" | "Tv" | "Console" | "Speaker" | "Printer" | "Camera" | "Network" | "Appliance" | "WifiModule" | "PhoneOrComputer";
/** Clues to what a device is: vendor is the MAC's registered maker (short name); kind is a guess from its reported name or maker. */
export interface DeviceHint { vendor?: string; vendorOrganization?: string; kind?: DeviceKind; source?: "Name" | "Vendor" }

export interface ClientSample { at: string; band: Band; signal?: number; nodeId?: string; address?: string }
/** A run of time on one router and band, or offline. Runs touch: each lasts until the next starts. */
export interface Connection { from: string; to: string; online: boolean; nodeId?: string; nodeName?: string; band: Band; polls: number }
export interface ClientHistory {
  client: Client; from: string; to: string; samples: ClientSample[]; online: { from: string; to: string }[]; polls: number; seenPolls: number;
  connections: Connection[];
}
export interface LocalText { en: string; ja: string }
export type ConfigFormat = "Text" | "OnOff" | "Choice" | "Number" | "Address";
export interface ConfigItem {
  section: string; key: string; value?: string; secret: boolean;
  label: LocalText; note?: LocalText; format: ConfigFormat; unit?: string; choices?: Record<string, LocalText>; order: number; undescribed: boolean;
}
export interface ConfigSubgroup { label?: LocalText; raw: boolean; items: ConfigItem[] }
export interface ConfigGroup { id: string; count: number; subgroups: ConfigSubgroup[] }
export interface ConfigChange {
  section: string; sectionLabel?: string; key: string; label: LocalText; group: string; subgroup?: LocalText;
  format: ConfigFormat; unit?: string; choices?: Record<string, LocalText>; before?: string; after?: string; secret: boolean;
}
export interface ConfigVersion { id: number; firstSeen: string; lastSeen: string; items: number; changes: ConfigChange[] }

export interface LogFilter { categories?: string[]; severity?: LogSeverity; q?: string; before?: string; beforeId?: number; limit?: number; device?: string; band?: Band; unit?: string }

export interface RetentionRun { ranAt: string; took: string; hoursRolledUp: number; daysRolledUp: number; rawRowsDeleted: number; hourlyRowsDeleted: number; logsDeleted: number }
export interface Storage {
  sizeBytes: number;
  rows: Record<string, number>;
  oldestPoll?: string;
  oldestHourly?: string;
  oldestDaily?: string;
  oldestLog?: string;
  policy: { fullDetailDays: number; hourlyDays: number; debugLogDays: number };
  lastRun?: RetentionRun;
}

export interface AdminSession { enabled: boolean; active: boolean; expiresAt?: string }

export class ApiError extends Error {
  constructor(public status: number, message: string) { super(message); }
}

async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await fetch(`/api${path}`, {
    method,
    headers: body === undefined ? undefined : { "Content-Type": "application/json" },
    body: body === undefined ? undefined : JSON.stringify(body),
    credentials: "same-origin",
  });
  if (!res.ok) {
    let msg = res.statusText;
    try { const p = await res.json(); msg = p.detail ?? p.title ?? msg; } catch { /* not JSON */ }
    throw new ApiError(res.status, msg);
  }
  if (res.status === 204) return undefined as T;
  return res.json() as Promise<T>;
}

export const api = {
  overview: () => call<Overview>("GET", "/overview"),
  map: () => call<NetworkMap>("GET", "/map"),
  units: () => call<Unit[]>("GET", "/units"),
  traffic: (hours: number) => call<Traffic>("GET", `/traffic?hours=${hours}`),
  setUnitLabel: (key: string, name: string | null, location: string | null) =>
    call<void>("PUT", `/mesh/${encodeURIComponent(key)}`, { name, location }),
  clients: (days = 7) => call<{ asOf?: string; clients: Client[] }>("GET", `/clients?days=${days}`),
  clientHistory: (mac: string, hours: number) => call<ClientHistory>("GET", `/clients/${encodeURIComponent(mac)}/history?hours=${hours}`),
  setNickname: (mac: string, nickname: string | null) => call<void>("PUT", `/clients/${encodeURIComponent(mac)}/nickname`, { nickname }),
  logs: (f: LogFilter) => {
    const p = new URLSearchParams();
    if (f.categories?.length) p.set("category", f.categories.join(","));
    if (f.severity) p.set("severity", f.severity);
    if (f.q) p.set("q", f.q);
    if (f.before) p.set("before", f.before);
    if (f.beforeId != null) p.set("beforeId", String(f.beforeId));
    if (f.device) p.set("device", f.device);
    if (f.band) p.set("band", f.band);
    if (f.unit) p.set("unit", f.unit);
    p.set("limit", String(f.limit ?? 200));
    return call<LogItem[]>("GET", `/logs?${p}`);
  },
  logCategories: () => call<{ category: string; count: number }[]>("GET", "/logs/categories"),
  config: () => call<{ asOf?: string; groups: ConfigGroup[] }>("GET", "/config"),
  configHistory: () => call<ConfigVersion[]>("GET", "/config/history"),
  configSecret: (section: string, key: string) =>
    call<{ value?: string }>("GET", `/admin/config/secret?section=${encodeURIComponent(section)}&key=${encodeURIComponent(key)}`),
  storage: () => call<Storage>("GET", "/storage"),
  runRetention: () => call<Storage>("POST", "/storage/retention"),
  compact: () => call<Storage>("POST", "/storage/compact"),
  health: () => call<{ status: string; version: string; connector: { id: string; displayName: string; version?: string }; adminUrl: string }>("GET", "/health"),
  collector: () => call<CollectorState>("GET", "/collector"),
  pause: (minutes?: number) => call<CollectorState>("POST", `/collector/pause${minutes ? `?minutes=${minutes}` : ""}`),
  resume: () => call<CollectorState>("POST", "/collector/resume"),
  boost: (minutes?: number) => call<CollectorState>("POST", `/collector/boost${minutes ? `?minutes=${minutes}` : ""}`),
  setInterval: (minutes: number) => call<CollectorState>("PUT", `/collector/interval?minutes=${minutes}`),
  adminSession: () => call<AdminSession>("GET", "/admin/session"),
  adminLogin: (password: string) => call<AdminSession>("POST", "/admin/session", { password }),
  adminLogout: () => call<void>("DELETE", "/admin/session"),
  routerPassword: () => call<{ username?: string; password?: string }>("GET", "/admin/router-password"),
};

/** Fire-and-forget pause that survives the page opening a new tab. */
export function pauseBeforeRouterAdmin(minutes = 15) {
  void fetch(`/api/collector/pause?minutes=${minutes}`, { method: "POST", keepalive: true, credentials: "same-origin" });
}
