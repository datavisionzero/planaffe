import { Popover } from "@base-ui/react/popover";
import { ChevronsUpDownIcon, LayoutGridIcon } from "lucide-react";
import { lazy, Suspense, useId, useRef } from "react";
import type { Project } from "@/api/client";
import { cn } from "@/lib/utils";
import type { Projects } from "./useProjects";
import { useWorkspaces } from "./useWorkspaces";

const ProjectChooser = lazy(() => import("./ProjectSwitcher").then(module => ({ default: module.ProjectChooser })));

type Props = {
  projects: Projects;
  current: Project | undefined;
  viewPath: string;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  reload: () => Promise<void>;
  recentKeys: string[];
  administrator: boolean;
  inRail: boolean;
};

export function ProjectFlyout({ open, onOpenChange, inRail, ...chooser }: Props) {
  const { current } = chooser;
  const { workspaces } = useWorkspaces();
  const workspace = current?.workspace_id
    ? workspaces.find(item => item.id === current.workspace_id)?.name ?? "Workspace"
    : "No workspace";
  const id = useId();
  const trigger = useRef<HTMLButtonElement>(null);

  return <Popover.Root open={open} onOpenChange={onOpenChange} triggerId={id}>
    <Popover.Trigger
      id={id} ref={trigger} aria-label="Switch project" aria-describedby={`${id}-context`}
      className={cn(
        "flex min-w-0 items-center gap-2.5 rounded-lg text-left outline-none transition-colors hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring aria-expanded:bg-accent",
        inRail ? "w-full bg-sidebar-accent/70 px-2.5 py-2" : "max-w-[65vw] px-1.5 py-0.5",
      )}
    >
      <span aria-hidden className="grid size-8 shrink-0 place-items-center rounded-lg border border-foreground/10 bg-background font-mono text-xs font-semibold">
        {current ? current.key.slice(0, 2) : <LayoutGridIcon className="size-4" />}
      </span>
      <span id={`${id}-context`} className="min-w-0 flex-1">
        <span className="block truncate text-sm font-semibold">{current?.name ?? "Choose a project"}</span>
        <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
          {current && <><span className="shrink-0 font-mono">{current.key}</span><span aria-hidden>·</span></>}
          <span className="truncate">{current ? workspace : "Workspaces"}</span>
        </span>
      </span>
      <ChevronsUpDownIcon aria-hidden className="size-3.5 shrink-0 text-muted-foreground" />
    </Popover.Trigger>
    <Popover.Portal>
      <Popover.Positioner
        anchor={trigger} side={inRail ? "right" : "bottom"} align="start"
        sideOffset={inRail ? 10 : 6} collisionPadding={8}
        collisionAvoidance={{ side: "none", align: "shift" }}
        className="z-50"
      >
        <Popover.Popup
          aria-label="Switch project" finalFocus={trigger}
          className="flex max-h-[min(34rem,var(--available-height))] w-[min(45rem,var(--available-width))] flex-col overflow-hidden rounded-xl border bg-popover text-sm text-popover-foreground shadow-xl outline-none motion-safe:data-open:animate-in motion-safe:data-open:fade-in-0 motion-safe:data-[side=right]:slide-in-from-left-2 motion-safe:data-[side=bottom]:slide-in-from-top-1"
        >
          <Suspense fallback={<p role="status" className="p-4">Loading projects…</p>}>
            <ProjectChooser {...chooser} onOpenChange={onOpenChange} />
          </Suspense>
        </Popover.Popup>
      </Popover.Positioner>
    </Popover.Portal>
  </Popover.Root>;
}
