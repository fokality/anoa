import { createResource, onCleanup, type ResourceSource } from "solid-js";

/** createResource that also refetches every `ms` while the tab is visible. */
export function usePolling<T, S>(source: ResourceSource<S>, fetcher: (s: S) => Promise<T>, ms: number) {
  const [data, ctl] = createResource(source, fetcher);
  const id = setInterval(() => { if (document.visibilityState === "visible") void ctl.refetch(); }, ms);
  const onVisible = () => { if (document.visibilityState === "visible") void ctl.refetch(); };
  document.addEventListener("visibilitychange", onVisible);
  onCleanup(() => { clearInterval(id); document.removeEventListener("visibilitychange", onVisible); });
  return [data, ctl] as const;
}
