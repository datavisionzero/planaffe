---
name: planaffe-deliver-next-issue
description: Deliver exactly one planaffe issue selected by an atomic claim as one goal, including implementation, validation, commit, push and verified merge. Use when the user asks for the next workable issue, whether or not it belongs to an epic; do not use to deliver a whole epic or drain an issue queue.
---

# Deliver the next issue

Select and deliver exactly one issue. An explicit request to use this workflow
authorizes its commit, push and merge under repository rules. Automatic skill
discovery during discussion does not authorize publication. Preserve narrower
user limits and required human approvals. Never force-push, bypass protections
or disable checks.

## Select once

Call `read_me` on the connected planaffe server and check that `kind` is
`agent`. Use the project named by the user or the `project` entry in the
checkout's root `.planaffe` file. Ask for the project key if neither supplies
it. Call `read_project` with that key and read its instructions. Pass the
project explicitly to scoped tools (`project` or `key` as advertised by
`tools/list`). A missing project must never widen a query.
Read repository instructions, architecture decisions, git status, branch and
remotes. Confirm the checkout can deliver the requested work. Use its optional
`repo` value from `.planaffe` on every preview and take. If the checkout has
no repo entry, check that project-wide selection fits this repository before
claiming. Supply a fresh `idempotency_key` for each intended write and reuse
that key with identical arguments when retrying a lost response.

Check the harness's active goal first. If it already names one issue from this
workflow, resume that issue and its existing branch or pull or merge request;
do not select another. Do not silently replace an unrelated active goal. If the harness has no goal facility, track the same single-issue objective
explicitly and disclose that limitation.

For a new run, call `take_next` with the project key exactly once,
with the current repository filter and no epic or extra ready filter. The
server selects and claims the highest-ranked *workable* issue atomically:
priority first, then an epic nobody else is working in, then age. Workable
means `todo`, unclaimed, permitted by project triage, and free of questions,
open blockers and other gates. A ticket may have an epic or none. Do not pick
the oldest row from `list_issues`, claim a different issue by key, or pull
another issue after finishing this one. An `issue: null` response means no issue is workable in scope. Report its
reasons and stop without creating an empty goal. After an uncertain response,
retry the same claim with its original idempotency key and arguments. Inspect
your claims before issuing a new request.

Read `read_issue` with the issue key before editing. Announce the selected issue
and its completion condition. When available, create one goal with `create_goal`; its objective
names only this issue's acceptance criteria, appropriate checks, its commit,
push, actual merge and required acceptance. Set a budget only when the user
specified one. If goal creation fails after claiming, record the state and
release your claim before stopping. Never replace an unrelated goal.
If the issue context cannot be read, release your claim and stop as well.

## Implement this issue

Use an existing suitable branch or a short-lived branch targeting the normal
integration branch. Isolate unrelated working-tree changes. Read the issue's
full context, including its epic description when present, but do not expand
the goal to other tickets in that epic. Check for already committed work before
repeating it. Renew a long-running claim with `claim_issue` on the same key; if the
claim is lost, stop writing and reconcile ownership. Never take over somebody
else's claim.

Implement the acceptance criteria, run appropriate checks and make one focused
commit for this issue. Do not create an empty commit or include unrelated
changes. Record validation and the commit in the issue result or a non-blocking
comment. Keep internal issue keys and contents out of public branch names,
commits and request descriptions unless the user explicitly asks to publish
them.

If work needs a human decision, use `ask_question` with the issue key and question; a comment
does not block selection. Do not answer your own question. Record progress and
release your own claim when leaving unfinished work. Stop with this issue;
do not claim a replacement.

Respect the project's definition of delivered. If implementation and checks
already satisfy it, use `close_issue` with the key, `status: done` and a Markdown `result`. If done
requires merge, record progress and use `review_issue` with the key and result
for handoff, or maintain the claim while actively delivering it. Do not mark a
local commit done. Required human review remains a human decision.

## Publish and finish

Run final checks and inspect the staged diff and every commit to be pushed for
secrets and private information. Push only this issue's authorized work.
Create or update its pull or merge request against the correct target, with a
public description of behavior and validation. Follow CI, fix failures caused
by this change and address actionable review feedback within this issue's
scope. Wait for required approvals without bypassing them.

Merge with the repository's supported method when permitted. If auto-merge is
enabled, continue until the host reports an actual merge. Verify the merge
commit is reachable from the target branch. If credentials, approvals or an
external failure prevent delivery, preserve the work and report the exact
remaining action without repeatedly retrying a denied operation.

After merge, reconcile the issue result and close it under project rules.
Complete the goal only when this one issue is delivered and accepted and its
work is merged. Report the request URL, merge commit, validation and final
issue state, or the precise outstanding work. Do not claim a second issue,
publish a release or deploy unless separately requested.
