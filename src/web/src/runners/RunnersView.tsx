import { useEffect, useState } from "react";
import { Link } from "react-router";
import { ActivityIcon, BotIcon, BoxIcon, CircuitBoardIcon, CpuIcon, LayersIcon, NetworkIcon, PlusIcon, RadioIcon, TerminalIcon } from "lucide-react";
import { api, describe, type Schemas } from "@/api/client";
import { Button, buttonVariants } from "@/components/ui/button";
import { keyPath } from "@/shell/views";

import { drivers } from "./drivers";
const symbols = [CpuIcon, BotIcon, CircuitBoardIcon, BoxIcon, LayersIcon, NetworkIcon, RadioIcon, TerminalIcon];
const formatted = new Intl.NumberFormat();
const date = (value: string) => new Date(value).toLocaleString(undefined, { month: "short", day: "numeric", hour: "2-digit", minute: "2-digit" });

export function RunnersView() {
  const [page, setPage] = useState<Schemas["RunnerOverview"]>();
  const [error, setError] = useState("");
  const [updated, setUpdated] = useState("");
  const [filter, setFilter] = useState("");
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    let loading = false;
    async function refresh() {
      if (loading || document.hidden) return;
      loading = true;
      try {
        const { data, error, response } = await api.GET("/me/runners", { signal: controller.signal });
        if (!data) throw new Error(describe(error, response.status));
        if (!controller.signal.aborted) {
          setPage(data);
          setUpdated(new Date().toLocaleTimeString());
          setError("");
        }
      } catch (e) {
        if (!controller.signal.aborted) setError(e instanceof Error ? e.message : "The instance did not answer.");
      } finally { loading = false; }
    }
    void refresh();
    const timer = window.setInterval(() => void refresh(), 15000);
    document.addEventListener("visibilitychange", refresh);
    return () => { controller.abort(); window.clearInterval(timer); document.removeEventListener("visibilitychange", refresh); };
  }, [revision]);

  const online = page?.runners.filter(r => r.online) ?? [];
  const busy = online.filter(r => r.busy).length;
  const runs = page?.runs.filter(r => !filter || filter === r.runner_id) ?? [];
  const measured = runs.filter(r => r.tokens != null);
  const runners = new Map(page?.runners.map(r => [r.id, r]));
  return <main className="mx-auto w-full max-w-6xl space-y-7 p-4 sm:p-7">
    <title>Runners · planaffe</title>
    <header className="flex flex-wrap items-center justify-between gap-3">
      <div><h1 className="text-3xl font-semibold tracking-tight">Runners</h1>
        <p className="mt-1 text-sm text-muted-foreground">Your AI team’s capacity and recent work.</p></div>
      <Link to="/runners/setup" className={buttonVariants()}><PlusIcon /> Connect a runner</Link>
    </header>
    {error && <div role="alert" className="flex flex-wrap items-center gap-3 rounded-lg border p-3 text-sm">Refresh failed. {error} <Button size="sm" variant="outline" onClick={() => setRevision(n => n + 1)}>Retry</Button></div>}
    {!page && !error && <p role="status">Loading runners…</p>}
    {page && <>
      <section aria-label="Team capacity" className="overflow-hidden rounded-xl border bg-card">
        <div className="flex flex-wrap items-center justify-between gap-2 border-b bg-muted/40 px-5 py-3">
          <h2 className="flex items-center gap-2 text-sm font-semibold"><ActivityIcon className="size-4" /> Team capacity</h2>
          <span className="text-xs text-muted-foreground">{error ? "Last successful update" : "Updated"} {updated}</span>
        </div>
        <div className="grid gap-5 p-5 sm:grid-cols-3">
          <div><p className="text-sm text-muted-foreground">Occupied slots</p><p className="font-mono text-3xl">{busy}<span className="text-lg text-muted-foreground"> / {online.length}</span></p>
            <div className="mt-2 h-1.5 overflow-hidden rounded-full bg-muted"><div className="h-full bg-standing-running" style={{ width: (online.length ? busy / online.length * 100 : 0) + "%" }} /></div></div>
          <div><p className="text-sm text-muted-foreground">Free slots</p><p className="font-mono text-3xl">{online.length - busy}</p><p className="text-xs text-muted-foreground">One issue per online runner</p></div>
          <div><p className="text-sm text-muted-foreground">Marked ready</p><p className="font-mono text-3xl">{page.ready}</p><p className="text-xs text-muted-foreground">To-do issues across your projects, before runner filters</p></div>
        </div>
      </section>
      <section><h2 className="mb-3 text-lg font-semibold">Your runners <span className="text-sm text-muted-foreground">({page.runners.length})</span></h2>
        {page.runners.length === 0 ? <div className="rounded-xl border border-dashed p-6 text-sm"><RadioIcon className="mb-3 size-6 text-muted-foreground" /><strong>No runners connected yet.</strong><p className="mt-1 text-muted-foreground">Start a named runner on your machine to see its heartbeat and first assignment here.</p></div> :
          <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">{page.runners.map(r => {
            const Symbol = symbols[parseInt(r.id.slice(-2), 16) % symbols.length] ?? CpuIcon;
            const state = !r.online ? "Offline" : r.busy ? "Working" : "Available";
            return <article key={r.id} className="min-w-0 rounded-xl border bg-card p-4">
              <div className="flex items-center gap-3"><span className="grid size-10 shrink-0 place-items-center rounded-lg border bg-muted/50"><Symbol className="size-5" /></span>
                <div className="min-w-0 flex-1"><h3 className="break-all font-semibold">{r.name}</h3><p className="break-words text-xs text-muted-foreground">{drivers[r.driver]} · {r.agent}</p></div>
                <span className="flex items-center gap-1.5 text-xs"><i className={"size-2 rounded-full " + (!r.online ? "bg-muted-foreground" : r.busy ? "bg-standing-running" : "bg-standing-clear")} />{state}</span></div>
              <p className="mt-4 border-t pt-3 text-sm">{r.online && r.busy ? <>Working on {r.issue ? <Link className="font-mono underline" to={keyPath(r.issue)}>{r.issue}</Link> : "an issue"}</> : r.online ? "Waiting for a matching issue" : "Last seen " + date(r.last_seen)}</p>
            </article>;
          })}</div>}
      </section>
      <section className="overflow-hidden rounded-xl border bg-card">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b p-4">
          <div><h2 className="text-lg font-semibold">Run history</h2><p className="text-xs text-muted-foreground">Latest 100 visible runs · {measured.length ? formatted.format(measured.reduce((sum, r) => sum + (r.tokens ?? 0), 0)) + " reported tokens across " + measured.length + " measured runs" : "No token totals reported in this selection"}</p></div>
          <select name="runner" aria-label="Filter history by runner" className="max-w-full rounded-md border bg-background px-2 py-1 text-sm" value={filter} onChange={e => setFilter(e.target.value)}>
            <option value="">All runners</option>{page.runners.map(r => <option key={r.id} value={r.id}>{r.name} · {r.agent}</option>)}
          </select>
        </div>
        {!runs.length ? <p className="p-5 text-sm text-muted-foreground">No recorded runs in this selection.</p> :
          <ul className="divide-y">{runs.map(run => <li key={run.id} className="grid gap-2 px-4 py-3 text-sm md:grid-cols-[minmax(0,1.5fr)_minmax(0,1fr)_8rem]">
            <div className="min-w-0"><Link className="font-medium hover:underline" to={keyPath(run.issue)}><span className="mr-2 font-mono text-xs text-muted-foreground">{run.issue}</span>{run.title}</Link>
              <p className="text-xs text-muted-foreground">{date(run.started)}{run.finished && " · " + Math.max(0, Math.round((Date.parse(run.finished) - Date.parse(run.started)) / 1000)) + "s"}</p></div>
            <div>{runners.get(run.runner_id)?.name}<p className="text-xs text-muted-foreground">{drivers[run.driver]}</p></div>
            <div className="md:text-right"><span className="capitalize">{run.outcome}</span><p className="text-xs text-muted-foreground">{run.tokens == null ? "Tokens unreported" : formatted.format(run.tokens) + " tokens"}</p></div>
          </li>)}</ul>}
      </section>
    </>}
  </main>;
}
