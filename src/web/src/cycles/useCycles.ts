import { useEffect, useState } from "react";
import { api, describe, type Schemas } from "@/api/client";
import { failure } from "@/shared/act";

export type Cycle = Schemas["Cycle"];
export type CycleDetail = Schemas["CycleDetail"];
const empty: Cycle[] = [];

/** Refresh an open cycle screen across local midnight and after another actor replans work. */
export function useCycleRevision() {
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    const refresh = () => { if (!document.hidden) setRevision(current => current + 1); };
    const timer = window.setInterval(refresh, 60_000);
    window.addEventListener("focus", refresh);
    document.addEventListener("visibilitychange", refresh);
    return () => {
      window.clearInterval(timer);
      window.removeEventListener("focus", refresh);
      document.removeEventListener("visibilitychange", refresh);
    };
  }, []);
  return [revision, setRevision] as const;
}

export function useCycles(project: string | undefined, revision = 0) {
  const [result, setResult] = useState<{ project: string; cycles: Cycle[]; error?: string }>();
  useEffect(() => {
    if (!project) return;
    const controller = new AbortController();
    void (async () => {
      try {
        const { data, error, response } = await api.GET("/projects/{key}/cycles", { params: { path: { key: project } }, signal: controller.signal });
        if (!data) throw new Error(describe(error, response.status));
        if (!controller.signal.aborted) setResult({ project, cycles: data });
      } catch (reason) {
        if (!controller.signal.aborted) setResult({ project, cycles: [], error: failure(reason) });
      }
    })();
    return () => controller.abort();
  }, [project, revision]);
  return result && result.project === project ? result : { cycles: empty, error: undefined };
}

export async function assignCycle(project: string, issues: string[], cycle: string) {
  const { response, error } = await api.POST("/projects/{key}/cycles/assign", {
    params: { path: { key: project } }, body: { cycle: cycle || null, issues },
  });
  if (!response.ok) throw new Error(describe(error, response.status));
}
