import { useEffect, useState } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { api, describe } from "@/api/client";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { useIsMobile } from "@/hooks/use-mobile";
import { statusLabel } from "@/issues/statusLabel";
import { PageHeader } from "@/shared/PageHeader";
import { failure, useAct } from "@/shared/act";
import { keyPath } from "@/shell/views";
import { useCycles, useCycleRevision, type Cycle, type CycleDetail } from "./useCycles";

export function CyclesView() {
  const { project = "" } = useParams();
  const [revision] = useCycleRevision();
  const { cycles, error } = useCycles(project, revision);
  const navigate = useNavigate();
  const [creating, setCreating] = useState(false);
  const act = useAct();
  return <div key={project} className="flex-1 overflow-y-auto">
    <PageHeader title="Cycles"><Button size="sm" onClick={() => setCreating(true)}>{cycles.length ? "New cycle" : "Create first cycle"}</Button></PageHeader>
    {creating && <form className="flex flex-wrap items-end gap-3 border-b p-4" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      void act.run(async () => {
        const body = { name: String(fields.get("name")), start_date: String(fields.get("start")), end_date: String(fields.get("end")) };
        const { data, error, response } = await api.POST("/projects/{key}/cycles", { params: { path: { key: project } }, body });
        if (!data) throw new Error(describe(error, response.status));
        void navigate(`/${project}/cycles/${data.id}`);
      });
    }}>
      <label className="grid gap-1 text-sm">Name<Input name="name" maxLength={200} required autoFocus /></label>
      <label className="grid gap-1 text-sm">Start date<Input type="date" name="start" required /></label>
      <label className="grid gap-1 text-sm">End date<Input type="date" name="end" required /></label>
      <Button type="submit" disabled={act.busy}>Create cycle</Button><Button type="button" variant="ghost" onClick={() => setCreating(false)}>Cancel</Button>
    </form>}
    {(error || act.error) && <p role="alert" className="p-4 text-destructive">{error || act.error}</p>}
    {cycles.length === 0 && !error && <p className="p-4 text-sm text-muted-foreground">Plan a period, then choose its issues.</p>}
    {["active", "planned", "finished"].map(status => {
      const group = cycles.filter(cycle => cycle.status === status);
      return group.length > 0 && <section key={status} className="p-4"><h2 className="mb-2 text-xs font-medium uppercase text-muted-foreground">{status}</h2>
        <ul className="divide-y border-y">{group.map(cycle => <li key={cycle.id}><Link to={`/${project}/cycles/${cycle.id}`} className="flex flex-wrap items-center justify-between gap-2 py-3 text-sm hover:underline">
          <span className="font-medium">{cycle.name}</span><span className="text-muted-foreground">{cycle.start_date} – {cycle.end_date}{cycle.end_date_reached && " · End date reached"}</span>
        </Link></li>)}</ul></section>;
    })}
  </div>;
}

export function CycleView() {
  const { project = "", id = "" } = useParams();
  const [revision, setRevision] = useCycleRevision();
  const [result, setResult] = useState<{ id: string; data?: CycleDetail; error?: string }>();
  const { cycles } = useCycles(project, revision);
  const [finishing, setFinishing] = useState(false);
  const act = useAct();
  const [query, setQuery] = useSearchParams();
  useEffect(() => {
    const controller = new AbortController();
    void (async () => {
      try {
        const { data, error, response } = await api.GET("/projects/{key}/cycles/{id}", { params: { path: { key: project, id } }, signal: controller.signal });
        if (!data) throw new Error(describe(error, response.status));
        if (!controller.signal.aborted) setResult({ id, data });
      } catch (reason) { if (!controller.signal.aborted) setResult({ id, error: failure(reason) }); }
    })();
    return () => controller.abort();
  }, [project, id, revision]);
  if (result?.id !== id) return <p className="p-4" aria-busy>Loading cycle…</p>;
  if (!result.data) return <p className="p-4" role="alert">{result.error}</p>;
  const detail = result.data;
  const { cycle } = detail;
  const finished = cycle.status === "finished";
  const base = `/${project}/issues?cycle=${cycle.id}&layout=`;
  const board = query.get("layout") === "board";
  const refresh = () => { setFinishing(false); setRevision(value => value + 1); };
  return <div className="flex-1 overflow-y-auto">
    <PageHeader title={cycle.name} meta={cycle.status}>
      {cycle.status === "planned" && <Button size="sm" disabled={act.busy} onClick={() => void act.run(async () => {
        const { response, error } = await api.POST("/projects/{key}/cycles/{id}/start", { params: { path: { key: project, id } } });
        if (!response.ok) throw new Error(describe(error, response.status));
        refresh();
      })}>Start cycle</Button>}
      {cycle.status === "active" && <Button size="sm" onClick={() => setFinishing(true)}>Finish cycle</Button>}
    </PageHeader>
    <div className="grid gap-4 p-4">
      <p className="text-sm">{cycle.start_date} – {cycle.end_date}{cycle.end_date_reached && " · End date reached"}</p>
      {(cycle.started_by || cycle.finished_by) && <p className="text-xs text-muted-foreground">{cycle.started_by && `Started by ${cycle.started_by.name}`}{cycle.finished_by && ` · Finished by ${cycle.finished_by.name}`}</p>}
      <p className="text-sm">{detail.open} open · {detail.done} done · {detail.canceled} canceled</p>
      {act.error && <p role="alert" className="text-destructive">{act.error}</p>}
      {finishing && !finished && <FinishForm detail={detail} project={project} cycles={cycles} refresh={refresh} />}
      <div className="flex gap-2">
        {finished ? ["list", "board"].map(layout => <Button size="sm" variant={(board ? "board" : "list") === layout ? "secondary" : "outline"} key={layout} onClick={() => setQuery({ layout })}>{layout === "list" ? "List" : "Board"}</Button>)
          : <><Button size="sm" variant="outline" render={<Link to={base + "list"} />}>Open list</Button>
            <Button size="sm" variant="outline" render={<Link to={base + "board"} />}>Open board</Button>
            <Button size="sm" variant="outline" render={<Link to={`/${project}/issues?layout=list`} />}>Plan issues</Button></>}
      </div>
      {finished && board ? <FinishedBoard issues={detail.issues} /> : <CycleIssues issues={detail.issues} />}
    </div>
  </div>;
}

