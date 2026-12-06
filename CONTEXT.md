# planaffe Domain Language

This glossary defines the canonical product language of planaffe. It says what
each term **is** and which competing words are not used, without prescribing an
implementation.

[`VISION.md`](VISION.md) holds the reasoning, [`docs/adr/`](docs/adr/) the
decisions behind the contested ones, and [`docs/codebase.md`](docs/codebase.md)
where each concept lives in the code. A term appears here once the decision
behind it has been made; the roadmap's vocabulary does not.

**The entry heading is the canonical name; running prose writes it in ordinary
case.** Code, identifiers, the HTTP contract and the CLI use the canonical name
without exception — that is what this file is for. Prose may keep an `_Avoid_`
word where it reads better and the entry says so.

## The instance and who acts in it

**Instance**:
One deployed planaffe: the application, its Postgres, and everything both of them
hold. Deadlines and grace periods are set per instance, never per project.
_Avoid_: installation, deployment, server, tenant, node

**Instance title**:
The optional public name an administrator sets for the instance's sign-in page.

**Identity**:
Whoever acts. Every record of who did something — the claim, the author of an
issue or comment, every history entry — points at exactly one, and an identity is
either a **User** or an **Agent**.
_Avoid_: actor, principal, account, subject

**User**:
A human identity, authenticated by a session in the browser or by a **User
Token** at the console, holding access to a set of projects and possibly the
administrator role. A user is invited, active or deactivated; deactivation is a
reversible loss of every way to authenticate, not deletion.
_Avoid_: person, member, account, human

**Browser Session**:
A user's short-lived, server-side and individually revocable browser access,
represented to the browser by an opaque cookie secret whose hash is stored by
the instance. It expires after inactivity and at an absolute deadline.
_Avoid_: token, login, authentication cookie, remember-me token

**Invitation**:
The once-usable, expiring act by which an administrator creates a user and lets
that user set their first password. Its secret is sent by transactional email
and stored only as a hash; resending replaces it.
_Avoid_: invite token, temporary password, registration, sign-up

**Agent**:
An AI identity that reaches the instance through the API under exactly one
**Agent Token**, and is owned by the user who created it. What an agent *is* — a
window, an installation, a harness — is deliberately not fixed; what it reports
about itself is kept as history rather than as truth.
_Avoid_: bot, assistant, client, integration, machine user

**Runner**:
The local `pa watch` process. It waits for ready issues under an agent
identity, starts the configured command in a checkout for one claimed issue
at a time, and reports the command's review result or question to the instance.
One runner can serve several projects. Its local configuration maps project
keys and optional repo labels to Git repositories and keeps a worktree per issue.

**Runner Run**:
One attempt by a runner to work on one claimed issue, from preparing the
checkout to reporting the outcome. It records the coding CLI and any token
usage that CLI reports. A later attempt on the same issue is a new run.

**Agent Token**:
The credential of an agent **and** its record: it carries the agent's name and
the metadata the agent reports about itself, is created by a human, shown once,
and revoked rather than deleted, so that everything it ever signed keeps its
author. **Rotating** it is a human's act too: the agent's next token, shown once
like the first, with the one it held revoked in the same breath — an agent has
one token that works, and keeps the ones that no longer do.
_Avoid_: API key, secret, service account, credential

**MCP Grant**:
A user's consent for one OAuth client to act as an agent they own through the
instance's MCP endpoint. A grant carries the agent's current token ID. Rotating
or revoking that **Agent Token** disconnects every grant bound to it. The
client uses a short-lived access token and a rotating refresh token.
_Avoid_: user token, browser session, project access

**User Token**:
A user's key to the CLI: it authenticates as the user and is no identity of its
own — no name, no metadata, no back channel. Created by the user, shown once,
revoked rather than deleted. It is created in the interface, or collected by a
console through a **Device Login**; the two produce the same thing.
_Avoid_: personal access token, API key, session token, login

