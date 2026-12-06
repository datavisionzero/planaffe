import { ChevronDownIcon, EllipsisIcon, PlusIcon } from "lucide-react";
import { lazy, Suspense, useRef, useState } from "react";
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from "react-router";
import type { IssueSummary } from "@/api/client";
import { Button, buttonVariants } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogTitle } from "@/components/ui/dialog";
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { Sheet, SheetContent, SheetTitle } from "@/components/ui/sheet";
import { useIsMobile } from "@/hooks/use-mobile";
import { cn } from "@/lib/utils";
import { useAct } from "@/shared/act";
import { MarkdownField } from "@/shared/MarkdownField";
import { useDraft } from "@/shared/useDraft";
import { useAttention } from "@/shell/useAttention";
import { keyPath } from "@/shell/views";
import { boardMove, boardStatuses, performBoardMove, type BoardMove } from "./boardMoves";
import { newBoardIssuePath } from "./issueLayout";
import type { ListQuery } from "./IssueListView";
import { PriorityMark } from "./priority";
import { priorityLabel } from "./priorityLabel";
import { StatusDot } from "./status";
import { statusLabel, type Status } from "./statusLabel";
import { useBoardColumns } from "./useBoardColumns";

const Detail = lazy(() => import("./IssueView").then(({ IssueContent }) => ({ default: IssueContent })));
const heading = (status: Status) => statusLabel(status).replace(/^./, (letter) => letter.toUpperCase());

