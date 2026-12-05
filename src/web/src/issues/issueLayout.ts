import { recall, remember } from "@/shared/storage";

type Layout = "board" | "list";

function preference(userId: string, project: string | undefined) {
  return `planaffe.issue-layout:${userId}:${project?.toUpperCase()}`;
}

export function issueLayout(userId: string, project: string | undefined, search: URLSearchParams): Layout {
  const explicit = search.get("layout");
  if (explicit === "board" || explicit === "list") return explicit;
  return recall("local", preference(userId, project)) === "board" ? "board" : "list";
}

export function rememberIssueLayout(userId: string, project: string | undefined, layout: Layout) {
  remember("local", preference(userId, project), layout);
}

export function newBoardIssuePath(project: string, search: URLSearchParams, status?: "todo" | "backlog") {
  const defaults = new URLSearchParams();
  for (const field of ["epic", "cycle"]) {
    const values = search.getAll(field);
    if (values.length === 1 && values[0] && values[0] !== "none") defaults.set(field, values[0]);
  }
  if (status) defaults.set("status", status);
  return `/${project}/issues/new${defaults.size ? `?${defaults}` : ""}`;
}
