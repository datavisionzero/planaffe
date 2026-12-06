---
name: planaffe-plan-epic
description: Turn an existing planaffe epic into implementable issues, asking the user only for necessary decisions. Use for breaking down an epic; without an epic key, select the oldest open epic with no issues. Does not implement the issues.
---

# Plan an epic

Produce a coherent set of issues that covers the epic's outcome, with explicit
acceptance criteria and blockers. Work in the user's current project unless
they name another one.

## Establish the context

Call `read_me` on the connected planaffe server and check that `kind` is
`agent`. Use the project named by the user or the `project` entry in the
checkout's root `.planaffe` file. Ask for the project key if neither supplies
it. Call `read_project` with that key and read its instructions. Pass the
project explicitly to scoped tools (`project` or `key` as advertised by
`tools/list`). A missing project must never widen a query.
Read the repository instructions, relevant code and architecture decisions.

With an epic key, read `read_epic` with the epic key and verify its project. If it
is closed, ask before reopening or extending it. Without a key:

1. Read every page of `list_epics` with the project, `status: open` and `limit: 200`.
   Follow `has_more` and `next_cursor` with `cursor`; the list is newest first.
2. Keep epics with `progress.total == 0`, including no done or canceled issues.
   Choose the oldest `created_at`, breaking ties by the numeric part of the
   epic key. Deleted issues are absent from normal counts.
3. Read that epic and announce the selection. If none qualifies, report that
   there is no empty open epic and stop without creating an epic.

Read every page of `list_issues` with the project, epic key and `limit: 200`, with no
status filter. For an explicitly selected epic with existing issues, inspect
their full context and results and plan only missing work. Do not duplicate
completed, canceled or already planned scope without a new user decision.

## Resolve and create

Use the epic description as shared context. Inspect the code before proposing
work already implemented. Split the outcome into independently verifiable
issues, usually small enough for one focused commit. Each description states
the intended behavior, scope, acceptance criteria and useful validation.
Represent actual sequencing with `blocked_by`, not just prose or priority.
Use existing project labels and priority conventions; default to priority 2
when no convention or urgency says otherwise.

Ask only questions that materially affect scope, behavior or acceptance and
cannot be answered from existing evidence. Offer concrete alternatives with a
recommendation and consequences, while allowing a free-form answer. Continue
independent planning while waiting, but never interpret silence as a decision.
Once clear, create the issues without a separate approval ceremony.

Call `create_issues` with the project and an `issues` array to create a
related set with its blocker edges in one transaction. Each item takes
`title`, Markdown `description`, `epic`, `priority`, `ready` and `labels`.
Give items a local `ref` when needed. A `blocked_by` entry can name a ref in
this batch or an existing issue key. Include the checkout's optional `repo` label from `.planaffe` in the issue's
`labels` array when appropriate. For a cross-repository
epic, assign each issue to its own existing label.

Every created issue is either implementable and `ready`, or has a blocking
human decision and immediately receives `ask_question` with its issue key and question.
Leaving `ready` false alone does not block selection when triage is disabled.
If an essential answer is pending, defer creation of the affected issue or
create it with the question; do not invent the answer. Do not claim issues
merely to plan them.

Immediately before writing, reread the epic and its issues to detect concurrent
planning. Epics have no claim, so this is not an atomic planning lock. If
another planner is active, coordinate with the user instead of creating a
competing breakdown. Include a unique `idempotency_key` on each write and reuse it with identical
arguments after a lost response. Reconcile uncertain outcomes before a new write.

Keep agreed shared decisions in the epic description where needed, preserving
existing content. Call `change_epic` with `key`, `description` and the last
read `updated_at` in `if_match`. On a stale response, reread and reconcile.
Keep temporary plans and internal issue content out of tracked files unless
publication was requested.

Finish by verifying the created issues, epic membership and blockers. Summarize
the issue keys, implementation order and outstanding questions. Do not implement,
commit, push, merge or close the epic as part of planning.
