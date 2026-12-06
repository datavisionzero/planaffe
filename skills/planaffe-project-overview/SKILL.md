---
name: planaffe-project-overview
description: Give a quick, read-only overview of the current planaffe project's unfinished work, open epics, questions, workable issues and partially finished epics, with a recommendation for what to tackle next. Does not change or implement anything.
---

# Overview of the current project

Help the user see what remains, what needs their attention and what could move
next. Return a concise snapshot in the conversation, not a planning session or
an implementation run.

## Resolve the project

Call `read_me` on the connected planaffe server and check that `kind` is
`agent`. Use the project named by the user or the `project` entry in the
checkout's root `.planaffe` file. Ask for the project key if neither supplies
it. Call `read_project` with that key and read its instructions. Pass the
project explicitly to scoped tools (`project` or `key` as advertised by
`tools/list`). A missing project must never widen a query.

Use the whole project, including every epic and repository label. Call the
following read-only tools. Replace `PLAN` with the selected project key.

| Tool | Arguments |
| --- | --- |
| `list_epics` | `{"project":"PLAN","status":"open","limit":200}` |
| `list_issues` | `{"project":"PLAN","status":["backlog","todo","in_progress","review"],"limit":200}` |
| `list_questions` | `{"project":"PLAN","open":true,"limit":200}` |
| `list_needs_you` | `{"key":"PLAN","limit":200}` |
| `preview_next` | `{"key":"PLAN","limit":200}` |

Where `has_more` is true, follow `next_cursor` using `cursor` with the same
filters. Leave `repo` and `ready` unset for this overview. Report incomplete
reads and qualify any affected counts. Use slim issue rows and epic progress
for counts. Fetch `read_epic` and `read_issue` by key only where the detail
helps explain an obstacle or recommendation.

Interpret the evidence carefully:

- Open issues are `backlog`, `todo`, `in_progress` and `review`. Include issues
  without an epic and open issues in closed epics; an epic's status does not
  close its issues or gate workability. Count each issue key once, including
  sub-issues without adding their parent's sub-issue counts again.
- Use the server's `preview_next` preview for what this agent could take now, and its
  order for the default implementation recommendation. `ready`, `todo` or the
  absence of questions alone does not establish workability.
- Count open questions separately from the distinct issues carrying them.
  Group the most relevant questions by issue and summarize what decision is
  missing. Use `list_needs_you` to distinguish reviews, triage and stuck blocker
  chains. These categories may overlap; do not add them into an issue total.
- Distinguish empty open epics, epics with work remaining and some issues done,
  epics with work in progress or review, and open epics whose issues are all
  closed. Keep done and canceled counts separate: canceled is not delivered.
  All issues closed suggests checking whether the epic can close, not proof
  that its intended outcome was achieved.
- A parked backlog or a large issue count is not itself poor maintenance.
  Do not invent a standing or call work stale solely because it is old.

## Give the overview and stop

Lead with the number of open epics and open issues, how much is workable now,
and how many open questions affect how many issues. Give one short line per
open epic with its key, purpose, progress and main remaining obstacle or next
step. For a large project, show the most relevant epics and explicitly count
those omitted so the summary stays quick to read.

Briefly highlight human decisions, reviews, partly finished epics worth
finishing, empty epics needing a breakdown, and issues outside open epics when
present. Recommend one concrete next step with its key and a short reason.
Prefer resolving an obstacle that unlocks useful work or finishing a partly
delivered epic when the evidence supports it; otherwise use the first workable
issue. Explain if this differs from `preview_next` order. Respect existing claims and
priorities. If nothing is workable, name the actual obstacle and who can
resolve it. If nothing remains, say so without inventing follow-up work.

Keep recommendations separate from facts and do not infer implementation or
merge completion from tracker status alone. This is a snapshot, not an atomic
report; reconcile materially inconsistent reads before making a strong claim.

Stop after reporting. Do not claim, create, edit, answer, comment on, close or
release anything; do not start another skill, implement, commit, push or merge.
Keep project content in the conversation, out of tracked files and public
issues. A suggested next step is not authorization to execute it.