function FinishedBoard({ issues }: { issues: CycleDetail["issues"] }) {
  const mobile = useIsMobile();
  const statuses = ["backlog", "todo", "in_progress", "review", "done", "canceled"] as const;
  const [selected, setSelected] = useState<CycleDetail["issues"][number]["status"]>("todo");
  return <div className="grid gap-4 md:grid-cols-3">{mobile && <label className="grid gap-1 text-sm">Status
    <select name="snapshot-status" className="rounded border bg-background p-2" value={selected} onChange={event => setSelected(event.target.value as typeof selected)}>
      {statuses.map(status => <option key={status} value={status}>{statusLabel(status)} · {issues.filter(i => i.status === status).length}</option>)}
    </select></label>}
    {(mobile ? [selected] : statuses).map(status => {
      const items = issues.filter(issue => issue.status === status);
      return <section key={status}>{!mobile && <h2 className="mb-2 text-sm font-medium">{statusLabel(status)} · {items.length}</h2>}<CycleIssues issues={items} /></section>;
    })}
  </div>;
}

function CycleIssues({ issues }: { issues: CycleDetail["issues"] }) {
  return <ul className="divide-y border-y">{issues.map((issue, index) => issue.key === null ? <li key={`removed-${index}`} className="flex justify-between py-2 text-sm text-muted-foreground"><span>Unavailable issue</span>{statusLabel(issue.status)}</li> : <li key={issue.key}><Link to={keyPath(issue.key)} className="flex flex-wrap gap-2 py-2 text-sm hover:underline">
    <span className="font-mono text-muted-foreground">{issue.key}</span><span>{issue.title}</span><span className="ml-auto text-muted-foreground">{statusLabel(issue.status)}</span>
  </Link></li>)}</ul>;
}

function FinishForm({ detail, project, cycles, refresh }: { detail: CycleDetail; project: string; cycles: Cycle[]; refresh: () => void }) {
  const [successor, setSuccessor] = useState("");
  const [carry, setCarry] = useState<string[]>([]);
  const [start, setStart] = useState(false);
  const act = useAct();
  const open = detail.issues.flatMap(issue => issue.key && issue.status !== "done" && issue.status !== "canceled" ? [{ ...issue, key: issue.key }] : []);
  return <form className="grid max-w-xl gap-3 rounded-lg border p-4 text-sm" onSubmit={event => {
    event.preventDefault();
    void act.run(async () => {
      const { error, response } = await api.POST("/projects/{key}/cycles/{id}/finish", {
        params: { path: { key: project, id: detail.cycle.id } },
        body: { successor: successor || null, start_successor: start, carry, unplan: open.map(i => i.key).filter(key => !carry.includes(key)) },
      });
      if (!response.ok) throw new Error(describe(error, response.status));
      refresh();
    });
  }}>
    <label className="grid gap-1">Successor<select name="successor" className="h-8 rounded-lg border bg-background px-2" value={successor} onChange={event => {
      setSuccessor(event.target.value); if (!event.target.value) { setCarry([]); setStart(false); }
    }}><option value="">Leave unfinished issues unplanned</option>{cycles.filter(c => c.status === "planned").map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>
    {open.length > 0 && <fieldset className="grid gap-2"><legend className="mb-1">Choose issues to carry. Unchecked issues become unplanned.</legend>
      {open.map(issue => <label key={issue.key} className="flex gap-2"><input type="checkbox" name="carry" disabled={!successor} checked={carry.includes(issue.key)}
        onChange={event => setCarry(event.target.checked ? [...carry, issue.key] : carry.filter(key => key !== issue.key))} />{issue.key} · {issue.title}</label>)}
    </fieldset>}
    {successor && <label className="flex gap-2"><input type="checkbox" name="start-successor" checked={start} onChange={event => setStart(event.target.checked)} />Start the successor now</label>}
    {act.error && <div role="alert" className="flex items-center gap-2 text-destructive">{act.error}<Button type="button" size="sm" variant="outline" onClick={refresh}>Refresh cycle</Button></div>}
    <div className="flex gap-2"><Button type="submit" disabled={act.busy}>Confirm finish</Button><Button variant="ghost" type="button" onClick={refresh}>Cancel</Button></div>
  </form>;
}
