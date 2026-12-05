import { api, describe, type IssueSummary } from "@/api/client";
import { issueRequest } from "./acts";
import type { Status } from "./statusLabel";

export const boardStatuses: Status[] = ["backlog", "todo", "in_progress", "review", "done", "canceled"];
export type BoardMove = {
  issue: IssueSummary;
  target: Status;
  act: "park" | "claim" | "release" | "close" | "review" | "reopen";
  label: string;
  field?: "Result" | "Comment";
};

/** Match a drop to one act. The card menu offers the exact same moves. */
export function boardMove(issue: IssueSummary, target: Status): BoardMove | undefined {
  const { status, claim } = issue;
  if (issue.deleted_at != null || target === status) return;
  const closed = status === "done" || status === "canceled";
  if (target === "todo") {
    if (closed || status === "review") return { issue, target, act: "reopen", label: status === "review" ? "Return to todo" : "Reopen", field: status === "review" ? "Comment" : undefined };
    if (claim) return { issue, target, act: "release", label: `Release claim held by ${claim.holder.name}` };
    if (status === "backlog") return { issue, target, act: "park", label: "Move to todo" };
  }
  if (closed) return;
  if (target === "done" || target === "canceled") return { issue, target, act: "close", label: `Close as ${target}`, field: "Result" };
  if (status === "review") return;
  if (target === "backlog" && status === "todo" && !claim) return { issue, target, act: "park", label: "Park in backlog" };
  if (target === "in_progress" && !claim) return { issue, target, act: "claim", label: "Claim issue" };
  if (target === "review") return { issue, target, act: "review", label: "Hand in for review", field: "Result" };
}

export async function performBoardMove({ issue, target, act }: BoardMove, text: string) {
  const params = { path: { key: issue.key } };
  if (act === "park") {
    const response = await api.PATCH("/issues/{key}", { params, headers: { "If-Match": issue.updated_at }, body: { status: target } as never });
    if (!response.data) throw new Error(describe(response.error, response.response.status));
    return response.data;
  }
  const result = text.trim() ? { result: text } : {};
  switch (act) {
    case "claim": return issueRequest("/issues/{key}/claim", issue, { force: false }, issue.updated_at);
    case "release": return issueRequest("/issues/{key}/release", issue, undefined, issue.updated_at);
    case "reopen": return issueRequest("/issues/{key}/reopen", issue, text.trim() ? { comment: text } : {}, issue.updated_at);
    case "review": return issueRequest("/issues/{key}/review", issue, result, issue.updated_at);
    case "close": return issueRequest("/issues/{key}/close", issue, { status: target, ...result }, issue.updated_at);
  }
}