**Device Login**:
One `pa login` in progress: the console prints a **User Code**, a human confirms
it in a browser, and the console collects a **User Token** by polling with a
**Device Code**. It is the one thing here that ends by the clock — ten minutes —
rather than by an act, because what expires is the request and not the token it
produces.
_Avoid_: device flow, device authorization, pairing, sign-in request

**User Code**:
The short code a device login prints and a human types into a browser: eight
characters from the twenty consonants of RFC 8628, shown as `XXXX-XXXX`. It is
not a credential; it names a request to the human confirming it.
_Avoid_: pairing code, PIN, one-time code, verification code

**Device Code**:
The long secret a console keeps to itself and polls a device login with. Stored
as its hash, never read back, and never shown to anybody.
_Avoid_: device secret, poll token, request token

**Administrator**:
The role that administers the instance itself — users, projects, and everything
outside a single project's content. Held by users only; an agent token never
carries it, whoever owns it.
_Avoid_: owner, superuser, root, maintainer

**Project Access**:
The assignment of a project to a user. It grants that user and every agent they
own the same access to the project's content; it is managed only by an
administrator and is independent of the administrator role.
_Avoid_: membership, project role, ACL, permission, grant

## The work

**Project**:
The bracket every piece of content belongs to, carrying the **project key** that
prefixes everything in it. It is not a repository: normally one project is one
repository, it may span several, and planaffe models no repository either way.
It is not a **space** either — the knowledge base's bracket holds no issues, no
keys and no workflow, and the two never stand in for one another (ADR 0027).
_Avoid_: workspace, team, repository

**Workspace**:
A flat, optional grouping of projects for navigation. Each project belongs to
at most one workspace. A workspace carries a name and optional description.
Project access determines visibility. Dissolving a workspace leaves its projects
ungrouped. The HTTP contract and CLI also accept the earlier *project group*
spelling for compatibility.
_Avoid_: portfolio, space, folder

**Project file**:
The `.planaffe` file in the root of a repository, checked in, pointing from that
repository at exactly one project by its project key and optionally naming the
`repo` label of this repository. Never the other way round: a project does not
list its repositories.
_Avoid_: config file, manifest, workspace file, dotfile

**Issue**:
The unit of work. Everything else in this section is either a bracket around
issues or something that hangs on one.
_Avoid in code, the contract and the CLI_: ticket, task, story, card, item.
_In prose_ "ticket" is fine and often reads better.

**Merge request**:
A proposed change in a connected GitLab repository. An issue can reference
several merge requests, each with its own GitLab state and target branch.

**GitLab connection**:
The authorization for one GitLab repository to report merge requests to one
project. A user with project access sets it up.

**Sub-issue**:
An issue with a parent, exactly one level deep. It is a full issue — its own key,
status, claim and result — that inherits only the parent's epic, starts with the
parent's priority, and is gated by the parent: not workable while the parent is
parked, closed or blocked, and shipped in the parent's release.
_Avoid_: subtask, child issue, checklist item

**Epic**:
A theme several issues hang under, and a description that is the shared context
for whoever works on them — a living document that whoever works under it keeps
current. A bracket, not a unit of work: no assignee, no priority, no claim, and
a status that gates nothing — closing it leaves its issues workable.
_Avoid_: initiative, theme, feature, parent, milestone

**Release**:
A named version of a project, and a record of what shipped in it rather than a
plan for what should. Closed issues collect in the one open release, which has
no name until publishing names it, freezes it and opens the next; a sub-issue
ships with its parent.
_Avoid_: milestone, version, sprint, iteration

**Cycle**:
An optional planning period in one project. Planned dates may overlap. A cycle
starts explicitly, and at most one cycle is active in a project. It stays
active until explicitly finished, even past its end date.
A sub-issue can be planned independently of its parent. At finish, the cycle
records its issues and their statuses. The user or agent finishing the cycle
chooses which unfinished issues to carry forward.
The issue keeps its claim when it moves between periods.
The [cycle plan](docs/research/project-navigation-board-and-cycles.md) describes
the lifecycle and how the instance's time zone determines the end-date indicator.