export default function IssueBoard({ query }: { query: ListQuery }) {
  const narrow = useIsMobile();
  const location = useLocation();
  const navigate = useNavigate();
  const [search, setSearch] = useSearchParams();
  const { issuesPulse } = useAttention();
  const [revision, setRevision] = useState(0);
  const { column, loadMore } = useBoardColumns(query, issuesPulse, revision);
  const [selected, setSelected] = useState<Status>(boardStatuses.find((status) => query.status?.includes(status)) ?? "todo");
  const [collapsed, setCollapsed] = useState<Status[]>(["done", "canceled"]);
  const [dragging, setDragging] = useState<IssueSummary>();
  const [hover, setHover] = useState<Status>();
  const [pending, setPending] = useState<BoardMove>();
  const [notice, setNotice] = useState("");
  const { busy, error, run } = useAct();
  const opener = useRef<HTMLAnchorElement | null>(null);
  const panel = search.get("card");
  const boardAddress = location.pathname + location.search;

  async function move(action: BoardMove, value = "") {
    const updated = await run(() => performBoardMove(action, value));
    if (updated) setNotice(`${updated.key} is now ${statusLabel(updated.status)}.`);
    setRevision((n) => n + 1);
    return !!updated;
  }
  function choose(action: BoardMove) {
    if (busy) return;
    setNotice("");
    if (action.field) setPending(action);
    else void move(action);
  }
  function closePanel() {
    if (location.state?.boardPanel) { void navigate(-1); return; }
    const next = new URLSearchParams(search);
    next.delete("card");
    setSearch(next, { replace: true });
  }
  if (narrow && panel && /^([A-Z][A-Z0-9]*)-\d+$/i.exec(panel)?.[1]?.toUpperCase() === query.project?.toUpperCase()) {
    return <Navigate to={keyPath(panel)} replace />;
  }
  return <>
    {notice && <p role="status" className="border-b px-4 py-2 text-sm">{notice}</p>}
    {error && <p role="alert" className="border-b px-4 py-2 text-sm text-destructive">{error}</p>}
    {narrow && <label className="px-3 pt-3">
      <span className="sr-only">Board column</span>
      <select name="board-column" className="h-10 w-full rounded-md border bg-background px-3 text-sm font-medium" value={selected} onChange={(e) => setSelected(e.target.value as Status)}>
        {boardStatuses.map((status) => <option value={status} key={status}>{heading(status)} · {column(status).total ?? "…"}</option>)}
      </select>
    </label>}
    <div aria-label="Issue board" role="region" className="relative flex min-h-0 min-w-0 flex-1 items-stretch gap-3 overflow-x-auto bg-muted/25 p-3">
      {(narrow ? [selected] : boardStatuses).map((status) => {
        const { cards, total, next, busy: reading, error: refusal } = column(status);
        const folded = !narrow && collapsed.includes(status);
        const drop = dragging && boardMove(dragging, status);
        return <section key={status} aria-label={heading(status)}
          className={cn("flex min-h-0 w-64 shrink-0 flex-col overflow-hidden rounded-lg border bg-muted/50 max-md:w-full", drop && "border-dashed border-foreground/50", drop && hover === status && "bg-accent ring-2 ring-ring")}
          onDragOver={(event) => { if (!drop || busy) return; event.preventDefault(); event.dataTransfer.dropEffect = "move"; setHover(status); }}
          onDragLeave={(event) => { if (!(event.relatedTarget instanceof Node) || !event.currentTarget.contains(event.relatedTarget)) setHover(undefined); }}
          onDrop={(event) => { event.preventDefault(); setDragging(undefined); setHover(undefined); if (drop) choose(drop); }}>
          <div className="flex min-h-11 items-center gap-2 px-2">
            {narrow ? <h2 className="sr-only">{heading(status)}</h2> :
              <button type="button" aria-expanded={!folded} aria-label={`${heading(status)}, ${total ?? "…"} issues`} onClick={() => setCollapsed((old) => old.includes(status) ? old.filter((x) => x !== status) : [...old, status])}
                className="flex min-h-9 min-w-0 items-center gap-2 rounded px-1 text-sm font-semibold focus-visible:outline-2 focus-visible:outline-ring">
                <StatusDot status={status} /><span>{heading(status)}</span>
                <span className="font-mono text-xs font-normal text-muted-foreground">{total ?? "…"}</span>
                <ChevronDownIcon aria-hidden className={cn("size-3 text-muted-foreground", folded && "-rotate-90")} />
              </button>}
            {(status === "backlog" || status === "todo") && <Link className={cn(buttonVariants({ variant: "ghost", size: narrow ? "sm" : "icon-sm" }), "ml-auto")} aria-label={`New issue in ${heading(status)}`}
              to={newBoardIssuePath(query.project!, search, status)} state={{ fromBoard: boardAddress }}><PlusIcon />{narrow && "New issue"}</Link>}
          </div>
          {drop && <p className="mx-2 mb-2 rounded border border-dashed px-2 py-1 text-xs">{drop.label}</p>}
          {refusal && <p role="alert" className="p-2 text-xs text-destructive">{refusal} <button type="button" className="underline" onClick={() => setRevision((n) => n + 1)}>Retry</button></p>}
          {!folded && <div className="relative min-h-0 flex-1 space-y-2 overflow-y-auto px-2 pb-2" aria-busy={reading === true}>
            {cards.map((issue) => <article key={issue.key} data-issue-key={issue.key}
              draggable={!busy && issue.deleted_at == null}
              onDragStart={(event) => { event.dataTransfer.setData("text/plain", issue.key); event.dataTransfer.effectAllowed = "move"; setDragging(issue); }}
              onDragEnd={() => { setDragging(undefined); setHover(undefined); }}
              className="rounded-md border bg-card p-3 text-card-foreground shadow-xs">
              <div className="flex items-start gap-1">
                <Link to={keyPath(issue.key)} draggable={false} onClick={(event) => {
                  if (narrow || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || event.button !== 0) return;
                  event.preventDefault();
                  opener.current = event.currentTarget;
                  const params = new URLSearchParams(search);
                  params.set("card", issue.key);
                  setSearch(params, { state: { boardPanel: true } });
                }} className="min-w-0 flex-1 rounded-sm focus-visible:outline-2 focus-visible:outline-ring">
                  <span className="block font-mono text-xs text-muted-foreground">{issue.key}</span>
                  <span className="mt-1 block text-sm leading-snug font-semibold wrap-anywhere">{issue.title}</span>
                </Link>
                {issue.deleted_at == null && <DropdownMenu><DropdownMenuTrigger render={<Button variant="ghost" size="icon-sm" disabled={busy} aria-label={`Actions for ${issue.key}`} />}><EllipsisIcon /></DropdownMenuTrigger>
                  <DropdownMenuContent align="end">{boardStatuses.map((target) => {
                    const action = boardMove(issue, target);
                    return action && <DropdownMenuItem key={target} onClick={() => choose(action)}>{action.label}</DropdownMenuItem>;
                  })}</DropdownMenuContent>
                </DropdownMenu>}
              </div>
              <div className="mt-3 flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-muted-foreground">
                <span className="inline-flex items-center gap-1"><PriorityMark priority={issue.priority} />{priorityLabel(issue.priority)}</span>
                {issue.claim && <span>Claimed by {issue.claim.holder.name}</span>}
                {issue.ready && <span>Ready</span>}
                {issue.open_blockers > 0 && <span>Blocked · {issue.open_blockers}</span>}
                {issue.open_questions > 0 && <span>Questions · {issue.open_questions}</span>}
              </div>
            </article>)}
            {total === 0 && <p className="p-2 text-xs text-muted-foreground">No matching issues</p>}
            {next && <Button size="sm" variant="outline" disabled={reading} onClick={() => loadMore(status)}>Load more {statusLabel(status)} issues</Button>}
          </div>}
        </section>;
      })}
    </div>
    {pending && <MoveDialog action={pending} busy={busy} error={error} onDismiss={() => setPending(undefined)} perform={(value) => move(pending, value)} />}
    <Sheet open={panel !== null} onOpenChange={(open) => { if (!open) closePanel(); }}>
      {panel && <SheetContent side="right" finalFocus={opener} className="gap-0 overflow-y-auto pt-10 data-[side=right]:sm:max-w-4xl">
        <SheetTitle className="sr-only">{panel}</SheetTitle>
        <Suspense fallback={<p className="p-4">Loading issue…</p>}><Detail key={panel} issueKey={panel} /></Suspense>
      </SheetContent>}
    </Sheet>
  </>;
}

function MoveDialog({ action, busy, error, onDismiss, perform }: {
  action: BoardMove; busy: boolean; error?: string; onDismiss: () => void; perform: (value: string) => Promise<boolean>;
}) {
  const { value, setValue, clear, recovery } = useDraft(`issue:${action.issue.key}:board:${action.target}`, "", action.issue.updated_at);
  const save = async () => {
    if (!busy && await perform(value)) { clear(); onDismiss(); }
  };
  return <Dialog open onOpenChange={(open) => { if (!open && !busy) onDismiss(); }}>
    <DialogContent className="sm:max-w-lg">
      <DialogTitle>{action.label}</DialogTitle>
      <DialogDescription>{action.issue.key} · {action.issue.title}</DialogDescription>
      {recovery}
      <MarkdownField label={action.field!} hint="Optional" value={value} onChange={setValue} size="compact" onSubmit={() => void save()} />
      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      <DialogFooter><Button variant="outline" disabled={busy} onClick={onDismiss}>Cancel</Button><Button disabled={busy} onClick={() => void save()}>{action.label}</Button></DialogFooter>
    </DialogContent>
  </Dialog>;
}
