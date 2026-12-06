---
name: planaffe-deliver-epic
description: Implement a planaffe epic as one goal, preferably committing each issue, then push, open a pull or merge request, and follow it through CI and actual merge. Use when the user asks to deliver an epic end to end, not just plan it or inspect its status.
---

# Deliver an epic

Carry one epic through implementation and verified merge. An explicit request
to use this workflow includes commits, pushing the epic's work and merging it
under the repository's rules. Automatic discovery during discussion does not
authorize publication. Preserve narrower user limits and required human
approvals. Never force-push, bypass protections or turn off required checks.

## Select the scope and goal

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

With an epic key, read `read_epic` with the epic key and verify its project.
Without one, call `preview_next` with the project key and repository scope.
Follow `next_cursor` using `cursor` while `has_more` is true. Preserve server
order and select the first issue belonging to an open epic, checking
`read_epic` as needed. If all pages yield no eligible epic, report the
returned reasons and stop. A failed page makes selection inconclusive.
An explicitly selected closed epic needs a user decision before reopening.

Read all pages of `list_issues` with the project, epic key and `limit: 200`, with no status
filter. Follow `has_more` and `next_cursor` through `cursor`. Inspect full
issues as needed, including completed results, reviews and blockers. Announce
the selected epic and the completion condition.

Create one goal through the harness's goal facility if available. Its objective
includes the epic's acceptance criteria, appropriate checks, pushed commits,
actual merge and required issue acceptance. Reuse a matching active goal; never
replace an unrelated active goal silently. Set a budget only when the user
specified one. If no goal facility exists, disclose that limitation and keep an
explicit progress checklist; do not claim that a goal was created.

Use an existing suitable branch or a short-lived branch targeting the
repository's normal integration branch. Preserve unrelated work; isolate this
epic when necessary. Detect existing commits and pull or merge requests before
starting so a resumed run does not repeat delivered work. Epics can span
repositories: identify that early and limit work to authorized checkouts. Never
call the whole epic complete while work in another repository remains.

## Implement one issue at a time

Take the next issue with `take_next` with the project key and `epic`, preserving the
repository filter. Read `read_issue` with the issue key before editing. Claim only
work about to begin; do not take over someone else's claim. Maintain the claim
during long work with `claim_issue` on the same key; on claim loss, stop writing and
reconcile ownership.

Implement the acceptance criteria, run appropriate checks and preferably make
one focused commit per issue. Do not create empty commits or include unrelated
changes to satisfy that preference. Record validation and the commit in the
issue result or a non-blocking comment. Internal issue keys and content stay
out of public branch names, commits and request descriptions unless the user
explicitly wants them published.

When blocked on a human decision, use `ask_question` with the issue key and question. A comment
does not block selection. Do not answer your own question without the user's
decision. Continue other workable issues within the epic where possible. If
leaving unfinished work, record its state and release its claim with
`release_issue` with the issue key. Never release a claim owned by someone else.

Respect the project's definition of delivered. If implementation and validation
satisfy it, use `close_issue` with the key, `status: done` and a Markdown `result`. Where review is
required, this lands in `review` and requires a human; never impersonate one.
If delivery requires merge, do not mark a local commit done. Record progress
and use `review_issue` with the key and result for handoff until merge, or keep
the claim while actively working toward delivery. Review is not done and does
not unblock dependent issues. If this prevents further progress, merge a
completed slice and obtain required acceptance before continuing; explain why
the preferred single final push must give way to the project's delivery rule.

An `issue: null` reply from `take_next` means no issue is workable, not that the epic is finished.
Inspect the complete epic membership: open questions, review, claims, parked
issues, repo labels and external blockers can all explain an empty selection.
Do not remove blockers, broaden repository scope or cancel work to force
completion. Report a required human or external action when progress needs it.

## Publish and verify delivery

After the implementation is ready, run the required final checks, inspect the
staged diff and all commits to be pushed for secrets and private information,
and push only the authorized work. Create or update the matching pull or merge
request against the correct remote and target, describing final behavior and
validation without exposing internal planning.

Follow CI, resolve failures caused by this change and address actionable review
feedback within scope. Wait for required approvals without bypassing them.
Merge with the repository's supported method when permitted. If auto-merge is
used, continue until the host reports the request actually merged. Confirm the
merge commit is reachable from the target branch. Do not report merely pushed,
request opened or auto-merge enabled as completion. If credentials, required
approvals or an external failure prevent delivery, preserve the work and state
the exact remaining action; do not retry a denied operation indefinitely.

After merge, reconcile issue results and close delivered issues according to
the project rules. Refresh the epic and verify every intended acceptance
criterion, including any issues added during the run. Respect canceled scope
as an explicit decision, never as proof it was implemented. Only close the epic
with `close_epic` with the epic key once all required work is delivered and accepted; do
not use cancellation or parking to hide unfinished work.

Complete the goal only when that completion condition holds. Report the request
URL, merge commit, validation and final epic state, or the specific outstanding
work. Do not publish a release or deploy unless separately requested.