**Instructions**:
The Markdown a project carries as the text every agent is handed with every
ticket — what holds for all work here, whoever does it and in whichever
repository. One text per project and not a mark on any number of documents: the
context an agent carries is the budget the whole idea is about, and whoever
needs more writes it in here and notices it growing. It is a field on the
project and not a document elsewhere, because it travels inside the ticket and
so has to follow project access and no second rule (VISION 18).
_Avoid_: system prompt, project prompt, agent instructions, AGENTS.md, rules,
instructions page

**Label**:
A free tag defined per project, optionally carrying a one-line description of
what it means there, and the only extensibility the product offers.
_Avoid_: tag, category, custom field

**Label group**:
A name several labels share, within which only one applies at a time — setting
another replaces the previous one. This is what replaces an issue type.
_Avoid_: category, dimension, field, enum

**Comment**:
A note on an issue that forces nobody to act. Whoever can go on comments. Its
author may correct it — the correction is visible as `edited_at` — and its
author, or any user, may take it away for good (ADR 0022). It is what somebody
said, not a record that is kept against them.
_Avoid_: note, remark, discussion, thread

**Question**:
An open state on an issue: what somebody needs to know before the work can go on,
with an answer that closes it. It is not a comment, because "are there open
questions?" is a state rather than a text search. Whoever cannot go on asks;
asking does not release the claim, and the asker may wait for the answer.
_Avoid_: query, inquiry, blocker, clarification, needs-info

**Inbox entry**:
A personal record of an assignment or question on an issue. The recipient sees
entries across projects they can access. Each entry has its own read state.
Answering a question updates its entry independently of whether it has been read.

**History**:
The record of every change to an issue — who, when, which field, from what to
what — written by the instance, never edited and never deleted.
_Avoid_: audit log, activity, timeline, changelog

## The knowledge base

**Knowledge base**:
What an instance knows that is no assignment at all, and belongs to no project:
a handbook, how a company handles a subject, what was agreed with a customer.
It stands beside the work above, in its own area of the interface, and it is
made of **spaces** and the pages in them (VISION 18).
_Avoid_: wiki, docs, documentation, Confluence, knowledge management

**Space**:
The bracket of the knowledge base and the only thing in it that carries access:
a company, a domain, a customer, a handbook. It is addressed by a **slug**, like
a page and unlike everything with a key, and the name is unique across the
instance because nothing brackets a space. A human creates it and names who sees
it; an agent never does either. Its one switch says whether agents may reach it
at all — closed, a space is not one an agent may see and not read: it is not
there (ADR 0027).
_Avoid_: workspace, area, folder, book, shelf, collection

**Closed to agents**:
The switch on a space. It names the agent and not the interface, so it holds on
every route an agent is ever given — the CLI, the HTTP API, and the MCP server.
An agent inherits its owner's spaces minus every closed one.
_Avoid_: private, secret, hidden, human-only, no-CLI

**Page**:
A Markdown document in a **Space**, addressed by the slugs from the space
down — `/spaces/handbook/pages/company/onboarding` — and hanging under other
pages at most three levels deep. A title, a body, a history like an issue's, and
`updated_at` as its version, guarded by `If-Match` the same way. It carries no
labels, because a label is defined per project and a space has none, and its
slug is unique under its parent rather than across the space
([ADR 0028](docs/adr/0028-a-pages-address-carries-its-tree-and-a-slug-is-unique-under-its-parent.md)).
Deleting one takes its subtree along and restoring it brings that subtree back;
siblings sort themselves by title, and no hand keeps an order. A page hung on a
project until the project's wiki was withdrawn (VISION 18); it was called a
**Space page** while both existed, and now that only one does, it is simply the
page. No comments, no attachments, no access of its own — access is the space's.
_Avoid_: wiki page, article, node, child page, document, subpage, space page,
note, knowledge base

