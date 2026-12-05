import { ArrowUpRightIcon, Clock3Icon, FolderIcon, LayoutGridIcon, PlusIcon, SearchIcon, XIcon } from "lucide-react";
import { useId, useRef, useState, type KeyboardEvent } from "react";
import { useNavigate } from "react-router";
import type { Project } from "@/api/client";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import type { Projects } from "./useProjects";
import { useWorkspaces } from "./useWorkspaces";

type Props = {
  projects: Projects;
  current: Project | undefined;
  viewPath: string;
  onOpenChange: (open: boolean) => void;
  reload: () => Promise<void>;
  recentKeys: string[];
  administrator: boolean;
};

export function ProjectChooser({ projects, current, viewPath, onOpenChange, reload, recentKeys, administrator }: Props) {
  const navigate = useNavigate();
  const { workspaces, failed, reload: reloadWorkspaces } = useWorkspaces();
  const [query, setQuery] = useState("");
  const [scope, setScope] = useState("recent");
  const [active, setActive] = useState(0);
  const input = useRef<HTMLInputElement>(null);
  const results = useRef<HTMLDivElement>(null);
  const id = useId();
  const known = projects.at === "known" ? projects.projects : [];
  const names = new Map(workspaces.map(workspace => [workspace.id, workspace.name]));
  const counts = new Map<string, number>();
  for (const project of known) {
    const workspaceId = project.workspace_id ?? "ungrouped";
    counts.set(workspaceId, (counts.get(workspaceId) ?? 0) + 1);
  }
  const choices = [
    { id: "recent", name: "Recent" },
    { id: "all", name: "All projects" },
    ...workspaces,
    ...(counts.has("ungrouped") ? [{ id: "ungrouped", name: "No workspace" }] : []),
  ];
  const scoped = scope !== "recent" && scope !== "all";
  const terms = query.toLowerCase().trim().split(/\s+/).filter(Boolean);
  function workspaceName(project: Project) {
    return project.workspace_id ? names.get(project.workspace_id) ?? "Workspace" : "No workspace";
  }
  const matches = known.filter(project => {
    if (scoped && (project.workspace_id ?? "ungrouped") !== scope) return false;
    const label = `${project.key} ${project.name} ${workspaceName(project)}`.toLowerCase();
    return terms.every(term => label.includes(term));
  });
  const needle = terms.join(" ");
  function rank(project: Project) {
    if (project.key.toLowerCase() === needle || project.name.toLowerCase() === needle) return 0;
    if (project.key.toLowerCase().startsWith(needle) || project.name.toLowerCase().startsWith(needle)) return 1;
    return 2;
  }
  matches.sort((a, b) => rank(a) - rank(b) || a.name.localeCompare(b.name) || a.key.localeCompare(b.key));
  const recent = scope === "recent" && !needle
    ? recentKeys.flatMap(key => matches.find(project => project.key === key) ?? [])
    : [];
  const recentSet = new Set(recent.map(project => project.key));
  const found = [...recent, ...matches.filter(project => !recentSet.has(project.key))];
  const index = Math.min(active, Math.max(0, found.length - 1));
  const scopeName = choices.find(choice => choice.id === scope)?.name;
  const overviewUrl = scoped ? `/projects?workspace=${encodeURIComponent(scope)}` : "/projects";

  function go(path: string) {
    onOpenChange(false);
    void navigate(path);
  }

  function openProject(project: Project) {
    if (project.key === current?.key) {
      onOpenChange(false);
    } else {
      go(`/${project.key}/${viewPath}`);
    }
  }

  function chooseScope(next: string) {
    setScope(next);
    setQuery("");
    setActive(0);
    results.current?.scrollTo({ top: 0 });
  }

  function keyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.nativeEvent.isComposing || !found.length) return;
    if (event.key === "Enter") {
      event.preventDefault();
      openProject(found[index]);
    } else if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault();
      const direction = event.key === "ArrowDown" ? 1 : -1;
      const next = (index + direction + found.length) % found.length;
      setActive(next);
      results.current?.querySelectorAll('[role="option"]')[next]?.scrollIntoView({ block: "nearest" });
    }
  }

  const sectionName = needle ? "Search results" : recent.length ? "Recently opened" : scoped ? scopeName : "All projects";
  return (
    <div className="flex h-[min(30rem,var(--available-height,calc(100dvh-1rem)))] min-h-0 min-w-0 flex-col overflow-hidden md:flex-row">
      <nav aria-label="Workspaces" className="flex shrink-0 items-center gap-2 border-b bg-sidebar px-3 py-2 md:w-48 md:flex-col md:items-stretch md:gap-0 md:border-r md:border-b-0 md:px-2 md:py-3">
        <h2 className="hidden px-2.5 pt-1.5 pb-3 text-xs font-semibold tracking-wider text-muted-foreground uppercase md:block">Workspaces</h2>
        <select name="project-scope" aria-label="Project scope" value={scope} onChange={event => chooseScope(event.target.value)} className="h-9 min-w-0 flex-1 rounded-md border bg-background px-2 text-sm md:hidden">
          {choices.map(choice => <option key={choice.id} value={choice.id}>{choice.name}</option>)}
        </select>
        <div className="hidden min-h-0 flex-1 overflow-y-auto md:block">
          {choices.map((choice, i) => {
            const count = choice.id === "all" ? known.length : counts.get(choice.id);
            return (
              <button key={choice.id} type="button" aria-pressed={scope === choice.id}
                onClick={() => { chooseScope(choice.id); input.current?.focus(); }}
                className={cn("flex w-full items-center gap-2.5 rounded-md px-2.5 py-2 text-left text-sm hover:bg-sidebar-accent focus-visible:outline-ring", i === 2 && "mt-3", scope === choice.id && "bg-sidebar-accent font-semibold")}>
                {choice.id === "recent" ? <Clock3Icon className="size-4 shrink-0" />
                  : choice.id === "all" ? <LayoutGridIcon className="size-4 shrink-0" />
                  : choice.id === "ungrouped" ? <FolderIcon className="size-4 shrink-0" />
                  : <span aria-hidden className="grid size-6 shrink-0 place-items-center rounded-md bg-muted text-xs font-semibold">{choice.name.slice(0, 1).toUpperCase()}</span>}
                <span className="min-w-0 flex-1 truncate">{choice.name}</span>
                {choice.id !== "recent" && <span className="text-xs font-normal tabular-nums text-muted-foreground">{count ?? 0}</span>}
              </button>
            );
          })}
        </div>
        {administrator && (
          <Button variant="ghost" size="sm" className="shrink-0 justify-start md:mt-3" onClick={() => go("/projects?new-workspace=1")}>
            <PlusIcon />New workspace
          </Button>
        )}
        <Button size="icon" variant="ghost" aria-label="Close project picker" className="md:hidden" onClick={() => onOpenChange(false)}><XIcon /></Button>
      </nav>
      <div className="flex min-h-0 min-w-0 flex-1 flex-col bg-popover">
        <div className="flex shrink-0 items-center gap-2.5 border-b px-4">
          <SearchIcon className="size-4 shrink-0 text-muted-foreground" />
          <input ref={input} name="project-search" autoComplete="off" data-protonpass-ignore="true" autoFocus role="combobox"
            aria-label="Search projects" aria-autocomplete="list" aria-expanded aria-controls={id} aria-activedescendant={found.length ? `${id}-${index}` : undefined}
            placeholder="Search projects by name or key…" value={query} className="h-12 min-w-0 flex-1 bg-transparent text-base outline-none placeholder:text-muted-foreground md:text-sm"
            onChange={event => { setQuery(event.target.value); setActive(0); results.current?.scrollTo({ top: 0 }); }} onKeyDown={keyDown} />
          {query && <Button variant="ghost" size="icon-sm" aria-label="Clear search" onClick={() => { setQuery(""); setActive(0); input.current?.focus(); }}><XIcon /></Button>}
        </div>
        {failed && <p role="alert" className="px-4 pt-3 text-xs text-destructive">Workspaces could not be loaded. <button className="underline" onClick={() => void reloadWorkspaces()}>Retry workspaces</button></p>}
        <div ref={results} className="min-h-0 flex-1 overflow-y-auto overscroll-contain px-2 pb-2">
          {projects.at === "asking" && <p role="status" className="p-4 text-sm text-muted-foreground">Loading projects…</p>}
          {projects.at === "failed" && <div className="space-y-2 p-4"><p>The projects could not be loaded.</p><Button variant="outline" onClick={() => void reload()}>Try again</Button></div>}
          <div id={id} role="listbox" aria-label="Projects">
            {found.map((project, i) => {
              const isCurrent = project.key === current?.key;
              return (
                <div key={project.key} role="presentation">
                  {(i === 0 || i === recent.length) && <p aria-hidden className="px-2.5 pt-4 pb-2 text-xs font-medium text-muted-foreground">{i === 0 ? sectionName : "More projects"}</p>}
                  <button type="button" role="option" tabIndex={-1} id={`${id}-${i}`} aria-selected={i === index} aria-current={isCurrent || undefined}
                    onPointerMove={() => setActive(i)} onClick={() => openProject(project)}
                    className={cn("relative flex w-full items-center gap-3 rounded-md px-3 py-2.5 text-left hover:bg-accent", i === index && "bg-accent before:absolute before:inset-y-2 before:left-0 before:w-0.5 before:rounded-full before:bg-foreground")}>
                    <span aria-hidden className="grid size-9 shrink-0 place-items-center rounded-md border border-border/70 bg-muted font-mono text-xs font-medium">{project.key.slice(0, 2)}</span>
                    <span className="min-w-0 flex-1">
                      <span className="flex items-center gap-2">
                        <span className="truncate text-sm font-semibold">{project.name}</span>
                        {isCurrent && <span className="shrink-0 rounded border border-border bg-popover px-1.5 text-[0.6875rem] font-medium text-muted-foreground">Current</span>}
                      </span>
                      <span className="mt-0.5 block truncate text-xs text-muted-foreground"><span className="font-mono">{project.key}</span> · {workspaceName(project)}</span>
                    </span>
                  </button>
                </div>
              );
            })}
          </div>
          {projects.at === "known" && found.length === 0 && (
            <p role="status" className="px-2.5 py-6 text-sm text-muted-foreground">
              {needle ? "No matching projects" : scoped ? "No projects in this workspace." : "No projects yet."}
            </p>
          )}
        </div>
        <div className="flex shrink-0 items-center justify-between gap-1 border-t px-2 py-2">
          <Button variant="ghost" size="sm" onClick={() => go(overviewUrl)}><ArrowUpRightIcon />{scoped ? "Workspace overview" : "Project overview"}</Button>
          <Button variant="ghost" size="sm" onClick={() => go("/projects/new")}><PlusIcon />Create project</Button>
        </div>
      </div>
    </div>
  );
}
