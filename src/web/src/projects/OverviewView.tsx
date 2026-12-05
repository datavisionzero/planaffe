import { lazy, Suspense, useEffect, useRef } from "react";
import { Link, useSearchParams } from "react-router";
import { useWorkspaces } from "./useWorkspaces";
import { useSession } from "@/session/useSession";
import { PageHeader } from "@/shared/PageHeader";
import { cn } from "@/lib/utils";
import { celebrate } from "./celebrate";
import { counts, look, reason, type ProjectStanding, type Standing } from "./standing";
import { useOverview } from "./useOverview";

const WorkspaceManager = lazy(() => import("./WorkspaceManager").then(module => ({ default: module.WorkspaceManager })));

/**
 * The overview (`docs/human-interface.md`): one tile per project, saying how
 * that project stands and why. The one screen of the application that answers
 * across projects, and what `/` lands on.
 *
 * The instance decides the step and the order (ADR 0024); this screen draws
 * them. Worst first, so that what needs a human is the first thing under the
 * reader's eye — and the whole tile is the link, leading at the reason rather
 * than merely at the project.
 */
export function OverviewView() {
  const { overview, reload } = useOverview();
  const { workspaces, failed, reload: reloadWorkspaces } = useWorkspaces();
  const { me } = useSession();
  const [params, setParams] = useSearchParams();
  const filter = params.get("workspace") ?? params.get("group") ?? "all";
  const creatingWorkspace = params.get("new-workspace") === "1";
  function finishCreating(workspaceId?: string) {
    const next = new URLSearchParams(params);
    next.delete("new-workspace");
    if (workspaceId) {
      next.delete("group");
      next.set("workspace", workspaceId);
    }
    setParams(next, { replace: true });
  }
  const sections = overview.at === "known" ? [...new Set(overview.projects.map(p => p.workspace_id ?? "ungrouped"))].map(id => ({
    id, name: workspaces.find(g => g.id === id)?.name ?? (id === "ungrouped" ? "No workspace" : "Workspace"),
    projects: overview.projects.filter(p => (p.workspace_id ?? "ungrouped") === id),
  })).filter(g => filter === "all" || filter === g.id) : [];
  const tiles = useRef(new Map<string, HTMLElement>());
  const seen = useRef(new Map<string, Standing>());

  // A step that changed while somebody was looking at it. Never on the first
  // sight of a project: arriving at a screen that is already `clear` is not
  // the moment anything was finished, and confetti on every visit is confetti
  // that means nothing by Thursday.
  useEffect(() => {
    if (overview.at !== "known") {
      return;
    }

    let cleared = false;

    for (const project of overview.projects) {
      const was = seen.current.get(project.key);
      seen.current.set(project.key, project.standing);

      if (was === undefined || was === project.standing) {
        continue;
      }

      if (project.standing === "clear") {
        cleared = true;
      } else if (project.standing === "running" && (was === "waiting" || was === "neglected")) {
        // Smaller, and at the tile: the load is off, the work goes on. Keeping
        // the two apart is what keeps the big one worth something.
        const tile = tiles.current.get(project.key);
        if (tile !== undefined) {
          void celebrate({ kind: "relieved", at: tile });
        }
      }
    }

    // Once, however many projects arrived at it in the same answer.
    if (cleared) {
      void celebrate({ kind: "clear" });
    }
  }, [overview]);

  return (
    <>
      <PageHeader
        title="Overview"
        meta={overview.at === "known" ? `${overview.projects.length}` : undefined}
      />

      <div className="flex flex-wrap items-center justify-between gap-3 border-b px-4 py-3">
        <label className="flex items-center gap-2 text-sm">Show workspace
          <select name="workspace" aria-label="Show workspace" value={filter} className="rounded-md border bg-background px-3 py-2" onChange={e => { const next = new URLSearchParams(params); next.delete("group"); if (e.target.value === "all") next.delete("workspace"); else next.set("workspace", e.target.value); setParams(next); }}>
            <option value="all">All projects</option>{workspaces.map(g => <option key={g.id} value={g.id}>{g.name}</option>)}<option value="ungrouped">No workspace</option>
          </select>
        </label>
        {me.administrator && <Suspense fallback={null}><WorkspaceManager
          key={creatingWorkspace ? "create" : "manage"}
          finishCreating={creatingWorkspace ? finishCreating : undefined}
          workspaces={workspaces} reload={async () => { await reloadWorkspaces(); reload(); }}
        /></Suspense>}
        {failed && <p role="alert" className="text-sm text-destructive">Workspaces could not be loaded. <button className="underline" onClick={() => void reloadWorkspaces()}>Retry workspaces</button></p>}
      </div>
      {overview.at === "asking" && (
        <p role="status" aria-busy className="p-4 text-sm text-muted-foreground">Looking at your projects…</p>
      )}

      {overview.at === "failed" && (
        <div className="space-y-2 p-4 text-sm">
          <p className="text-destructive">{overview.why}</p>
          <button type="button" className="text-brand underline-offset-4 hover:underline" onClick={reload}>
            Try again
          </button>
        </div>
      )}

      {overview.at === "known" && overview.projects.length === 0 && (
        <div className="flex flex-1 flex-col items-center justify-center gap-2 p-8 text-center">
          <p className="font-medium">No project yet.</p>
          <p className="text-sm text-muted-foreground">
            <Link to="/projects/new" className="text-brand underline-offset-4 hover:underline">Create one</Link>
            {" "}and it appears here.
          </p>
        </div>
      )}

      {overview.at === "known" && overview.projects.length > 0 && (
        <div className="p-4">
          {/* One number for the instance, not one per tile: with no agent,
              nothing anywhere is picked up, and creating one is a single act
              that has nothing to do with any project on this screen. */}
          {overview.agents === 0 && (
            <p className="mb-3 text-sm text-muted-foreground">
              No agent can take work on this instance.{" "}
              <Link to="/settings/agents" className="text-brand underline-offset-4 hover:underline">Create an agent</Link>.
            </p>
          )}
          <div className="space-y-5">
            {sections.map(section => <details key={section.id} open className="rounded-xl border bg-card">
              <summary className="cursor-pointer rounded-xl px-4 py-3 text-sm font-medium hover:bg-accent">
                {section.name}<span className="ml-2 text-muted-foreground">{section.projects.length} projects</span>
                {section.projects.some(p => p.standing === "waiting" || p.standing === "neglected") && <span className="ml-3 text-brand">Needs your attention</span>}
              </summary>
              <ul className="grid gap-3 px-3 pb-3 sm:grid-cols-2 xl:grid-cols-3">{section.projects.map(project => <Tile key={project.key} project={project} now={overview.read} held={element => { if (element === null) tiles.current.delete(project.key); else tiles.current.set(project.key, element); }} />)}</ul>
            </details>)}
            {sections.length === 0 && <p className="p-6 text-center text-muted-foreground">No projects in this workspace yet. Assign a workspace in project settings.</p>}
          </div>
        </div>
      )}
    </>
  );
}

