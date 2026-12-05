import { useEffect, useRef, useState } from "react";
import { Link, useParams, useSearchParams } from "react-router";
import { ArrowRightIcon, ChevronRightIcon, LayersIcon } from "lucide-react";
import { api, describe, type EpicSummary, type IssueSummary } from "@/api/client";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { useEpics } from "@/epics/useEpics";
import { PageHeader } from "@/shared/PageHeader";
import { useAttention } from "@/shell/useAttention";
import { is, overlaid, typing } from "@/shell/shortcuts";
import { keyPath } from "@/shell/views";

type RankedIssue = { issue: IssueSummary; rank: number };

export default function ReadyView() {
  const project = useParams().project!;
  const [search, setSearch] = useSearchParams();
  const grouped = search.get("group") !== "queue";
  const { issuesPulse } = useAttention();
  const [retry, setRetry] = useState(0);
  const epics = useEpics(project, "all", issuesPulse + retry);
  const [queue, setQueue] = useState<IssueSummary[]>();
  const [error, setError] = useState("");
  const content = useRef<HTMLDivElement>(null);
  const searchField = useRef<HTMLInputElement>(null);

  useEffect(() => {
    function onKey(event: KeyboardEvent) {
      if (typing(event) || overlaid(event)) return;
      if (is("list:search", event) && searchField.current) {
        event.preventDefault();
        searchField.current.focus();
      } else if (is("list:next", event) || is("list:previous", event)) {
        const links = Array.from(content.current?.querySelectorAll<HTMLAnchorElement>("ol a") ?? []);
        if (!links.length) return;
        const index = links.findIndex(link => link === document.activeElement);
        const step = is("list:next", event) ? 1 : -1;
        event.preventDefault();
        links[Math.max(0, Math.min(links.length - 1, index + step))]?.focus();
      }
    }
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  useEffect(() => {
    const stop = new AbortController();
    async function read() {
      const items = new Map<string, IssueSummary>();
      let cursor: string | undefined;
      do {
        const answer = await api.GET("/projects/{key}/next", {
          params: { path: { key: project }, query: { cursor, limit: 200 } }, signal: stop.signal,
        });
        if (!answer.data) throw new Error(describe(answer.error, answer.response.status));
        for (const issue of answer.data.items) items.set(issue.key, issue);
        cursor = answer.data.next_cursor ?? undefined;
      } while (cursor && !stop.signal.aborted);
      if (!stop.signal.aborted) {
        setQueue(Array.from(items.values()));
        setError("");
      }
    }
    void read().catch((cause: unknown) => {
      if (!stop.signal.aborted) setError(cause instanceof Error ? cause.message : "The queue could not be loaded.");
    });
    return () => stop.abort();
  }, [project, issuesPulse, retry]);

  const ranked = queue?.map((issue, index) => ({ issue, rank: index + 1 })) ?? [];
  const first = queue?.[0];
  const byKey = new Map(epics.map(epic => [epic.key, epic]));
  const needle = search.get("find")?.trim().toLowerCase();
  const matches = needle ? ranked.filter(({ issue }) =>
    [issue.key, issue.title, issue.epic, byKey.get(issue.epic ?? "")?.title, ...issue.labels]
      .some(value => value?.toLowerCase().includes(needle))) : ranked;
  const groups = new Map<string | null, RankedIssue[]>();
  for (const item of matches) {
    const key = item.issue.epic ?? null;
    const group = groups.get(key);
    if (group) group.push(item);
    else groups.set(key, [item]);
  }

  return <>
    <PageHeader title="Ready for agents" meta={queue && `${queue.length} ready`}>
      <Link to={`/${project}/issues/new`} className={buttonVariants({ size: "sm" })}>New issue</Link>
    </PageHeader>
    <div ref={content} className="mx-auto w-full max-w-5xl space-y-5 p-4 sm:p-6">
      {error && <div role="alert" className="flex items-center gap-3 text-sm text-destructive">{error}
        <Button size="sm" variant="outline" onClick={() => setRetry(retry + 1)}>Retry</Button>
      </div>}
      {!queue && !error && <p role="status" className="text-sm text-muted-foreground">Loading queue…</p>}
      {queue?.length === 0 && <p className="rounded-lg border p-5 text-sm">No issues are ready for agents.</p>}
      {first && <>
        <section aria-labelledby="next-heading" className="rounded-xl border bg-muted/40 p-5">
          <h2 id="next-heading" className="mb-3 text-xs font-semibold tracking-wide text-muted-foreground">Next for agents</h2>
          <Link to={keyPath(first.key)} className="group flex items-center justify-between gap-4 rounded-sm">
            <span className="min-w-0">
              <span className="block text-lg leading-snug font-semibold break-words group-hover:underline">{first.title}</span>
              <span className="mt-1 block text-xs text-muted-foreground"><span className="font-mono">{first.key}</span>
                {first.epic && <> · {byKey.get(first.epic)?.title ?? first.epic}</>}
              </span>
            </span>
            <ArrowRightIcon aria-hidden className="size-4 shrink-0" />
          </Link>
        </section>
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-sm font-semibold">Ready issues</h2>
          <Input ref={searchField} name="find" aria-label="Search issues" placeholder="Search ready issues…" className="ml-auto h-8 w-44 max-w-full"
            value={search.get("find") ?? ""} onChange={event => {
              const next = new URLSearchParams(search);
              if (event.target.value) next.set("find", event.target.value);
              else next.delete("find");
              setSearch(next, { replace: true });
            }} />
          <select name="group" aria-label="Group ready issues" value={grouped ? "epic" : "queue"}
            className="h-8 rounded-md border bg-background px-2 text-sm"
            onChange={event => {
              const next = new URLSearchParams(search);
              if (event.target.value === "queue") next.set("group", "queue");
              else next.delete("group");
              setSearch(next);
            }}>
            <option value="epic">By epic</option><option value="queue">Queue order</option>
          </select>
        </div>
        {matches.length === 0 ? <p className="text-sm text-muted-foreground">No matching ready issues.</p> : grouped ? <div className="space-y-3">
          {Array.from(groups, ([key, items]) => <EpicCard key={key ?? "none"} epicKey={key} epic={key ? byKey.get(key) : undefined}
            project={project} items={items} first={items[0]!.rank === 1} />)}
        </div> : <div className="overflow-hidden rounded-lg border"><QueueRows items={matches} /></div>}
      </>}
    </div>
  </>;
}

function EpicCard({ project, epicKey, epic, items, first }: {
  project: string; epicKey: string | null; epic?: EpicSummary; items: RankedIssue[]; first: boolean;
}) {
  const [expanded, setExpanded] = useState<boolean>();
  const open = expanded ?? first;
  const title = epic?.title ?? epicKey ?? "No epic";
  return <section aria-label={title} className="overflow-hidden rounded-lg border bg-card">
    <div className="flex flex-wrap items-center justify-between gap-x-3 px-4 py-2">
      <button type="button" aria-expanded={open} onClick={() => setExpanded(!open)}
        className="flex min-w-0 flex-1 items-center gap-2 rounded-sm py-2 text-left">
        <ChevronRightIcon aria-hidden className={`size-4 shrink-0 text-muted-foreground ${open ? "rotate-90" : ""}`} />
        <span className="min-w-0">
          <span className="block text-sm font-semibold break-words">{title}</span>
          {epicKey && <span className="mt-0.5 block text-xs text-muted-foreground">
            <span className="font-mono">{epicKey}</span>
            {epic && <> · {epic.progress.closed} of {epic.progress.total} closed</>}
          </span>}
        </span>
        <span className="ml-auto shrink-0 rounded-full bg-muted px-2 py-0.5 text-xs tabular-nums">{items.length} ready</span>
      </button>
      <Link to={`/${project}/issues?epic=${epicKey ?? "none"}&layout=board`} aria-label={`Open board for ${title}`}
        className="inline-flex items-center gap-1 rounded-sm py-2 text-xs text-muted-foreground hover:text-foreground hover:underline">
        <LayersIcon aria-hidden className="size-3.5" /> Open board
      </Link>
    </div>
    {open && <div className="border-t"><QueueRows items={items} /></div>}
  </section>;
}

function QueueRows({ items }: { items: RankedIssue[] }) {
  return <ol className="divide-y">
    {items.map(({ issue, rank }) => <li key={issue.key} value={rank}>
      <Link to={keyPath(issue.key)} className="flex items-baseline gap-3 px-4 py-2.5 hover:bg-accent focus-visible:bg-accent">
        <span className="min-w-7 font-mono text-xs text-muted-foreground">#{rank}</span>
        <span className="min-w-0 flex-1 text-sm break-words">{issue.title}</span>
        <span className="shrink-0 font-mono text-xs text-muted-foreground">{issue.key}</span>
      </Link>
    </li>)}
  </ol>;
}
