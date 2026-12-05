import {
  BookOpenIcon,
  CircleDotIcon,
  CalendarRangeIcon,
  HandIcon,
  LayersIcon,
  ListIcon,
  SquareKanbanIcon,
  PackageIcon,
  TagIcon,
  type LucideIcon,
} from "lucide-react";

/**
 * The views of a project, as ADR 0006 lists them, in the order the navigation
 * shows them. Every view is a route under `/:project/`, and the four issue
 * views carry their filter as the defaults the URL may add to — a pasted link
 * says what it shows.
 */
export type IssueFilter = {
  status?: string[];
  ready?: boolean;
  claimed?: string;
  has_open_question?: boolean;
};

export type View = {
  id: string;
  label: string;
  path: string;
  icon: LucideIcon;
  group: "views" | "structure";
  /** The list the view is a window on; absent for a view that is not a list of issues. */
  filter?: IssueFilter;
  /** What the view is for, in one sentence the empty state and the palette use. */
  hint: string;
};

export const views: View[] = [
  {
    id: "board",
    label: "Board",
    path: "issues",
    icon: SquareKanbanIcon,
    group: "views",
    hint: "Issues across the six workflow statuses.",
  },
  {
    id: "ready",
    label: "Ready for agents",
    path: "ready",
    icon: CircleDotIcon,
    group: "views",
    filter: { status: ["todo"], ready: true },
    hint: "What next would hand out, in that order.",
  },
  {
    id: "in-progress",
    label: "In progress",
    path: "in-progress",
    icon: LayersIcon,
    group: "views",
    filter: { status: ["in_progress"] },
    hint: "Who holds what, and since when.",
  },
  {
    // Not a filtered issue list: it has an endpoint of its own that says why
    // each issue is on it, and a screen of its own that reads it.
    id: "needs-you",
    label: "Needs you",
    path: "needs-you",
    icon: HandIcon,
    group: "views",
    hint: "What only a human can resolve: questions, reviews, triage and dead ends.",
  },
  {
    id: "all",
    label: "All issues",
    path: "issues",
    icon: ListIcon,
    group: "views",
    filter: {},
    hint: "Every issue of the project, filtered by the URL.",
  },
  {
    id: "epics",
    label: "Epics",
    path: "epics",
    icon: BookOpenIcon,
    group: "structure",
    hint: "What belongs together, with progress.",
  },
  {
    id: "cycles", label: "Cycles", path: "cycles", icon: CalendarRangeIcon,
    group: "structure", hint: "Plan issues for a period and review what finished.",
  },
  {
    id: "releases",
    label: "Releases",
    path: "releases",
    icon: PackageIcon,
    group: "structure",
    hint: "What shipped together.",
  },
  {
    id: "labels",
    label: "Labels",
    path: "labels",
    icon: TagIcon,
    group: "structure",
    hint: "The project's labels and their groups.",
  },
];

export function viewPath(project: string, view: View, currentSearch?: string): string {
  const path = `/${project}/${view.path}`;
  if (view.id !== "board" && view.id !== "all") return path;
  const search = new URLSearchParams(currentSearch);
  search.set("layout", view.id === "board" ? "board" : "list");
  return `${path}?${search}`;
}

/** Saved ready-list links may still specify the full set of issue filters. */
export function usesReadyQueue(search: string): boolean {
  const filters = new URLSearchParams(search);
  filters.delete("group");
  filters.delete("find");
  return filters.size === 0;
}

/** `PLAN-42` and `PLAN-E4` — what a pasted key looks like, case aside. */
export const keyPattern = /^([A-Z][A-Z0-9]*)-(E?\d+)$/i;

/**
 * The address of an issue or an epic. The path carries the project already, so
 * it carries the number alone and does not repeat itself: `PLAN-42` lives at
 * `/PLAN/issues/42` and `PLAN-E4` at `/PLAN/epics/E4`. The project comes from
 * the key, not from the page the link sits on, so a blocker in another project
 * leads to that project and not to a stranger of the same number here.
 */
export function keyPath(key: string): string {
  const parts = keyPattern.exec(key);

  if (parts === null) {
    return "/";
  }

  const project = parts[1]!.toUpperCase();
  const number = parts[2]!.toUpperCase();

  return number.startsWith("E") ? `/${project}/epics/${number}` : `/${project}/issues/${number}`;
}

/** Preserve the Needs you workflow when a row opens an issue. */
export function needsYouIssuePath(key: string): string {
  return `${keyPath(key)}?from=needs-you`;
}

/**
 * The address of a release. A release is named by whoever published it — a
 * version string rather than a key — so the name is escaped into the path, and
 * the open release is reached under the reserved name the instance gives it,
 * `unreleased`.
 */
export function releasePath(project: string, name: string): string {
  return `/${project}/releases/${encodeURIComponent(name)}`;
}

/**
 * The address of a space. The knowledge base is the second bracket and sits at
 * the root beside the projects rather than inside one (ADR 0027), so its
 * addresses start at `/spaces` — the same ones the contract uses, because a
 * space is named in running text and one form of that name is enough.
 */
export function spacePath(name: string): string {
  return `/spaces/${encodeURIComponent(name)}`;
}

/**
 * The address of a page in a space: the space, then the slugs from the root
 * down (ADR 0028). Each segment is escaped on its own — the slashes are the
 * address and not something inside a name, which is the same thing the
 * contract's catch-all parameter says.
 *
 * `pages` stands between the space and the path so that a page can never be
 * confused with what the space itself carries: `/spaces/handbook/new` and
 * `/spaces/handbook/settings` are the space's own screens, and no page reaches
 * them because every page address begins with `pages/`.
 */
export function pagePath(space: string, path: string): string {
  const segments = path.split("/").filter((segment) => segment !== "").map(encodeURIComponent);

  return `${spacePath(space)}/pages/${segments.join("/")}`;
}

/** The key a `/:project/issues/:number` address names — the way back from `keyPath`. */
export function pathKey(project: string, number: string): string {
  return `${project.toUpperCase()}-${number.toUpperCase()}`;
}

/**
 * The navigation's own entry of that id. It is here for whoever needs a view's
 * filter somewhere other than the screen — the count on a link asks the same
 * question the link leads to, and taking the filter from here is what keeps
 * the two from drifting apart. An unknown id is a mistake in the code, not a
 * state to render.
 */
export function viewOf(id: string): View {
  const found = views.find((view) => view.id === id);

  if (found === undefined) {
    throw new Error(`No view named ${id}.`);
  }

  return found;
}