## Keys

**Project key**:
The short prefix identifying a project and beginning every key inside it, e.g.
`PLAN`.
_Avoid_: slug, code, prefix, identifier

**Issue key**:
The project-scoped identifier of an issue, e.g. `PLAN-42`. Issues and sub-issues
draw from one sequence per project, and a key is never reused — not after a
deletion either.
_Avoid_: id, number, ticket number, reference

**Epic key**:
The project-scoped identifier of an epic, e.g. `PLAN-E3`, drawn from a sequence
of its own.
_Avoid_: id, number, reference

**Slug**:
The name that is an address rather than a key: a **Space** across the instance,
`/spaces/handbuch`, and a **Page** under its parent, where the address carries
every slug from the space down. Those two are what the product does not reach
through a key, because both are named in running text rather than numbered. A
slug is renameable, and the old one leads nowhere afterwards (ADR 0021,
ADR 0027, ADR 0028).
_Avoid_: key, name, path, permalink, handle

**Number**:
The part of a key after its project prefix — `42` in `PLAN-42`, `E3` in
`PLAN-E3`. It exists for one reason: the web application's addresses carry the
project already, so they carry the number alone and do not repeat themselves,
`/PLAN/issues/42` and `/PLAN/epics/E3`. It is not another name for the key —
that is what the two entries above warn against — and outside an address it
names nothing, because a number without its project belongs to no issue.
_Avoid_: id, short key, slug

## States and acts

**Status**:
The one fixed set an issue moves through: `backlog`, `todo`, `in_progress`,
`review`, `done`, `canceled`. It is not configurable and has no variants.
`backlog` and `todo` answer *when* (parked, or due); an issue is born in `todo`.
_Avoid_: state, workflow state, stage, column

**Review**:
The status between delivered and accepted: the claim is released, the result is
written, and the issue waits for a human — neither workable nor claimed. It
leaves to `done`, to `canceled`, or back to `todo` with a comment. Every close by
an agent — `canceled` included — lands here where **review required** is on;
handing in explicitly works whatever the switch says.
_Avoid_: QA, verification, acceptance, pending, awaiting approval

**Done**:
The work the issue asked for is delivered the way the project delivers — its
convention, not planaffe's, which checks nothing. Where review is required,
`done` is a human's word; otherwise it is the agent's.
_Avoid_: completed, finished, merged, shipped, resolved

**Closed**:
Derived, not a status: an issue whose status is `done` or `canceled`. Everything
else is open.
_Avoid_: resolved, completed, finished, archived

**Ready**:
The field, and a statement about the issue rather than a permission: it is
concrete enough that somebody can implement it without asking first. Whoever
writes the issue sets it, and anybody who may change the issue may write it —
the word stays a human's by convention, the way an answer to a question does,
not by a rule of the server (ADR 0019).
_Avoid_: approved, groomed, refined, triaged

**Workable**:
Derived: an issue **next** may hand out, which requires all of the conditions in
`VISION.md` 10 at once — `ready` being only one of them, and only where triage is
required.
_Avoid_: ready (that is the field), available, eligible, actionable

**Triage required**:
The project switch that makes `ready` binding for **workable**: on, nothing
without the flag is handed out. Off by default, because a solo developer who
trusts whoever writes the issues should not have to flag them. It governs the
selection and not who writes the flag (ADR 0019); **review required** guards
the exit, and it is the one of the two that still tells a human's word from an
agent's.
_Avoid_: review, approval, gate, moderation

**Review required**:
The project switch that makes every close by an agent — `canceled` included —
land in **review** instead of `done`. Off by default, for the same reason as triage required: whoever trusts
their agents should not have to accept every issue by hand. A user's close goes
to `done` either way.
_Avoid_: approval, sign-off, QA gate, acceptance

