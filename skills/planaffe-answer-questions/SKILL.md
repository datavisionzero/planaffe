---
name: planaffe-answer-questions
description: Walk the user through all open planaffe questions in the current project, one issue at a time, with recommended answer options, and record the user's decisions. Does not implement issues or answer on the user's behalf without their decision.
---

# Answer questions together

Help the user clear open questions across all epics and issues of the current
project. The user makes each decision; the agent prepares the options and
records the answer. Invocation authorizes recording the decisions the user
actually provides, not choosing answers for them.

## Build the round

Call `read_me` on the connected planaffe server and check that `kind` is
`agent`. Use the project named by the user or the `project` entry in the
checkout's root `.planaffe` file. Ask for the project key if neither supplies
it. Call `read_project` with that key and read its instructions. Pass the
project explicitly to scoped tools (`project` or `key` as advertised by
`tools/list`). A missing project must never widen a query.

Call `list_questions` with the project, `open: true` and `limit: 200`. Follow
`next_cursor` with `cursor` until the oldest-first queue is complete before
writing any answers. Include every epic and repository in the project.
Cross-project rounds require an explicit request and a resolved project list.

Group by issue in order of its oldest open question and keep the question IDs.
If the queue is empty, say so and finish. Tell the user how many issues and
questions the round covers. New questions discovered on a final refresh can
extend the round; skipped IDs stay skipped for this invocation.

## Discuss one issue at a time

Read `read_issue` with the issue key for the full assignment, project instructions,
epic context and blocker results. Read relevant code or documents when they
help establish the options. Refresh `list_questions` with the project, issue key and `open: true`
with pagination before presenting its open questions.

For each decision:

1. Name the issue and explain the question and why it blocks progress in a few
   sentences. Separate established facts from assumptions.
2. Offer two or three meaningful options when alternatives exist. Put the
   recommended option first and explain the practical tradeoffs. Do not invent
   options for a question that needs a specific fact; ask for that fact instead.
3. Let the user select an option, give a free-form answer, skip or stop. Use the
   harness's interactive question tool when available, otherwise ordinary chat.
   Wait for an actual answer: a default selection, timeout or silence is not one.
4. If the response leaves a material ambiguity, ask a focused follow-up. If it
   is unambiguous, record it without asking the user to confirm it again.

A skipped question remains open; continue with the next one without repeatedly
presenting it. On stop, leave the rest open and summarize progress. If one user
response covers multiple question IDs, record it for each only when its
applicability is explicit. Do not extend a decision beyond the stated scope.

## Record and continue

Recheck that the question is still open immediately before writing. If someone
else answered it, report that and move on; do not overwrite their answer. Preserve the user's conditions and reasons in a self-contained answer.
Call `answer_question` with the question UUID in `id`, the user's text in
`answer`, and an `idempotency_key` reused on any retry. Do not
save an option letter, your recommendation alone or a claim that the user said
something they did not say. Keep the answer in the project's language. The
agent identity remains the author; mention that it records the user's decision
where useful without copying personal information unnecessarily.

Check the tool result. On a conflict or uncertain response, reread the
questions before retrying. Call `read_question` with the question UUID to verify the saved answer,
then briefly acknowledge it and proceed. A failed write is not an answered question.

Answering can make an issue workable for other agents immediately, but it does
not necessarily remove all blockers. This skill does not claim, implement,
close, review, change readiness or rewrite issues. If the user requests a
description change as well, apply only that requested change using the current
version guard. Do not create commits or publish internal questions.

Finish with counts of answered, skipped, externally answered and still-open
questions, and identify any failed saves. A later invocation reads the current
server state rather than replaying an old queue.
