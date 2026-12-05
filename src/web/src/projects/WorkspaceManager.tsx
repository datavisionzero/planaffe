import { useContext, useEffect, useRef, useState } from "react";
import { api, describe } from "@/api/client";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Dialog, DialogContent, DialogTitle, DialogDescription, DialogTrigger } from "@/components/ui/dialog";
import { ActionDialog } from "@/shared/ActionDialog";
import { ProjectsContext } from "./context";
import type { Workspace } from "./useWorkspaces";
export function WorkspaceManager({ workspaces, reload, finishCreating }: {
  workspaces: Workspace[];
  reload: () => Promise<void>;
  finishCreating?: (workspaceId?: string) => void;
}) {
  const projects = useContext(ProjectsContext);
  const refresh = async () => { await reload(); await projects?.reload(); };
  const mounted = useRef(true);
  useEffect(() => {
    mounted.current = true;
    return () => { mounted.current = false; };
  }, []);
  const [editing, setEditing] = useState<Workspace>();
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  const [version, setVersion] = useState(0);
  return <Dialog defaultOpen={!!finishCreating} onOpenChange={open => { if (!open) finishCreating?.(); }}><DialogTrigger render={<Button variant="outline" size="sm" />}>Manage workspaces</DialogTrigger>
    <DialogContent className="max-h-[85dvh] overflow-auto sm:max-w-lg">
      <DialogTitle>{finishCreating ? "New workspace" : "Workspaces"}</DialogTitle><DialogDescription>Organize projects by customer, product or area. Access stays with each project.</DialogDescription>
      {!finishCreating && <div className="space-y-2">{workspaces.map(g => <div key={g.id} className="flex items-center gap-2 rounded-lg border p-3"><div className="min-w-0 flex-1"><p className="truncate font-medium">{g.name}</p><p className="text-xs text-muted-foreground">{g.description}</p></div><Button variant="ghost" size="sm" onClick={() => { setEditing(g); setVersion(v => v + 1); }}>Edit</Button><ActionDialog trigger={<Button variant="ghost" size="sm">Dissolve</Button>} title={`Dissolve ${g.name}?`} description="Projects and their content stay intact. They will appear under No workspace." confirmLabel="Dissolve workspace" onConfirm={async () => {
        const r = await api.DELETE("/workspaces/{id}", { params: { path: { id: g.id } } });
        if (!r.response.ok) throw new Error(describe(r.error, r.response.status));
        setEditing(undefined); setVersion(v => v + 1); await refresh();
      }} /></div>)}</div>}
      <form key={version} name="workspace" autoComplete="off" className="grid gap-3 border-t pt-4" onSubmit={async e => {
        e.preventDefault(); const data = new FormData(e.currentTarget); setBusy(true); setNotice("");
        const body = { name: String(data.get("workspace-name")), description: String(data.get("workspace-description")) || null };
        try {
          const r = editing ? await api.PUT("/workspaces/{id}", { params: { path: { id: editing.id } }, body }) : await api.POST("/workspaces", { body });
          if (!r.response.ok) throw new Error(describe(r.error, r.response.status));
          setEditing(undefined); setVersion(v => v + 1); await refresh(); setNotice("Saved.");
          if (mounted.current && finishCreating && r.data) finishCreating(r.data.id);
        } catch (error) { setNotice(error instanceof Error ? error.message : "Could not save the workspace."); } finally { setBusy(false); }
      }}>
        {!finishCreating && <p className="font-medium">{editing ? "Edit workspace" : "New workspace"}</p>}
        <label>Workspace name<Input name="workspace-name" required maxLength={100} defaultValue={editing?.name} /></label>
        <label>Description <span className="text-muted-foreground">(optional)</span><Input name="workspace-description" maxLength={500} defaultValue={editing?.description ?? ""} /></label>
        <div className="flex gap-2"><Button type="submit" disabled={busy}>{busy ? "Saving…" : editing ? "Save changes" : "Create workspace"}</Button>{editing && <Button type="button" variant="ghost" onClick={() => { setEditing(undefined); setVersion(v => v + 1); }}>Cancel</Button>}</div>
        {notice && <p role="status" className="text-sm">{notice}</p>}
      </form>
    </DialogContent>
  </Dialog>;
}
