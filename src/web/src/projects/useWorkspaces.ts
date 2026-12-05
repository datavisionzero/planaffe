import { createContext, useCallback, useContext, useEffect, useRef, useState } from "react";
import { api, type Schemas } from "@/api/client";
export type Workspace = Schemas["Workspace"];
export function useWorkspaceState() {
  const [workspaces, setWorkspaces] = useState<Workspace[]>([]);
  const [loading, setLoading] = useState(true);
  const [failed, setFailed] = useState(false);
  const requested = useRef(false);
  const generation = useRef(0);
  const reload = useCallback(async () => {
    requested.current = true;
    const request = ++generation.current;
    try {
      const { data } = await api.GET("/workspaces");
      if (request !== generation.current) return;
      setFailed(!data);
      if (data) setWorkspaces(data);
    } catch {
      if (request === generation.current) setFailed(true);
    } finally {
      if (request === generation.current) setLoading(false);
    }
  }, []);
  const ensure = useCallback(() => { if (!requested.current) void reload(); }, [reload]);
  return { workspaces, failed, loading, reload, ensure };
}

export const WorkspaceContext = createContext<ReturnType<typeof useWorkspaceState> | null>(null);

export function useWorkspaces() {
  const state = useContext(WorkspaceContext);
  const ensure = state?.ensure;
  useEffect(() => { ensure?.(); }, [ensure]);
  if (!state) throw new Error("Workspaces require a signed-in session.");
  return state;
}
