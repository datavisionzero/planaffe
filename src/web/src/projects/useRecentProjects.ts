import { useEffect, useSyncExternalStore } from "react";
import { recall, remember } from "@/shared/storage";

const updated = "planaffe:recent-projects";
const limit = 12;

function subscribe(change: () => void) {
  window.addEventListener("storage", change);
  window.addEventListener(updated, change);
  return () => {
    window.removeEventListener("storage", change);
    window.removeEventListener(updated, change);
  };
}

function keys(raw: string | null): string[] {
  try {
    const parsed: unknown = JSON.parse(raw ?? "[]");
    return Array.isArray(parsed) ? [...new Set(parsed.filter((key): key is string => typeof key === "string"))].slice(0, limit) : [];
  } catch {
    return [];
  }
}

/** Remember visits from any project route. The picker resolves keys against today's accessible projects. */
export function useRecentProjects(userId: string, currentKey: string | undefined) {
  const storageKey = `planaffe.recent-projects:${userId}`;
  const raw = useSyncExternalStore(subscribe, () => recall("local", storageKey));
  useEffect(() => {
    if (!currentKey) return;
    const previous = keys(recall("local", storageKey));
    if (previous[0] === currentKey) return;
    remember("local", storageKey, JSON.stringify([currentKey, ...previous.filter(key => key !== currentKey)].slice(0, limit)));
    window.dispatchEvent(new Event(updated));
  }, [storageKey, currentKey]);
  return raw === null && currentKey ? [currentKey] : keys(raw);
}