function Tile({ project, now, held }: { project: ProjectStanding; now: number; held: (element: HTMLElement | null) => void }) {
  const drawn = look[project.standing];
  const Icon = drawn.icon;
  const to = drawn.view === null ? `/${project.key}` : `/${project.key}/${drawn.view}`;
  const said = counts(project);

  return (
    <li ref={held}>
      <Link
        to={to}
        className="flex h-full flex-col gap-2 rounded-lg border bg-card p-3 transition-colors hover:bg-accent"
        style={{ borderLeftColor: `var(--${drawn.tone})`, borderLeftWidth: "3px" }}
      >
        <div className="flex items-start gap-2">
          <span className="font-mono text-xs font-medium tracking-wide text-brand">{project.key}</span>
          <span className="min-w-0 flex-1 truncate text-sm font-medium">{project.name}</span>
          {/* The icon is decoration: the word beside it says the same thing,
              so a reader who cannot see the colour or the glyph loses nothing. */}
          <span aria-hidden className="flex shrink-0 gap-0.5" style={{ color: `var(--${drawn.tone})` }}>
            {Array.from({ length: drawn.icons }, (_, at) => <Icon key={at} className="size-4" />)}
          </span>
        </div>
        <div>
          <p className="text-sm font-medium" style={{ color: `var(--${drawn.tone})` }}>{drawn.word}</p>
          <p className="text-xs text-muted-foreground">{reason(project, now)}</p>
        </div>
        {said !== null && (
          <p className={cn("mt-auto border-t pt-2 text-xs text-muted-foreground", "font-mono")}>{said}</p>
        )}
      </Link>
    </li>
  );
}