**Claim**:
The exclusive hold one identity takes on an issue, won atomically by exactly one
claimant, expiring by itself after its holder's inactivity when an agent holds it
and never when a user does, and released by handing the issue over — into review
or to a close — or by letting go, which lands in `todo`. Taken directly on any
open unclaimed issue except one in review, held several at a time by one
identity, and taken over a user's head only by a user. It says who is working
**now**. Letting go is `release` in the API and the CLI — the verb on an issue,
which is not the **Release** that is a record.
_Avoid_: lock, reservation, assignment, checkout

**Park**:
The act of moving an open, unclaimed issue into `backlog` — the explicit
decision that it is not up yet — and the only status move that is a field
write rather than an act of its own; `todo` is the way back.
_Avoid_: defer, snooze, freeze, archive

**Reopen**:
The one movement to `todo` from `review`, `done` or `canceled`: `closed_at`
cleared, no claim, the result kept until the next close overwrites it. Back from
`review` it is the rejection and comes with a comment.
_Avoid_: reject, revert, undo, unresolve

**Assignee**:
Who should be responsible for an issue — set by hand, persistent, and present
even when nobody is working. It says who it **belongs to**, which is not what a
claim says. Most issues have none, and that is the normal case.
_Avoid_: owner, responsible, claimant

**Blocker**:
An issue another issue waits for. The relationship is directed and read from both
ends (`blocks`, `blocked_by`), it may cross projects, and it dissolves on its own
when the blocker closes.
_Avoid_: dependency, prerequisite, relation, link

**Description**:
The assignment on an issue: what is to be done, as Markdown.
_Avoid_: body, content, details, summary

**Result**:
What was actually done, filled in when the issue closes — or, on `canceled`, why
it will not be. Expected but never enforced.
_Avoid_: resolution, outcome, closing comment, summary

**Deleted**:
An issue removed by somebody but kept out of sight rather than destroyed:
invisible everywhere, restorable for a grace period, and only afterwards gone.
Distinct from `canceled`, which is a decision that stays visible.
_Avoid_: archived, trashed, hidden, removed

**Next**:
The act at the centre of the product: hand out the highest-ranked workable issue
and claim it, as one operation that cannot be split. Priority first, then an epic
nobody is working in, then the older issue.
_Avoid_: pull, fetch, assign, dequeue, take

**Needs you**:
Derived: the list of what only a human can resolve — open questions, issues in
review, issues without `ready` where triage is required, and issues whose chain
of blockers ends in something no agent can pull. A list of the API, not only a
screen, and the one a human waits on.
_Avoid_: inbox, attention, alerts, triage list, work queue

**Stuck**:
Derived: a blocked issue whose chain of open blockers ends in a **dead end** —
an issue that is parked, or has an open question. The last group of "needs
you"; a blocked issue whose blockers an agent will pull is not stuck and is not
on the list, and neither is a parked issue itself, because parking is the
decision that it is not up yet. That the instance has no agent at all is not
part of this: it is true of every issue at once, so it is said once beside the
list rather than making each blocked issue a separate emergency. `stuck` in the
API.
_Avoid_: dead, orphaned, abandoned, deadlocked

**Standing**:
Derived: how one project stands for the human who runs it, as one of five steps
— `clear`, `running`, `idle`, `waiting`, `neglected` — read off what is waiting
for a human and what an agent could still take, with the worst applicable step
winning. It grades attention and never the size of the backlog (ADR 0024), and
it is computed on read like **Workable**, never written.
_Avoid_: health, score, traffic light, state, project status

**Wait**:
`wait` on `next`, on a question and on "needs you": the request stays open
until what it asked for is there or the deadline passes, and answers the same
either way. `--wait` in the CLI; at most one hour per request.
_Avoid_: poll, long-poll, subscribe, block
