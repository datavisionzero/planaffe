import { useEffect, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router";
import { api, describe, type Schemas } from "@/api/client";
import { Button } from "@/components/ui/button";
import { useProjectList } from "@/projects/useProjects";
import { useWorkspaces } from "@/projects/useWorkspaces";
import { PageHeader } from "@/shared/PageHeader";
import { keyPath } from "@/shell/views";

export function InboxView() {
  const [params, setParams] = useSearchParams();
  const project = params.get("project") || undefined;
  const workspace = params.get("workspace") || undefined;
  const cursor = params.get("cursor") || undefined;
  const { projects } = useProjectList();
  const { workspaces, failed, reload } = useWorkspaces();
  const options = projects.at === "known" ? projects.projects.filter(p => !workspace || p.workspace_id === workspace) : [];
  function filter(field: "project" | "workspace" | "cursor", value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(field, value);
    else next.delete(field);
    if (field !== "cursor") next.delete("cursor");
    if (field === "workspace") next.delete("project");
    setParams(next);
  }
  const select = "rounded-md border bg-background px-2 py-1 text-sm";
  return <>
    <PageHeader title="Inbox" />
    <div className="flex flex-wrap gap-3 border-b p-4">
      <label className="flex items-center gap-2 text-sm">Workspace
        <select name="workspace" className={select} value={workspace ?? ""} onChange={e => filter("workspace", e.target.value)}>
          <option value="">All workspaces</option>
          {workspaces.map(w => <option key={w.id} value={w.id}>{w.name}</option>)}
        </select>
      </label>
      <label className="flex items-center gap-2 text-sm">Project
        <select name="project" className={select} value={project ?? ""} onChange={e => filter("project", e.target.value)}>
          <option value="">All projects</option>
          {options.map(p => <option key={p.key} value={p.key}>{p.key} · {p.name}</option>)}
        </select>
      </label>
      {failed && <Button variant="outline" size="sm" onClick={() => void reload()}>Retry workspaces</Button>}
    </div>
    <InboxList key={params.toString()} project={project} workspace={workspace} cursor={cursor} onPage={value => filter("cursor", value)} />
  </>;
}

function InboxList({ project, workspace, cursor, onPage }: {
  project?: string; workspace?: string; cursor?: string; onPage: (cursor: string) => void;
}) {
  const [page, setPage] = useState<Schemas["InboxPage"]>();
  const [problem, setProblem] = useState("");
  const [revision, setRevision] = useState(0);
  const navigate = useNavigate();
  useEffect(() => {
    const abort = new AbortController();
    void api.GET("/me/inbox", { params: { query: { project, workspace, cursor } }, signal: abort.signal })
      .then(({ data, error, response }) => {
        if (abort.signal.aborted) return;
        if (!data) throw new Error(describe(error, response.status));
        setPage(data);
        setProblem("");
      })
      .catch((error: unknown) => {
        if (!abort.signal.aborted) setProblem(error instanceof Error ? error.message : "The instance did not answer.");
      });
    return () => abort.abort();
  }, [project, workspace, cursor, revision]);

  useEffect(() => {
    const refresh = () => { if (!document.hidden) setRevision(v => v + 1); };
    const timer = window.setInterval(refresh, 60_000);
    document.addEventListener("visibilitychange", refresh);
    window.addEventListener("focus", refresh);
    return () => {
      window.clearInterval(timer);
      document.removeEventListener("visibilitychange", refresh);
      window.removeEventListener("focus", refresh);
    };
  }, []);

  async function markRead(id: string) {
    try {
      const { error, response } = await api.PUT("/me/inbox/{id}/read", { params: { path: { id } } });
      if (!response.ok) throw new Error(describe(error, response.status));
      setPage(old => old && { ...old, items: old.items.map(item => item.id === id ? { ...item, read: true } : item) });
      setProblem("");
      return true;
    } catch (error) {
      setProblem(error instanceof Error ? error.message : "The instance did not answer.");
      return false;
    }
  }

  return <main className="mx-auto w-full max-w-4xl p-4">
    {problem && <div role="alert" className="flex items-center gap-3 text-sm text-destructive">{problem}
      <Button variant="outline" size="sm" onClick={() => setRevision(v => v + 1)}>Retry</Button>
    </div>}
    {!page && !problem && <p role="status">Loading inbox…</p>}
    {page?.items.length === 0 && <p className="py-5 text-sm text-muted-foreground">No assignments or questions in this selection.</p>}
    <ul className="divide-y">
      {page?.items.map(item => {
        const key = `${item.project}-${item.issue_number}`;
        const href = keyPath(key) + (item.question_id ? `#question-${item.question_id}` : "");
        return <li key={item.id} className="flex items-start gap-3 py-3">
          <Link to={href} className="min-w-0 flex-1 rounded-sm hover:underline" onClick={event => {
            if (item.read) return;
            if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) { void markRead(item.id); return; }
            event.preventDefault();
            void markRead(item.id).then(ok => { if (ok) void navigate(href); });
          }}>
            <div className="text-xs text-muted-foreground">{item.project_name} · <span className="font-mono">{key}</span> · {item.question_id ? (item.answered ? "Answered" : "Question") : "Assignment"}{!item.read && " · Unread"}</div>
            <div className={item.read ? "text-sm" : "text-sm font-semibold"}>{item.title}</div>
            {item.question && <div className="line-clamp-2 text-sm text-muted-foreground">{item.question}</div>}
          </Link>
          {!item.read && <Button variant="ghost" size="sm" onClick={() => void markRead(item.id)}>Mark read</Button>}
        </li>;
      })}
    </ul>
    <div className="flex gap-2">
      {cursor && <Button variant="outline" size="sm" onClick={() => onPage("")}>Newest</Button>}
      {page?.next_cursor && <Button variant="outline" size="sm" onClick={() => onPage(page.next_cursor!)}>Older entries</Button>}
    </div>
  </main>;
}
