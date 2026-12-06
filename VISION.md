# Product Vision

> **Status:** The hierarchy (7.), the field set (8.) and the workflow (9.) are settled after research — evidence in [`docs/research/hierarchy-and-fields.md`](docs/research/hierarchy-and-fields.md); the workflow gained `review` afterwards ([ADR 0014](docs/adr/0014-review-is-a-status-and-a-project-switch.md)), and identity gained the user token ([ADR 0015](docs/adr/0015-a-token-is-an-agent-or-a-users-key-and-an-agent-is-never-an-administrator.md)). How an agent learns that it is its turn (15.9) is settled after research — evidence in [`docs/research/waking-agents-and-triggers.md`](docs/research/waking-agents-and-triggers.md). What is still open is in section 17.

## 1. Elevator Pitch

A lean, self-hosted issue tracker for software development in the agentic age.
Open source (MIT), started in minutes with `docker compose up`, usable through a fast web interface for humans **and** a remote MCP connection for AI agents, with a CLI for terminal users and scripts.

We are deliberately **not** building a do-everything machine, but an **opinionated** product: few, well-chosen fields, one simple workflow, no configuration orgy. Whoever uses it adapts to the product — and gets something in return that is understood in five minutes, by human and agent alike.

## 2. Problem

Existing issue trackers are built for a world in which humans write, plan, move and work off tickets:

- **Too hard to host.** Self-hosting often means a dozen containers, a message broker, object storage, a search index and the operational knowledge to run all of it.
- **Too much ceremony.** Status transitions with mandatory-field dialogs, sprint planning, story points, workflow designers, custom fields — overhead that creates no value whatsoever for a solo developer working with agents.
- **Not built for agents.** APIs exist, but they are an afterthought: no CLI that was thought through, no clear semantics for an agent taking a ticket exclusively, no concept of "this ticket is ready for an agent".
- **Too broad.** Helpdesk, product management, roadmapping, portfolio levels — a feature surface a two-person development team never touches but has to click past every day.
- **Slow where it now counts: through the agent.** Every one of them has an API, and an MCP server in front of it makes that API reachable for an agent. What neither fixes is the shape underneath: a ticket is written in several calls, against a generic schema with a hundred fields, in a markup of the tracker's own — and every answer comes back into the agent's context in full.

### 2.1 Why not GitHub Issues, GitLab, or Markdown in the repository?

These three do not meet the criticism above: `gh` is free, mature and already installed for our target group, GitLab can be self-hosted, and Markdown tickets in the repository do not even need a server. The answer comes in four parts:

**One place for tickets across all projects, wherever the code lives.** The real starting point is scattered: one public repository on GitHub, two private ones on GitLab, the next one somewhere else. Whoever tracks tickets at the git host switches issue tracker with every project, sets up labels and conventions from scratch each time — and has to explain to every `AGENTS.md` all over again how tickets work *here*. No host can provide that bracket; it only knows its own repositories. The same goes for blockers that cross repository boundaries: a repository is not a project.

**What is self-hosted and MIT-licensed stays free.** No plan change pushes a feature behind a paywall, no head count makes the instance read-only. That is not a theoretical risk: on GitLab, epics are Premium — even self-hosted — a private namespace on GitLab.com becomes read-only from the sixth user, and newly created free accounts are limited to three top-level groups. Exactly the order of magnitude our target group works in. And whoever keeps their issue tracker at the host loses it when they move: the host has become interchangeable, the issues do not travel.

**In a public repository, every issue is public.** Half-finished ideas, security topics, abandoned rewrites, roadmap fragments that are read as promises the moment they appear — plus AI-written tickets, which get long (6.2) and are meant to be a working level, not a shop window. The usual workaround is a second, private repository just for issues. That is precisely the one a dedicated issue tracker makes unnecessary.

**The agent cycle cannot be built anywhere else.** An assignee is not an atomic take-over: two agents can assign themselves the same issue, nobody wins exactly once, and nothing expires when a run crashes. "Ready for an agent" exists only as a re-created label, a question back only as one comment among many. `gh issue list` cannot do "give me the next ready issue and claim it" (11.). With Markdown in the repository, the atomic claim is missing entirely — two agents in two worktrees see the same state — and every status change becomes a commit that produces a conflict on the next parallel run, in files nobody wants to merge. On top of that, two things that only become apparent in daily operation: a token an agent uses to drive `gh issue` can almost always push and create releases as well; a planaffe token can create tickets. And GitHub caps write access (80 per minute, 500 per hour) — a Postgres instance on your own network does not.

**What it costs us.** The automatic link to the code is lost: "Fixes #12" closes the issue on GitHub; here, the ticket ID in the branch name and the commit subject is a convention until there is a forge integration. External contributors have no account with us. And one more container runs.

**So we do not replace GitHub Issues, we work next to it:** GitHub Issues stays the public intake, planaffe is the internal working level where things are broken down, claimed and worked off. Where GitHub Issues is enough, use it.

### 2.2 An API is not the same as being fast

The bullet above is the one that only shows itself in use, so it gets its own paragraph.

**An MCP server in front of a big tracker makes it reachable, not fast.** It translates; it does not remove a single round trip. Creating one ticket there is a handful of calls — create it, then set what the create call would not take, then link it to its parent and its blockers — each against a schema built for every industry that tracker serves, and each answering with a payload written for a UI rather than for a reader. The description goes in as that product's own markup, so the agent translates what it just wrote. Nothing in that chain is broken. It is simply expensive, and it is expensive per ticket.

**Context is the resource this costs.** An agent has one hard budget (6.1), and a generic API spends it on envelopes: field catalogues, permission blocks, rendered variants of a text the agent already had. Break an assignment into seven tickets that way and a noticeable share of a run is gone before the first line of code is written.

**What we hold against it is the shape, not the server.** One command creates a ticket with its epic, its labels and its blockers; the description arrives as Markdown on stdin, because Markdown is what it was already; the answer is the two lines somebody actually reads (6.1). The difference is not a few hundred milliseconds of response time — it is whether a human can go through a dozen items in one conversation without the conversation becoming a queue.

That is the promise the CLI carries for the whole product: **the unit of measure is not the server's latency, it is what one ticket costs in round trips and context.** Whoever tries the same conversation against a tracker that was built for humans clicking feels the difference immediately, and it is the reason agent-first (4.) is the first principle and not the last.

## 3. Target Group

**Primarily:** solo developers and small teams (1–5 people) who want to host their tools themselves and get most of their implementation work done with AI agents.

**Characteristics:** at home on the console. Whoever uses `git`, `gh`/`glab` and Claude Code or comparable agents daily should feel at home here immediately.

**Not the target group (in the MVP):** non-technical stakeholders, support and helpdesk operations, enterprise portfolio management, compliance-driven organisations with granular permission models.

## 4. Guiding Principles

1. **Agent-first.** The AI agent is a first-class user, not a second-class API consumer. Agents can complete every workflow their identity permits over MCP. The CLI serves terminal users and scripts.
2. **Easy to host.** Postgres plus the app. Two production containers, one `docker-compose.yml`; SMTP is an optional operator-provided capability, not another planaffe service. No object storage, queue or separate search index in the MVP.
3. **Opinionated instead of configurable.** One field set, one workflow core. We deliberately refuse custom fields and workflow designers. Flexibility comes from labels, not from schema configuration.
4. **Frictionless transitions.** A status change is one command or one click. Never an intermediate dialog with mandatory fields.
5. **Structure only where it works.** Whatever the system itself has to evaluate — filter, count, react to — gets a field of its own. Whatever is only read stays Markdown. A field nobody needs stays in the schema forever; a heading nobody needs is deleted from the template.
6. **Text only.** Issue content is Markdown in the database. No uploads, no images, no user-generated content outside Postgres — in the MVP.
7. **Fast.** The interface puts the essentials at the centre: the issue and the list of open issues. Keyboard-operable, without a loading-spinner performance.
8. **MIT licence.** Fully open source, with no open-core restrictions in the core.

## 5. Non-Goals (Deliberate Boundaries)

- No helpdesk or ticketing for end customers.
- No fully-fledged project management: no roadmap as an object of its own, no OKRs, no portfolio levels. Non-technical people are welcome to read along in the tracker and in its pages (7.) — building the product *for* them is what we do not do.
- No sprint or capacity planning in the MVP — the work is done by agents, not by humans in two-week rhythms.
- No custom fields, no configurable workflow engines, no automation rules in the MVP.
- No native mobile app. The web app is responsive and works well on a phone — nothing more.
- No time tracking, no billing, no reports or BI.
- No git hosting. We may integrate with GitHub/GitLab later, but we do not replace them.
- No document management in the knowledge base (18.): Markdown pages in a shallow tree, not attachments, approvals, macros, WYSIWYG or a review workflow for texts.

## 6. Product Components

### 6.1 Agent interface and CLI

MCP is the primary agent interface. An HTTPS URL connects an agent to the tools and workflows the instance ships. The CLI exposes the working cycle to terminal users and automation. Both use the same application operations.

- Create, read, change, comment on, close and delete issues — one at a time or several related ones in one go.
- Search and filter issues (status, label, assignee, epic, project, full text).
- Create and read epics, assign issues, query progress.
- Create releases, publish them, print their content as Markdown.
- **Claim** issues and release them again.
- Ask questions, retrieve open questions, answer them.
- Output either human-readable or machine-readable (JSON), so that agents can parse deterministically.
- Authentication via token, usable across projects, with a clearly set "current project". A token is either an **agent** or a **user's key** (12.): an agent works under its own identity, a human at the console works as themselves — with a claim that does not expire and a close that is a human's word.
- **A human signs in; an agent is handed its token.** `pa login` runs the device-code flow — the CLI prints a short code, a person confirms it in a browser on any machine — and keeps what it collects in the operating system's keychain. What it collects is an ordinary user token, delivered without going through a clipboard. An agent's token still arrives in the environment, which keeps precedence, so a login on the machine can never re-identify a run; and a human no longer has to leave their own key in a shell profile that every agent started there inherits ([ADR 0025](docs/adr/0025-the-console-signs-in-through-a-browser-and-keeps-a-user-token.md)).
- Description texts are passed as Markdown via stdin or a file — no forced editor, agent-friendly.

The goal: an agent can carry out its entire working cycle without ever touching the UI — find a suitable issue, claim it, work on it, document the result, close it.

**Cleaning up is not a feature, it is a question of the interface.** A backlog that agents fill grows faster and contains more duplicates and stale entries than one humans type. The answer to that is not a maintenance tool in the product but a CLI good enough that an agent does the maintenance itself: search and filter what the system knows, and change, re-hang or close what it found in one go. Whoever wants duplicates found sends an agent — not us a feature request (guiding principle 3).

Which is why **deleting is a verb an agent has**, and why it is a soft delete: `canceled` is a decision that stays visible, while an issue that should never have existed should go. It is restorable for a week, so handing the verb to the party that generates the noise costs nothing when it goes wrong ([ADR 0013](docs/adr/0013-deleting-is-a-soft-delete-with-a-floor-and-identities-are-never-deleted.md)).

**Shape:** `planaffe <object> <verb>`, like `gh` and `glab` — `planaffe issue list`, `issue view PLAN-42`, `issue claim PLAN-42`, `epic view PLAN-E3`. Short alias `pa`.

```
pa next --claim                # take the next workable issue and claim it
pa next --claim --wait 60      # the same, waiting up to 60 s for supply
pa next --claim --ready        # only flagged issues, even where triage is not required
pa issue view PLAN-42 --json   # the complete issue as JSON, including the epic description
pa issue ask PLAN-42 "Which…"  # ask a question; the ticket waits for an answer
pa issue ask PLAN-42 "Which…" --wait 600  # the same, and wait for the answer
pa issue close PLAN-42 --result-file - # done, result as Markdown, claim released
pa needs-you --wait 3600       # block until something needs a human
```

Commitments that matter to agents:

- **`--json` prints the complete object** wherever it prints one object: `issue view` is every field, no guessing field names, no second call. **Lists are the exception** — they return a slim issue without the Markdown bodies, and they are paginated. Four hundred AI-written tickets in full are not an answer an agent can afford to receive, and context budget is the one hard resource in this target group ([ADR 0012](docs/adr/0012-a-list-returns-a-slim-issue-and-only-a-single-issue-is-complete.md)).
- **Errors go to stderr, data to stdout.** Always, in the error case too.
- **Speaking exit codes.** A lost claim is a different code than a network error — an agent has to be able to tell whether to try again.
- **Configuration through environment variables** (`PLANAFFE_URL`, `PLANAFFE_TOKEN`) plus an optional `.planaffe` file in the repository that fixes the project — and, where one project spans several repositories, the label that marks this repository's tickets (13.). Whoever is in the repository never has to name the project.
- **Never interactive when stdin is not a terminal.** No editor, no prompt, no pager — an agent must never hang.
- **`--wait` instead of polling.** `pa next --wait <seconds>` blocks until a matching ticket is there or the deadline passes, and then returns exactly what it returns without it. That turns a loop with `sleep` into one line without idle time — and later, the same line into the wake-up mechanism from 15.9. The same flag sits on the two other places where somebody waits for somebody else: `pa issue ask --wait` holds the claim and waits for the answer (10.), and `pa needs-you --wait` waits, for a human, until something needs one (10.). One mechanism, three doors.
- **`--ready` is a filter, not the switch.** `next` hands out only workable issues, and where triage is required, `ready` is one of the conditions (10.). Where it is not, `--ready` narrows the selection to flagged issues anyway — for a run that should only touch what somebody has looked at.

### 6.2 Web interface (for humans)

- **Issue list** as the central view: dense, fast, filterable, keyboard-operable.
- **Issue detail** with Markdown rendering at the centre — content before metadata.
- **Epic view:** description at the top, the issues belonging to it with their progress below. The issue list can be grouped by epic.
- **Release view:** what is in the open release, what was in the previous ones — as a list that can be copied out as a changelog.
- **Fast project switching** (switcher, keyboard shortcut) — multi-project is not a special case but the normal one.
- Visible at a glance what an agent is doing right now: who claimed what, and since when.
- Works well on a phone (read, triage, change status, comment).
- Inspiration for the interaction model: Linear (speed, keyboard-first, density) — without copying its feature surface.

Ready for agents opens on the next issue, with ready work grouped by epic or
in dispatch order. Board opens directly from the project navigation.
In progress and All issues are presets over one virtualized,
cursor-paginated list. Its search, status, priority, label, epic, assignee,
claim, author, blocker, `ready`, sort and order filters live in the URL. Needs
you uses the same row through its own endpoint and names the reason. `j`/`k`,
`Enter`, `c`, `/` and `Escape` cover the frequent path; returning from a detail
restores the list. Desktop is dense, the phone uses two-line rows without
horizontal scrolling.

**The detail view answers one question first: what does this ticket want from me right now?**

Tickets written by AI get long. Whoever opens the interface usually does not do it to read all of it, but because something is stuck — and then what is stuck belongs at the top, not the beginning of a three-page text.

Concretely, as far as the data allows:

- **Open question:** the question sits at the very top with an answer field, the ticket description collapsed below it. Whoever can answer the question without the context does not have to read the rest.
- **Blocked:** the blocker sits at the top, with title and status. The only relevant information is what is being waited for.
- **In progress:** who is working on it and since when — visible before you scroll.
- **In review:** the `result` sits at the top, and `done`, `canceled` or back to `todo` with a comment is one action each.
- **Long descriptions** are collapsed after the first paragraphs, opened fully with one click.

Deliberately **no** summarisation logic, no heuristic guessing what is important. Only the re-ordering of what is already structured: labels, blockers, claims, comments. If the information lives in prose alone, we show the prose.

Every ordinary human action on one issue belongs here: create and edit, preview
Markdown, answer, review, comment, change status, set `ready`, claim and release,
change relationships, delete and restore. Bulk changes, export and waits remain
in the CLI. Epics and releases have their own list and detail screens; personal,
project and instance settings are separate areas. The complete screen, action
and permission matrices are fixed in
[`docs/human-interface.md`](docs/human-interface.md).

### 6.3 HTTP API

The CLI is a client of the public API. Everything the CLI can do, a directly connected agent or a script can do too.

## 7. Domain Model

Projects may optionally share a flat project group for navigation (ADR 0030).
Groups carry no access or workflow; dissolving one keeps its projects.

The structure is backed by research (see [`docs/research/hierarchy-and-fields.md`](docs/research/hierarchy-and-fields.md)) and deliberately flat:

```
Instance
├── Project           (key, e.g. PLAN → PLAN-42)
│   └── Epic          (optional — groups issues under one theme)
│       └── Issue     (the unit of work)
│           └── Sub-issue  (optional, exactly one level deep)
└── Space             (the knowledge base's bracket, with its own access — 18.)
    └── Page          (Markdown, nested at most three levels deep)
Comments              (on issues)
History               (on issues and pages, written by the system)
Questions             (on issues, open or answered)
Labels                (defined per project)
Releases              (per project, across epics)
Users                 (human or agent)
```

That is the same shape Jira (epic → story → subtask) and GitLab (epic → issue → task) have.

**Refinements:**

- Epic, parent and sub-issue stay within **one project**. That keeps ID allocation and permission checks trivial.
- **Relationships** (`blocks`) between issues, on the other hand, may cross projects. A blocker in a project the caller cannot read is still evaluated for workability — otherwise "ready" would be a lie — but shown without key, title and status: only as "blocked by a ticket in another project".
- Issue IDs are project-scoped short IDs (`PLAN-42`), quotable in branch names, commits and pull requests.
- **Sub-issues are full issues:** their own key from the same sequence (`PLAN-43`, not `PLAN-42.1`), their own status, their own claim, their own `result`. The only thing they inherit from the parent is the epic, and they cannot set a different one — a theme that applies to the parent applies to its parts. Priority is copied, not inherited: a sub-issue is born with its parent's priority as a starting value and goes its own way from there. Urgency is a property of the unit, and a breakdown should not lose it four times over.
- **The parent's gates apply to its parts.** A sub-issue is not workable while its parent is parked in `backlog`, closed, or waiting on an open blocker (condition 8 in 10.). Derived, not copied: the parent's blocker dissolves once, and the children follow. Without this rule, breaking a blocked ticket down would unblock it — `next` would hand out the parts of a whole that is still waiting.
- **The space is the second bracket, and the only one besides the project.** It carries the knowledge that belongs to no project, it carries access of its own, and nothing of the tracker reaches into it: no issue, no epic, no release, no key. Why it exists and what it costs is section 18.; the page below is where it came from.
- **A parent does not close itself** when its last child closes. It only becomes workable again (see 10.): usually some assembly, an acceptance step or at least a `result` remains to be written. Whoever does not need that closes it with one command. Closing a parent with open children goes through, with a warning that lists them — they are no longer workable from then on, visibly rather than silently.

### The Epic

An epic is a theme several issues hang under — "auth rewrite", "migration to Postgres 17". It comes up constantly when developing with agents: a feature is broken into several tickets, and something has to hold those tickets together.

The epic is deliberately thin — it is not a unit of work but a bracket with a description:

| Field | |
|---|---|
| `key` | its own ID within the project, e.g. `PLAN-E3` |
| `title` | one line |
| `description` | Markdown — this is where the plan, the design, the architecture decision lives |
| `status` | only `open` / `closed` |
| `labels` | optional |

No assignee, no priority, no claim, no due date. Work happens on issues, not on epics.

**Rules:**

- An issue belongs to **at most one** epic. The field is optional — most issues have none.
- Epics are **not nested**. One level, no more.
- **Progress is derived**, not maintained, and it counts what is closed: `PLAN-E3 · 5 of 7 closed · 4 done · 1 canceled`. The question an epic answers is whether anything is left; `canceled` is a decision that stays visible, not progress, so it is shown apart rather than hidden in either number.
- An epic can be closed while issues are still open — with a warning, but without a blockade (guiding principle 4). Closing changes nothing for the issues: the epic is a bracket, and its status gates nothing — they stay workable. The warning lists what is still open, and the CLI offers to cancel or park it in the same command. Attaching an issue to a closed epic reopens the epic — one thought, one command.
- The epic's description is the **shared context for agents**: whoever claims an issue of the epic gets it delivered along with the ticket by the CLI.
- It is a **living document**, not a frozen brief. Whatever changes the plan — a decision taken in one ticket that the others have to know about — is written into the epic's description by whoever took it, agent or human; whatever concerns one ticket stays on that ticket. The epic's history records that the description changed, as an issue's does.

### The Question

When an agent cannot go on, that is not a comment and not a label but a thing of its own on the ticket: **a question with an answer.**

| | |
|---|---|
| `question` | Markdown — what the agent needs to know |
| `asked_by`, `asked_at` | who, when |
| `answer` | Markdown; as long as it is empty, the question is open |
| `answered_by`, `answered_at` | who, when |

A ticket can carry several questions, each open or answered on its own.

Why this deserves structure and does not stay a comment: "are there open questions?" is a state, not a text search. The human wants the list of all open questions in the project, not the tickets that might contain one. And the agent that picks the ticket up later needs question and answer as a pair — not a comment thread it has to search.

Two things follow from that:

- **`needs-human-triage` as a label is unnecessary.** A ticket needs a human when an open question hangs on it. Derived instead of set, therefore impossible to forget.
- **Whoever is stuck has to say on what.** "Something is wrong here" is not a question. That is deliberately strict.

### The Comment

| Field | |
|---|---|
| `body` | Markdown |
| `author`, `created_at` | who, when |
| `edited_at` | when its author last corrected it, where they did |

Nothing more is needed. Its author may rewrite it and take it back, and a user may take anybody's away — a person who mistyped, or sent a sentence a paragraph too early, must be able to put that right in the interface rather than by leaving a second comment that withdraws the first (ADR 0022). Nothing else about it changes: the correction is visible, the history says that it happened, and a comment still forces nobody to act. The only interesting part is the boundary against the question, because an agent has to be able to draw it:

A **comment** is a note on the ticket that forces nobody to act — an interim state, an observation, the reasoning behind a decision. A **question** is a state: the ticket waits and is not workable until it is answered (see 10.).

The rule of thumb we give agents: **whoever can go on comments. Whoever cannot go on asks.**

### The History

Every change to an issue is recorded: who, when, which field, from which value to which. Written by the system, not editable, not deletable.

This is not a compliance feature but a debugging feature. When working with agents, "what did it actually do there?" is the most frequent question you ask a ticket — and without a record you only see the final state. Who took over someone else's claim (see 11.), who set `ready`, when a ticket changed epic: you only ask that once something has gone wrong, and then the data is either there or gone for good.

Deliberately narrow: one entry per change, no diffs on text fields (for `description` and `result` it records *that* they changed, not how), no retention rules, no view of its own beyond a history under the ticket.

### The Release

We build software, so the question "what was in version 1.2?" belongs in the system. A release is a named version of a project:

| Field | |
|---|---|
| `name` | `v1.2.0` — given on publishing; correctable only on the newest publication |
| `description` | Markdown — release notes |
| `status` | `open` / `published`, with a date |

**The decisive difference from a milestone: a release is not planned, it is recorded.** A milestone is a prediction ("this should go into 1.2") that rots the moment something slips — and then nobody maintains it. A release is a record ("this was in 1.2"), and that is always true.

Which is why it fills itself:

- Every project has exactly **one open release**. When a ticket is closed as `done`, it lands there automatically. `canceled` does not — what was not built belongs in no release notes. The open release has no name yet — nobody knows it on the day it is created — and is shown as `unreleased`.
- **Publishing names the release**, freezes the state, sets the date and creates the next open release. `pa release publish v1.2.0` is one command.
- **A sub-issue ships with its parent.** It enters the release its parent enters, not the one open on the day it closed, and the notes print it indented under the parent: the parent is the changelog entry, the children are how it was done. A sub-issue whose parent is still open is in no release — what has not shipped as a whole has not shipped.
- Moving a ticket by hand still works — a ticket that has not shipped yet simply does not belong.
- A ticket belongs to at most one **open** release.
- **When a ticket is reopened**, it leaves a release that is still open. If it sits in one already **published**, it stays there — it did ship, and you do not rewrite a record. When it is closed again, it additionally enters the current release. A ticket appearing in v1.2.0 *and* v1.2.1 is not a bug but exactly the story: shipped once, fixed once.
- `pa release notes v1.2.0` prints the contained tickets as Markdown. That is half the changelog work, and an agent can turn it into a readable changelog in one step.

**Correcting a fumble is not rewriting the record.** The record is what shipped, and it stands: membership in a published release does not change, and neither does the name of a release that another has already followed. But the publication that has just happened is not yet history — it is the last thing you did, and it can have a typo in the name, or not have been meant at all. So exactly two corrections exist, and only on the newest publication: **renaming** it, and **taking the publication back**, which makes it the open release again with the same tickets in it. Taking it back is refused once another release has followed it, or once work has closed into the release the publication opened — at that point somebody has built on it, and it is history like everything else.

Epic and release are orthogonal and do not fight: the **epic says what belongs together**, the **release says what shipped together**. An epic can stretch over several releases, a release contains tickets from many epics.

**Deliberately left out:**

| Left out | Reason |
|---|---|
| Milestones as a planning target | The milestone of the comparison systems mixes two things: thematic grouping (our epic does that) and shipping (our release does that). Separated, both are clearer, and neither rots. |
| Sprints / cycles | No comparison system makes them mandatory; for agents that do not work in two-week rhythms they mean nothing. |
| Portfolio levels (initiative, objective) | Consistently the most expensive features of the comparison systems. Irrelevant for 1–5 people. |
| Groups above projects | Only GitLab has this, and warns about deep nesting itself. A flat project list is enough. |
| Boards as a persisted level | A board is a saved view, not a membership — not a data model. |

### The Page

> **Superseded by the knowledge base (18.), 12 September 2026; withdrawn 13 September 2026.** The page is built and works, and it left the project again: the knowledge this section is about turned out to have a larger bracket than a project has, and one that carries access of its own. What stands below stands as the reasoning — why knowledge belongs on the instance rather than in the repository, and why a product for work needs a place for thinking. What changes is where a page lives, who may see it, and that it may have children. Two sentences below are reversed outright and say so where they stand. The one text that could not follow the page into a space is the instructions, which came back to the project as a field of their own (15.3, 18.). The withdrawal is done: `/projects/{key}/pages` is gone, and the pages that were there were carried into a space of their own before the table fell.

Everything above either is an issue or brackets one. A project also holds knowledge that is no assignment at all: the architecture, the conventions, what an operator has to know, the reasoning nobody wants to reconstruct twice. That is the **page** — a flat wiki, one per project.

Two reasons put it here rather than in the repository, and 2.1 already made both of them for the tracker itself. **In a public repository every half-thought is public**, which is the problem planaffe exists for. And **whoever may see the tickets may see the knowledge**: project access is one rule, and a second place with a second permission model is one rule too many — that is, after all, why wikis exist next to trackers at all.

A third reason only became visible while this was being decided. **planaffe has places for work and none for thinking.** A thing passes through three states — a thought, a plan, the work — and only the last one has a home here. The thought is the stub (15.4). The plan in between has nothing: too early for the repository, not yet cut into tickets. So it lives in a file on one machine, where no second agent finds it and no human sees it, and it is lost by the next session. A page is neither of those: on the instance, versioned, and shared with whoever else works on the project.

| Field | |
|---|---|
| `slug` | unique within the project, and the address: `/PLAN/pages/architecture` |
| `title` | one line |
| `body` | Markdown — this is the whole content |
| `labels` | optional, the project's ordinary labels |
| History | who changed what, when — as on an issue |

**The slug is the address, not a key.** Everything else in the product is reached through a project-scoped key, and "Number" in `CONTEXT.md` says why. The page is the deliberate exception: it is referred to by name in running text, not by number. Renaming is allowed, the old slug does not redirect — a redirect table is the first stage of the sprawl this section is written against — and the rename is in the history ([ADR 0021](docs/adr/0021-a-pages-address-is-its-slug-not-a-key.md)).

**`updated_at` is the version**, as on an issue and an epic, so a page inherits the `If-Match` guard the epic's living description already needs (`docs/api.md`, "Concurrency on text fields") instead of getting a mechanism of its own. Human and agent edit the same text here, and both may: an agent that may write tickets may write pages.

**Flat, and it stays flat.** *(Reversed by 18.: under a space, a page has children, at most three levels deep.)* No tree, no hierarchy, no table of contents — the full-text search is the navigation, and it already exists. No permission per page beyond project access, no attachments or images (guiding principle 6), no comments on a page, no templates, no draft-versus-published state. Whoever has something that has to be done writes a ticket; everything else in section 7 is for that.

**What a page replaces:**

| Instead of | |
|---|---|
| A roadmap as an object of its own | It would collide with three things that exist: the **epic** is the theme, the **release** is what shipped, **priority** and `backlog` say when. What is left over is time and commitment — and a date wakes nobody without a notification (17.), so a roadmap entity would drag that question in through the back door. The narrated roadmap is a page. The structured one is a label group `horizon` on epics, which costs no schema at all. |
| A second place for ideas | An idea that wants to become a ticket is the stub (15.4), and the stub has a queue. One that never will is a line on a page. An entity in between would have no queue — which is exactly how it becomes a graveyard. |
| Project-wide instructions as a field on the project (15.3) | Those instructions are one page with a switch, not a second kind of Markdown hanging on the project. 15.3 is absorbed here. |

**One page of a project is its instructions.** *(Reversed by 18.: the instructions become a field on the project, because they are the one text that must follow project access and nothing else.)* The project designates exactly one — `CONTEXT.md` calls it that — and every agent is handed it with every ticket, because it travels inside the context package (15.5) rather than on a route of its own. A switch on each page instead would have been more flexible and worse: three marked pages are three pages of context on every ticket, and the context budget is the resource this whole section is written around (6.1, 2.2). Whoever needs more instructions writes them into that one page, and notices it growing. Designating it is a user's act, never an agent's: an agent that could point the project at a page would be writing its own instructions. Nothing of the kind exists on the epic — the epic has its description, and that is already delivered.

## 8. Issue Fields

Seventeen fields — comparable to Linear's core, considerably leaner than GitLab or Jira:

| Field | Required | Range |
|---|---|---|
| `key` | assigned | `PLAN-42` |
| `project` | **required** | exactly 1 |
| `title` | **required** | one line |
| `description` | optional | Markdown, no images — the assignment |
| `result` | optional | Markdown — what was done |
| `status` | default `todo` | see 9. |
| `ready` | default `false` | "implementable without asking first", see 10. |
| `priority` | default `0`, a sub-issue starts with its parent's | `0`–`4` |
| `labels` | optional | several, optionally grouped |
| `assignee` | optional | exactly 0 or 1 |
| `claim` | optional | identity plus timestamp, see 11. |
| `epic` | optional | 0 or 1, project-local |
| `release` | set on closing, a sub-issue with its parent | 0 or 1, project-local |
| `parent` | optional | 0 or 1, project-local |
| `blocks` / `blocked_by` | optional | n:m, across projects |
| `author` | assigned | human or agent |
| `created_at` / `updated_at` / `closed_at` | assigned | timestamps |

**Priority is a fixed scale**, not a label: `0 = none`, `1 = low`, `2 = medium`, `3 = high`, `4 = urgent`. Monotonically increasing, so that `ORDER BY priority DESC` works without a special case (Linear encodes it the other way round and buys itself a sorting problem). The label route is out because it does not sort deterministically — GitLab has to document a heuristic for it that ends in "ties are broken arbitrarily". For an agent that is supposed to reliably fetch "the next most important issue", that is unusable. Tellingly, GitHub is currently leaving the label route and shipping priority as a native field.

**`blocks` / `blocked_by` is an MVP field, not a label.** All four comparison systems have a typed blocking relationship; GitHub retrofitted one recently. A label cannot say *what* is being waited for, and it does not dissolve when the blocker closes — a human notices that while reviewing, an agent does not. Without this field, "give me the next ready issue" cannot keep its promise, because *ready* does not only mean well specified but also unblocked. Technically a directed edge with two reading directions.

**Assignment and result are two fields.** `description` says what is to be done; `result` says what was done, and is filled when closing. Two different authors at two different times, read on two different occasions. Without a field of its own, the agent appends its report to the description, and then assignment and result sit mixed together in the ticket. The result also feeds the release notes.

**`result` is expected but not enforced.** Closing without a result goes through, and so does handing a ticket into `review` (9.); CLI and interface point it out but stop nobody. A mandatory field at the most frequent status change of all would be exactly the intermediate dialog guiding principle 4 rules out — and an enforced field gets filled with "done" anyway. On `canceled`, the `result` holds the reason instead of the outcome: same field, same question — why is this ticket closed?

**Labels can be collected into groups.** Within a group only one label applies at a time — setting another replaces the previous one. This is not a custom-field construction kit but a property of the label itself: it optionally carries a group name.

The benefit: a group "kind" with `bug`, `feature` and `chore` replaces the type field we left out, without a ticket being able to be `bug` and `chore` at the same time. The model is Linear, which has the same concept.

**A label carries a description.** One line of Markdown, optional, saying what the label means in this project. For an agent the project's label set *is* the schema, and a schema without a word of documentation gets guessed at: `bug` explains itself, `area:infra` does not. `pa label list` prints the descriptions, the ticket an agent receives carries the project's labels with them (15.5), and the default group "kind" ships with its own.

**Assignee is single-valued.** GitLab, Linear and Jira allow exactly one; GitLab even makes multiple assignment a paid add-on. For a system whose core feature is exclusive claiming, "several are responsible" would be contradictory anyway.

**Assignee and claim are not the same thing.** The assignee says *who should be responsible* — set by hand, persistent, even when nobody is working. The claim says *who is working right now* — set on access, expiring by itself. Most tickets never have an assignee, and that is the normal case: whoever has none is free for any agent. Whoever has one belongs to that single identity (see 10.).

**Deliberately left out:**

| Left out | Reason |
|---|---|
| Estimation / story points | A core field in none of the four. Story points plan *human* capacity across sprints — without sprints they have no addressee, and an agent derives nothing from "5 points" that is not already in the description. |
| Due date | A date is supposed to produce reminders; in the MVP there are no notifications. A date that wakes nobody goes stale. Priority does the ordering better. **Revisit together with notifications.** |
| Issue type (bug/feature/task) | Linear has none and explicitly points to labels. A label group "kind" with `bug`/`feature`/`chore` does the same without a second classification system. |
| `resolution` alongside status | `done` versus `canceled` covers the distinction. Jira's separation produces exactly the mandatory-field dialogs guiding principle 4 rules out. |
| Reporter separate from author | Only Jira separates the two — sensible in the helpdesk context we exclude. |
| Components, versions, start date | No cross-system consensus; labels cover the grouping. |
| Custom fields | Guiding principle 3. Notably: Linear, our interaction model, simply has none. |
| A field of its own for acceptance criteria | None of the four systems has one — all solve it with Markdown checkboxes in the description. An agent reads the description in full anyway. Where criteria are to be tracked individually, they are sub-issues. |

## 9. Workflow

**The stance:** a status change must never cost more than one action. No mandatory-field dialogs, no transition conditions, no approvals.

**A single status set, fixed in the schema** — not configurable, no selectable variants:

```
backlog → todo → in_progress → [review] → done
                                        ↘ canceled
```

`done` and `canceled` set the issue to closed automatically, and `canceled` is reachable from every open status, `review` included. Whoever only wants `open`/`closed` uses `todo` and `done` and ignores the rest. `review` is passed through by default only where the project asks for it (below).

**`backlog` and `todo` answer *when*; `ready` answers *how well*.** `backlog` is a decision about time: not now, do not pull this. `todo` is the opposite: pull it as soon as it is workable (10.). `ready` (8.) is a statement about the ticket itself: concrete enough to implement without asking. The two are independent — a concrete ticket can be parked, a vague one can be due — and neither is derived from the other. **A ticket is born in `todo`.** Whoever creates it has decided it should be done; parking it in `backlog` is the explicit act, not the default. Otherwise an agent that breaks an assignment into seven tickets leaves seven that `next` never hands out, and the solo developer gets exactly the clicking work 10. promises to spare them. With triage required, `ready` protects against a sloppy ticket being pulled; without it, the creator is trusted anyway.

**What `done` means.** The work the ticket asked for is delivered the way the project delivers — merged, pushed, tagged: the project's convention, not ours. planaffe does not check it and cannot; it has no repository (13.). What it does is give the moment *before* `done` a place:

**`review` is the status between delivered and accepted.** An agent that has finished hands the ticket over: the claim is released, the `result` is written, and the ticket is neither workable nor claimed — it waits for a human, in "needs you" (10.), next to the open questions. From there it goes to `done`, to `canceled`, or back to `todo` — one action each. Back to `todo` is the rejection, and it comes with a **comment** that says why: expected like the `result` on the other side, pointed out when missing, enforced never. Not with a question — a question is what whoever cannot go on asks of a human (7.), and a human asking one here would have the ticket wait for a human to answer it, while the agent that did the work is long gone. The next agent reads the comment beside the old `result` and knows what was not enough. Without this status a ticket that is finished but not yet looked at has nowhere to be: keep the claim and it expires overnight, release it and the next agent does the work again, close it and the release records something nobody checked.

**The switch: review required.** Whether an agent's close lands in `review` or in `done` is a project switch, off by default. It sits opposite triage required (10.) — triage guards the entrance, review guards the exit — but only the exit still asks whose word it is: triage decides what `next` hands out, and who writes `ready` is a convention rather than a rule (10.). Off, an agent's close is a close, and `done` means what the agent says it means; whoever trusts their agents clicks nothing. On, every close by an agent lands in `review` — `canceled` included, because "could not be done" is a claim to check as much as "done" is, and the `result` carries the reason — and `done` is a human's word, which is what makes the release a record rather than a claim (7.). A human closing a ticket goes straight to `done` either way; the switch is about what an agent's word is worth, which is a question worth asking at the exit, where the work is already done and nobody else will look.

The switch decides only where a plain close lands. `review` itself is always reachable, explicitly: an agent that is not sure of its work hands the ticket over for a look whatever the project's default — the same gesture as clearing `ready` on a ticket it wrote and finds thin. And one consequence of the breakdown belongs here: with the switch on, five sub-issues and their parent are six items to review, because every one of them is a full issue. The cut decides how often a human looks, and that is a reason to cut for the reviewer as well as for the agent.

**Reopening is one movement wherever it starts**, and `review` back to `todo` is the same one: the status becomes `todo`, `closed_at` is cleared, there is no claim, and the `result` stays — the history shows that it is old, and the next close overwrites it. The ticket leaves a release that is still open and stays in one already published (7.).

**Why no choice between workflow variants:** no comparison system offers such a thing — they either have a fixed set or full configurability. A choice would be a third route nobody takes, and it would force CLI and UI to support two status models. The set above is Linear's default workflow, which also matches GitLab's, plus `review` — added after the research once the human's review turned out to be the one moment of the agent cycle without a place ([ADR 0014](docs/adr/0014-review-is-a-status-and-a-project-switch.md)).

Everything else happens through **labels**, not through status — the practice that has proven itself in agentic work (GitLab workflow labels, the approach of Matt Pocock and others). With exactly one exception:

**"Ready for an agent" is a field, not a label** (`ready`, see 8.). Other systems solve this with a `ready-for-agent` label; for us that does not work, because `pa next` evaluates this state and the project's triage-required switch arms it. What the system itself evaluates gets a field (guiding principle 5) — as a label it would be renamable and deletable, and with it the triage requirement would break silently.

Three workflow labels other systems would have here are therefore unnecessary: `blocked`, because blocking is a field (see 8.); `needs-human-triage`, because a ticket with an open question needs a human anyway (see 7.); and `ready-for-agent`, because it is a field. The first two follow from the data instead of having to be set; the third cannot be accidentally configured away.

What follows from this for selecting the next ticket is in section 10.

## 10. What Is Next?

This is the most important question the system has to answer. A user starts their agents and says: "go into the project and take the next free ticket." From that point on nobody may have to think any more — neither the agent, nor the human watching.

Everything in the previous sections — status, priority, blockers, labels, claims — serves this one question in the end. It is therefore not a by-product of the filter logic but a feature of its own, with its own command, its own view and its own semantics.

### When is a ticket workable?

A ticket is **workable** when all of this holds — `ready` is one of the conditions and not the word for their sum ([`CONTEXT.md`](CONTEXT.md)):

1. Status is `todo` — not `backlog` (not up yet), not `in_progress` (already running), not `review` (delivered, waiting for a human).
   A ticket in `in_progress` whose **claim has expired** counts here like `todo`: the claim is evaluated on read (see 11.), and the status falls back with it. Without this rule, the ticket of a crashed agent would vanish from the selection permanently.
2. It is **not claimed**, or the claim has expired.
3. **No open blocker.** All tickets in `blocked_by` are closed.
4. **No open question.** As long as a question is unanswered, the ticket waits for a human.
5. **No open sub-issues.** A ticket with open children is a bracket, not a unit of work — the agent takes the children.
6. **`ready` is set**, if the project has triage required switched on.
7. **It is not assigned to somebody else.** A ticket without an assignee is there for everybody; one with an assignee only pulls for that identity. Otherwise an assignment would have no effect — the next agent along would beat it to it. This very rule later also carries assignment to a named agent (15.8), without a single additional rule.
8. **Its parent, if it has one, is not parked, closed or blocked.** A sub-issue is a part of a whole, and the whole's gates apply to its parts (7.). The parent's open question does not count — a question about assembling the parts does not stop the parts.

### What `ready` means

Not "a human has approved it", but: **the ticket is concrete enough that somebody can implement it without asking first.** A statement about the quality of the ticket, not a permission — unless the project asks for one, the way `done` is not a permission unless review is required (9.).

That matters because tickets in this target group are usually **created by an agent**: the user says "create me seven issues for the auth rewrite", and the agent writes them. A few of them are crystal clear, a few are notes that still have to ripen. Whoever writes the tickets knows that best — so they say so, per ticket, and a human does not have to click through seven tickets just to get going. With triage required off, that is the whole story: the flag is the creator's own word, useful as a filter and a warning.

The way back matters just as much: if an agent claims a ticket and notices that it is too vague, it asks a **question** (see 7.). With that the ticket is automatically no longer workable and lands in "needs you" — nobody has to remember to flip a flag. Asking does not release the claim. An agent whose human is at the keyboard waits for the answer with `pa issue ask --wait` and goes on with its context intact — for at most the rest of its claim, because a claim that expires while the question is open falls back to `todo` like any other, and the answered ticket would go to the next agent along. An agent that will not wait releases the ticket. **Asking does not release; whoever does not wait releases.**

**Triage happens in the chat, not in the interface.** Whoever sees that PLAN-14 is stuck does not open the web app and type around in it, but tells their agent: "answer the open question in PLAN-14 like this and make the ticket more concrete." The agent answers the question and rewrites the ticket. The interface shows where it is stuck; acting happens through the CLI.

The history then says that the agent answered — under its token, which belongs to the human who instructed it (12.). That is deliberate. *Which* human is answered by ownership; a second identity on every entry for "on whose instruction" would be a field on every record for a distinction nobody has needed yet, and it can be added later without rewriting anything. What is lost with that is real and stays lost: whether a human decided or the agent did on its own. A convention covers it as far as a convention can: **a question is answered by a human; an agent answers it only when told to.**

### The switch: triage required

The dividing line is not human versus agent, but: do I trust whoever creates the tickets?

- **Off** (default): everything in `todo` is pulled. `ready` remains useful as a filter and a warning, but stops nothing. No clicking work for the solo developer.
- **On**: only flagged tickets are pulled. Nothing without `ready` is handed out, so a ticket nobody has looked at sits still — useful when several people create tickets, or when you want to look over them yourself after a breakdown, before five agents set off.

**The switch governs the selection, not the writing.** Whoever may change the ticket may write `ready`, whatever kind of token they hold. That `ready` is a human's word is a **convention**, worded like the one about answering questions above: a human says it, and an agent says it when told to. It was a server rule once — an agent could clear the flag and never set it — and it contradicted the paragraph before it: triage happens in the chat, and "tidy these up and release the three that are clear" is exactly the sentence that rule refused. It also ran along the wrong line. What it forbade was the *token kind*, so the same person doing the same thing under their user token was allowed; it protected less than it cost ([ADR 0019](docs/adr/0019-triage-required-selects-it-does-not-permit.md)). The history keeps saying who set the flag, which is where that question is answered.

Review required (9.) is not pulled along with it: what an agent's word is worth at the **exit** is a different question from who may say a ticket is concrete at the entrance, and the answer there stands.

### The breakdown is the most important moment

When an agent turns an assignment into seven tickets, almost everything is decided right there: what belongs together (epic), what waits on what (`blocks`), what is ready to go (`ready`) and what is not. Done well, the agents run through on their own afterwards. Done sloppily, no field in the world helps.

That is why the CLI has to be good at **creating several related tickets in one go** — with epic assignment and dependencies between them, without the agent having to fire ten individual commands afterwards to wire the tickets together.

### When several agents ask at once

- **Fetching and claiming is a single operation**, server-side, in one transaction. The client does not pick. A "fetch the list first, then claim" would be a race that puts two agents on the same ticket — exactly the failure the system exists to prevent.
- **Selection order:** highest priority first; on equal priority, an epic in which no other identity is currently working — a human in the theme is as much a source of conflicts as an agent; on a tie there too, the older ticket.
- **Epics are kept apart — but only as a tie-breaker.** Two agents in the same theme usually work on the same code, and the conflicts do not arise in the issue tracker but in the repository. Priority still trumps: an urgent ticket does not sit around because its epic is occupied. Tickets **without** an epic are never kept apart — they belong to no theme, so they are not one. `--epic PLAN-E3` still forces a particular theme.
- **An empty result explains itself.** When nothing comes back, the answer says why: "3 blocked, 2 waiting for an answer, 4 already in progress, 5 in review, 6 parked, 1 not ready." The agent knows whether to wait or to stop; the human knows what to clean up — and "in review" and "parked" are the two numbers that say the supply is stuck at the exit, or was never let in. Whoever does not want to stop waits with `--wait` (6.1) instead of asking in a loop.

### In the interface

The question belongs in a fixed place for humans as well:

- **"Ready for agents"** — what an agent would pull now, in exactly that order.
- **"In progress"** — who is working on what, since when, in which epic.
- **"Needs you"** — what only a human can resolve, and nothing else: open questions first, then tickets in `review`, then — only where triage is required — tickets without `ready`, and blocked tickets only when the chain of blockers ends in something no agent can pull: a parked ticket, or one with an open question. A ticket blocked by a ticket an agent will do needs nobody and is noise here; it waits, visibly, in "in progress" — "waiting for PLAN-40". A parked ticket is not on the list itself: parking is the decision that it is not up yet, and there is nothing there to resolve. That there is no agent to pull anything at all is a fact about the installation and not about a ticket, so the answer says it once beside the list — the same thought as "an empty result explains itself", which is what makes the one act it calls for visible instead of scattering it over every blocked ticket. This is the human's work list: provide supply so the agents do not run dry.

"Needs you" is not only a screen. It is a list of the API like every other (ADR 0012), and `pa needs-you --wait` holds the connection until something new lands in it — the held outgoing connection of 15.9, pointed at the human. With that, an event notification is a one-liner the user writes around `pa`, not a feature the product ships: no event mail, no webhook, no reachable address, and none of the delivery state 15.9 declines. General notifications stay on the roadmap (15.1); transactional identity email is a separate capability (ADR 0018).

The web interface is the second reader of that same list. Its navigation carries a count on "Needs you" and one on "In progress", read from the lists themselves and kept current on that very wake channel rather than on a mechanism of their own. **A count is not a notification**: nothing is sent, there is no address, no recipient and no delivery state, so it takes nothing out of 14. and anticipates nothing of 15.1. A bell over a list of events was considered and put aside — such a list needs a read state per person, and with it an entity, a migration and a cleanup, for what is today a single source. The day there are several sources that no view maps onto, the bell is a question again.

## 11. Claiming — the Core Feature for Agent Operation

Several agents work in parallel. It must not happen that two touch the same issue at the same time.

- An issue can be **claimed**. The claim is atomic: exactly one claim wins, all others get a clear refusal — technically a conditional update, not a lock.
- A claim belongs to an identity (human or agent) and carries a timestamp — visible in the UI and the CLI.
- The typical agent cycle is one command: "give me the next ready issue and claim it for me".

**Claim and status belong together.** Claiming sets the issue to `in_progress`, releasing sets it back to `todo`, closing — or handing the issue into `review` (9.) — releases the claim. One step, not two (guiding principle 4). Releasing lands in `todo` wherever the claim started: a ticket claimed out of `backlog` is not parked again by letting go — whoever wants it parked says so.

**A claim expires after four hours of inactivity.** Every change the **holder** makes to the issue — a comment, a status change, an edit — extends it. A change by somebody else does not: a human asking "how far did you get?" on a crashed agent's ticket must not keep the dead claim alive for another four hours. That way a crashed agent blocks nothing permanently.

**A claim held by a user does not expire.** Expiry exists for agents, because that is where runs die. A human who goes home with a claim has not crashed, and a ticket handed to an agent overnight because its human went to bed is the wrong kind of surprise. A forgotten human claim is visible in "in progress" and taken over with `claim --force`.

Deliberately part of it:

- **No heartbeat.** A separate "I am still alive" command would be an additional concept agents forget. Work on the issue *is* the sign of life.
- **No background job.** Expired claims are evaluated on read, not deleted by a cleanup process — that saves a scheduler and fits guiding principle 2. An expired claim counts as absent everywhere, and the ticket counts as `todo` again — in `pa next`, in lists and in the interface. The status change is therefore derived, not written. The one trace the expiry leaves is written by the successor: the history entry of the claim that follows an expired one says so, so the history still answers who took over from whom without a job to write it.
- **The deadline is fixed** (changeable per instance through an environment variable, not per project). Four hours is generous for an agent run and short enough that a crash does not cost the day.
- **A claim can be taken directly.** `pa issue claim` goes on any open, unclaimed issue — parked, blocked, waiting on a question — because workability is `next`'s rule, not the claim's: whoever claims by key knows what they are doing. The one exception is `review`: that ticket has been handed over, and whoever wants to work on it sends it back to `todo` first.
- **One identity may hold several claims.** A run that fans out into sub-agents under one token takes several tickets, and nothing stops it; the tie-breaker in 10. counts other identities only.
- **`claim --force`** takes over someone else's claim. Not pretty, but there are situations for it — and the alternative is somebody poking around in the database. The previous holder sees it in the history. Over an agent's claim, anyone may — that is the "the run is hung and four hours is too long" case. Over a user's claim, only a user may: a human's claim not expiring would otherwise protect against `next` and not against an agent that wants the ticket, and that is the same wrong surprise.

## 12. Users and Permissions

Multi-user is built in from the start — even if the first user works alone, the point comes when a second person joins.

- User accounts for humans, agent tokens for agents — and a user token as the human's key to the CLI. Everything is bound to an identity, so that it stays traceable **who** claimed and changed what.
- The permission model is deliberately coarse: an assignment of **which user may see and edit which projects**. Plus an admin role for instance administration. The role belongs to users only: an agent's token never carries it, whoever owns it. Users, projects and project access are a human's acts, like creating a token — an agent that could invite users would have escaped its identity by a wider door than the one closed below ([ADR 0015](docs/adr/0015-a-token-is-an-agent-or-a-users-key-and-an-agent-is-never-an-administrator.md)).
- Project access belongs to a user and every agent they own inherits exactly that
  set. Creating a project grants its creator access. A new user starts with
  none. An administrator manages assignments but does not see project content by
  virtue of the role; they need project access like everyone else. Existing
  users receive access to every existing project when the rule is introduced.
- A hidden cross-project blocker still blocks, but reveals no key, title or
  status. Lists, search, export, `next`, `needs-you` and direct key reads all use
  the same central access check.
- **Space access is the same assignment, a second time.** A space (18.) is seen by the users named on it, and an agent inherits its owner's spaces minus every space closed to agents. Creating a space and granting access to one are a human's acts, like everything else in this list.
- No fine-grained permission system, no field- or status-level rights, no role matrix.

**Two kinds of token, and the agent token is the agent.** A **user token** is a human's key to the CLI: it authenticates as the user, is no identity of its own, and has no name, no metadata and no back channel. The console-minded human of 6.1 works under it as themselves — with a claim that does not expire (11.) and a close that goes to `done` (9.). An **agent token** is not a human's second key but the identity an agent works under; everything below is about agent tokens. That holds from the MVP on, because none of it can be retrofitted later without devaluing the history:

- **Do not reuse.** Whoever runs Claude Code and Codex side by side gives each its own token. We cannot enforce it — but everything the system will ever know about agents depends on it being true. So we say it clearly and set the CLI up so that the convenient path is also the correct one.
- **Every token has a name.** Randomly assigned on creation, changeable at any time. That way the history, the claim display and the lists do not say "Token 7f3a…" but something readable — and the agent becomes something you can talk about.
- **The agent records metadata about itself.** Through the CLI it writes to its own token what it is: which kind of agent, which harness, which environment. Only stable things. What changes per run — model, reasoning level, token usage — belongs on the ticket (15.2), not on the token.
- **The back channel is one-way.** An agent may write about itself. It may neither read nor change its token, may not create another one, and may not see anyone else's. Leaving something about yourself is harmless; anything else would be a privilege escalation through the back door.
- **"An agent" is fuzzy, and we do not pretend otherwise.** A window? An installation? A harness on a machine? We are not fixing that now. That is why the token does not store *the* truth about its agent, but **what was last reported back, as history**. If a pattern emerges over time, something unambiguous can grow out of it. The other way round — fix it first, then discover that reality looks different — would not work.

### The life of a token

- **A human creates it, never an agent.** The back channel above is one-way for exactly this reason: an agent that can issue itself a second token has escaped its own identity. A user token is created in the interface or collected by a console through a **device login** the human confirms in a browser (6.1); both are the same act by a human, and neither is a road an agent can take.
- **The secret is shown once**, at creation. What is stored is a hash and a short readable prefix, so tokens can be told apart in a list without any of them being recoverable.
- **Revoking takes effect immediately, and the identity survives it.** A revoked token still names the agent in every claim and every history entry it wrote; it simply cannot authenticate any more. Tokens and users are never deleted for that reason ([ADR 0013](docs/adr/0013-deleting-is-a-soft-delete-with-a-floor-and-identities-are-never-deleted.md)).
- **No expiry date in the MVP.** A token that expires on a date wakes nobody — it fails in the middle of an agent run, and the same argument that keeps the due date out (8., 17.) keeps this out. Revocation is the answer, and it is deliberate rather than scheduled.
- **A token is valid across projects**, like the human identity it belongs to. Restricting a token to a single project is a plausible later addition and not in the MVP.
- **Deactivation suspends the owner.** It immediately ends browser sessions and
  prevents user tokens and every owned agent token from authenticating.
  Reactivation restores every access that was not separately revoked.

### The life of a user and a browser session

- A user is `invited`, `active` or `deactivated`. Name and normalized email are
  independently unique. Identities are never deleted.
- An administrator invites by email. The one-time invitation lasts seven days;
  resending replaces the old link, and setting the first password activates the
  user. New users begin without project access.
- Password recovery uses a one-time link lasting one hour and never reveals
  whether an email address exists. Changing a password ends every other browser
  session but leaves user and agent tokens intact.
- A browser session expires after seven days without activity and absolutely
  after 30 days. It is server-side and individually revocable; the browser holds
  only an opaque cookie secret and the database only its hash.
- A new email address becomes effective only after the user confirms a link sent
  to it. Until then the old address remains the sign-in address.
- There is always one active administrator. The last one can neither be
  deactivated nor stripped of the role.

### Commissioning

The first five minutes are a success criterion (16.), so the path to the first issue is part of the product and not left to the reader:

1. `docker compose up`. Migrations apply themselves.
2. **The first administrator and their user token come from environment variables** on the first start. There is no setup wizard and no first-run screen — a product whose first principle is that everything works without the UI must not require the UI to become usable. The first agent gets its own token from that administrator, one command later. The administrator may exchange that bootstrap token once in the browser to set a password and create a browser session; the token is never stored there.
3. `pa project create` with the key that will prefix every issue in it.
4. `pa issue create`. That is the fifth minute.

Whoever prefers not to keep a token in their shell runs `pa login` instead of
step 2's variable, and confirms it in the browser they set the password in.

Every further human is invited by an administrator. planaffe sends the one-time
link through configured SMTP; behind it the invited user sets their password.
SMTP is optional for a solo instance, but invitation and password recovery say
clearly when it is absent. Every further token is created by a human through the
CLI or the interface.

## 13. Technical Guard Rails

- **Licence:** MIT.
- **Product language:** English throughout — interface, CLI output, error messages and documentation. No localisation and no machinery held ready for one ([ADR 0010](docs/adr/0010-the-product-speaks-english-and-only-english.md)).
- **Storage:** PostgreSQL. All content, Markdown included, lives in the database. Backup = `pg_dump`.
- **Frontend:** React.
- **Deployment:** `docker compose up`. Production is two containers (app plus Postgres). SMTP, when used, is supplied by the operator; there is no mail queue, Redis, S3 or Elasticsearch in the MVP.
- **Transactional email:** invitation, password recovery and email confirmation
  go through configured SMTP. The application owns text and HTML templates and a
  narrow email port; it has no durable delivery queue or automatic retry engine
  ([ADR 0018](docs/adr/0018-transactional-email-is-an-optional-instance-capability.md)).
- **Search:** Postgres's own means (full-text search), no separate index — over everything that is Markdown: title, description, result, comments, questions and answers.
- **Configuration:** few environment variables, sensible defaults, migrations run on startup.
- **CLI distribution:** a single, easily installed binary or package that talks to any instance. It is cut from the same tag as the server, names its version to the installation and is told the installation's in return, so a mismatch is a message rather than a missing endpoint. The API itself carries no version in its paths, and migrations only ever run forward ([ADR 0011](docs/adr/0011-the-api-carries-no-version-and-migrations-only-run-forward.md)).
- **Waiting is solved in Postgres, not next to it.** Wherever a client waits for an event (`--wait`, see 6.1 and 15.9), `LISTEN`/`NOTIFY` wakes it with a deadline as the fallback — no broker, no Redis, no scheduler. The price is stated in the research and is worth paying, but it is real: `LISTEN` does not get along with transaction pooling and needs its own connection outside every pool; whoever puts the app behind a reverse proxy has to raise its timeouts. Both belong in the documentation before they belong in support requests.
- **The installation speaks HTTP and expects a reverse proxy for TLS.** No certificate handling of our own — and whoever puts one in front raises its timeouts, because a waiting client holds its connection open (see above).
- **A project is normally one repository, and never has to be.** The usual shape is one repository, one project. A project may span several — a product cut into backend, frontend and infrastructure keeps one epic across all three — but either way planaffe models no repository: no object, no field, no URL. It knows nothing about repositories, which is the whole point of 2.1 — one place for tickets, wherever the code lives. Where a project does span several, the convention is a label group `repo` with one label per repository: an issue carries the label of the repository it concerns, or none when it concerns no particular one. The group is not created by default; whoever needs it creates it. When the git integration comes (15.1), the repository becomes an object with a URL and the label group migrates into it — not before, because a repository without an identity is a label in disguise.
- **The `.planaffe` file** sits in the root of a repository and is checked in, like `.nvmrc`. It points from the repository at exactly one project, never the other way round — a project does not list its repositories. It holds the project key, so that nobody working in the repository has to name the project, and optionally the `repo` label of this repository, so that `pa next` run here hands out only issues carrying that label or none — and `pa issue create` run here puts that label on the new issue unless told `--repo none`: an issue written in the frontend repository concerns the frontend until somebody says otherwise. It holds no URL and no token; those come from the environment. A file naming a label the project does not have is an error on the first command, not a silent empty result.
- **Getting out is as documented as getting in.** `pg_dump` is the export, and `pa export --json` is the readable one. There is no importer in the product: an agent reads `gh issue list --json` and creates the issues through the CLI, which is the ability this product is built for. The documentation shows it rather than leaving it as a gap.
- **Ticket content is not trustworthy.** What planaffe delivers to an agent was often written by another agent. Anthropic explicitly wraps such payloads as "untrusted data", OpenAI warns to sanitise input from issue text. That is already true today and changes nothing about the architecture — but it belongs in the documentation, not in a footnote.

## 14. MVP Scope

This is the scope of version 1.0, not the order it is built in. It is built in three cuts, the first of which ends when the maintainer's own file-based tracker can be deleted ([ADR 0009](docs/adr/0009-the-mvp-is-built-in-three-cuts.md)).

The page (7.) is the one item decided after those three cuts had been designed. It does not belong to any of them and is built after them; ADR 0009 orders everything before it and is not contradicted by this.

**Included:**

- Create, switch, manage projects, with the two switches *triage required* and *review required*
- Issues: create, view, edit, comment, change status, close — as Markdown
- Questions: ask, list, answer — filterable across the project
- Epics: create, assign issues, see progress, close
- Releases: closed tickets collect automatically, publish, content as Markdown
- "Fetch the next ticket and claim it" as one operation (see 10.), optionally waiting (`--wait`) — and the same waiting on a question's answer and on "needs you"
- Sub-issues (one level) and `blocks`/`blocked_by` relationships
- Labels per project, with groups for mutually exclusive values, including a default group "kind" (`bug`/`feature`/`chore`)
- Claiming including release and expiry
- History on the issue: who changed which field when
- Filtering, sorting, full-text search
- User administration, project assignment, user tokens for the console, named agent tokens per agent with the metadata back channel (see 12.)
- Password sign-in, revocable browser sessions, email invitation and password recovery
- A complete CLI with machine-readable output
- A responsive web interface
- Pages: the project's flat wiki — Markdown addressed by a slug, with history and in the search (see 7.) — built, and withdrawn again with the knowledge base (18.); a page hangs in a space now
- A Docker Compose setup and documentation

**Not included (deliberately deferred):**

- File and image attachments (requires external storage → after the MVP)
- Sprints, boards with persistence, capacity planning
- General event notifications (email, webhooks); transactional identity email is included
- Git integrations
- Custom fields, workflow designer, automations
- Due dates, estimations, issue types, milestones (see 7. and 8.)
- The knowledge base with its spaces (18.) — it is the first large block after 1.0, not a part of it

## 15. Roadmap After the MVP

None of this belongs in the MVP. It is here so that we keep it in mind while building and do not wall any doors shut.

### 15.1 Already noted

Attachments and images with interchangeable storage · webhooks and notifications · git integration (issue references from commits and branches; the repository becomes an object with a URL, and the `repo` label group from 13. migrates into it) · a light board view · due dates (together with notifications) · an optional sprint level for teams that need one.

Two of these have a narrower role after the research than they had when they were written down, and that is important enough to note here:

- **The MCP server is a read and write interface, not a wake-up mechanism.** It serves a running agent (reasoning in 15.9).
- **Webhooks are not the route to an automatic start**, but an add-on for users with reachable infrastructure. That is also in 15.9.

### 15.2 Agent metadata on closing

When an agent closes a ticket, it records how the work came about: which agent, which model, which reasoning level, which harness, how many tokens, how long. Not as prose in a comment, but as **structured data on the issue**, so that it can be analysed later.

What that is good for: what does an epic really cost? Which model handles which kind of ticket? Is the higher reasoning level worth it for bugs? Nobody can answer such questions today, because the data does not come together anywhere — and in an issue tracker it comes together naturally.

- **Voluntary by default.** An agent that does not supply the fields can still close.
- **Enforceable per project.** With the switch on, closing without metadata is refused — with an error message that says what is missing.
- **The agent learns this in time.** When claiming, it is told what will be expected of it on closing. It should not run into a wall at the end.
- The schema stays fixed and small — no custom-field construction kit through the back door (guiding principle 3).

### 15.3 Project-wide instructions for agents

> **Absorbed into the page (7.) and built, 6 September 2026.** These instructions are one page the project designates, not a second kind of Markdown on the project, and building them separately would have left the product with two of them. They are delivered inside the context package (15.5) and nowhere else. What follows is the reasoning, which stands; only the place has changed — and one detail with it, because a switch on every page would have let the context grow by marking more of them.
>
> **And moved once more, 12 September 2026; built as a field 13 September 2026.** With the page leaving the project for a space of its own (18.), the instructions come back to the project as a field of their own. The argument against that field was that it would be a second kind of Markdown on the project; there is no longer a first. The argument for the field is stronger than it was: this is the one text every agent is handed with every ticket, and it must follow project access and no second rule. It is a column on the project, `instructions` in the contract, and the text itself inside the context package rather than a document to go and read.

The user stores a text on the project that is delivered to every agent with every ticket — a kind of system prompt for the project. "Tests run with `just test`", "no new dependencies without asking", "migrations always reversible".

Today that lives in a `CLAUDE.md` in the repository. That works, but has a gap: it applies to the repository, not to the ticket. Stored on the project, it applies to every agent, every harness and every ticket, without anyone copying the file.

- The text is delivered on `issue view` and on claiming, together with the ticket.
- Conceivable **on the epic** as well, in addition to the project: "in this rewrite, the following also applies …". Project and epic text complement each other.
- Plain Markdown, no template system.

### 15.4 The stub — tickets that are not written out yet

A good thought rarely arrives at the desk. Today that means: either you type a bad ticket on the go, or you forget it. Both cost — and both are a problem from the era in which a badly written ticket stayed badly written.

**Quick capture in the interface:** pick a project, dictate or type the text, save. No title, no fields, nothing mandatory. The result is a ticket in the state **stub** — visibly marked, in no work list, unreachable for any implementing agent.

**It is written out by an agent.** It takes the stub and turns it into a title, a description, a kind and a priority, proposes an epic and dependencies — and asks a question (see 7.) when the thought is too thin, instead of guessing. Only then is it an ordinary ticket and can become `ready`.

Why this belongs in the issue tracker and not in a note-taking app: the stub is immediately in the right project and the right history, and the agent that writes it out has the project instructions (15.3) and the other tickets at hand. A note has none of that — it first has to be found again and transferred.

- **Dictation is the operating system's job**, not ours. All we need for it is one big text field — and no mandatory-field dialog interrupting a dictation (guiding principle 4).
- **`stub` is probably not a status.** The status set from 9. is meant to stay fixed and small; more likely a state *before* the workflow, comparable to `ready`, only the other way round.
- **A queue of its own?** Writing out is different work from implementing. Whether `pa next` hands out a second kind of work or whether it becomes a command of its own is open — but it is the same mechanism.
- **A stub must never quietly seep away.** It belongs visibly in "needs you" or in a list of its own, otherwise quick capture becomes a graveyard.

### 15.5 The ticket as a context package

An issue tracker for humans is built for skimming: you see a list, click into it, scroll to the comments, open the epic on the side. An agent cannot do that — it has one pass, and what it does not get in that pass is missing while it works.

That is why reading a ticket, for an agent, is **one operation that delivers everything needed**: the ticket itself with its comments, its epic's description, the project's labels with their descriptions (8.), the project instructions (15.3), the questions already answered, the handover state of a previous run (15.10) and the outcome of the tickets that blocked it. Not as references it has to load one by one, but together.

> **Built, apart from the handover state, 6 September 2026.** `GET /issues/{key}` is the package, and because every act on an issue answers with the same complete issue, claiming and `next` deliver it too — the natural moment this section names, without a second route. What is not in it is the handover state, which waits on 15.10 deciding it exists.

That is more than a convenience: every extra fetch is a place where an agent misses something the issue tracker has known all along. And claiming is the natural moment — whoever takes a ticket gets everything belonging to it with it.

- **Complete does not mean unlimited.** What is delivered is a defined set, not a dumping ground. The moment the package grows, the selection itself becomes a decision — including what does *not* belong in it.
- **The other direction is already right:** what the agent returns on closing (15.2) is already conceived as a structured set. The package is the same principle applied to reading.

### 15.6 Measure the cut instead of estimating it

Story points answer the question "how many human days?". That one is settled. The new unit is the **agent run**: does this ticket fit in one pass, or not?

The difference from classic estimation is that nobody has to guess. As soon as the data from 15.2 exists — which run touched which ticket how often until it was closed — it can be measured in hindsight and applied to the next cut: "tickets of this kind take you more than one run on average — break it down." That turns an estimate into an observation, and a planning ritual into a hint at exactly the place where everything is decided anyway (see 10., "the breakdown is the most important moment").

**For the MVP that means nothing more than keeping the door open:** the data model has to allow several runs to be booked on the same ticket later, and a ticket to keep its breakdown history. Nothing is collected at first, and nothing is analysed.

**The run will become an object of its own anyway.** Linear (`AgentSession`), Cursor (`runs`), A2A (`Task`) and even MCP's tasks extension arrived at the same unit independently of one another — and in this vision it is needed in three places: the closing data (15.2), the cut here, and the handover state (15.10). That is no reason to build it early, but a good one to know the name already.

### 15.7 Where agents wait

If agents can work around the clock, the only loop in the system that does not close by itself is the question: an agent asks, releases the ticket — and then it lies there until a human looks in. That is the bottleneck, and today nobody sees it.

Two things could make it visible: how long open questions lie on average, and how often `pa next` came back empty although tickets were only waiting for an answer. The benefit is concrete — it tells you whether to prepare more tickets or simply to look in more often.

**This stays deliberately optional and off by default.** A number about how fast a human answers quickly stops being an operational metric and becomes an assessment of the person — all the more so once a second human can see it. If we build it, then as a property of the system ("things are backing up here"), not as a property of the user ("you are slow"), switchable off and without comparison between people. In doubt, rather not at all.

### 15.8 The agent as a named colleague

Once every token has a name, a description and a history (12.), the next step is small: **assign a ticket to a specific bot.** "This one should be taken by the Codex agent the next time it runs."

The remarkable part is that the mechanism for it is already in place. Condition 7 in 10. says: a ticket with an assignee only pulls for that identity, a ticket without one is there for everybody. If the bot is an identity, then `pa next` under its token fetches exactly what is intended for it — without a single new rule. All that is missing is that the bot is a named, recognisable identity instead of an anonymous key. That is exactly what 12. sets up.

Where this leads: agents become addressable like colleagues — one is set up for migrations, the other for frontend work. Together with the data from 15.2 and 15.6, that eventually becomes a justified allocation instead of a preference: who reliably handles which kind of ticket in one run?

- **The gesture is an industry standard.** GitHub (assign an issue to Copilot), GitLab, Jira (the Rovo agent in the assignee field), Linear (delegation) and Devin all start a run through an assignment. Five independent systems, the same movement — planaffe invents nothing here, it only has to settle who starts the run.
- **It costs waiting time — and the deadline is the duty, waking is the bonus.** A ticket waiting for a specific agent lies there until exactly that agent runs again. Of the two possible ways out, only one is reliable: **after a deadline the ticket is available to everybody again**, exactly as with the claim (11.). That costs one field and one condition in `pa next`, hangs on no foreign interface, and makes the assignment safe without any process having to run anywhere. The wake-up mechanism (15.9) makes the assignment *fast* — but it does not make it safe, because it too assumes the user has started something. **That is why the expiry deadline is built first.** Without it, the assignment is a trap, with or without a trigger.
- **It stays an assignment, not a role.** No capability profile, no skill matrix, no router deciding. Whoever assigns is a human (guiding principle 3).

### 15.9 How an agent learns that it is its turn

This is the gap 15.8 opens and that shows through everywhere else too: a ticket can be assigned — only the agent knows nothing about it. What is technically possible at all is worked out in [`docs/research/waking-agents-and-triggers.md`](docs/research/waking-agents-and-triggers.md).

**It is not the webhook.** A webhook needs a reachable target — Linear explicitly requires a publicly reachable HTTPS address for its agents, not `localhost`. That is exactly what the target group does not have: a developer with a laptop behind a router is not reachable, and no feature changes that. On top of that would come the whole delivery state — retries, failure history, disabling dead targets — and an SSRF surface that is particularly sharp in a `docker compose` setup, because the app container sits in the same network as Postgres. Outgoing webhooks remain sensible, but as an add-on for users with their own server, not as the route to an automatic start.

**It is not MCP either.** That is the correction to an expectation that creeps in easily. An MCP server over stdio is a child process of its client; it exists only while the agent is already running. And the standard is explicitly moving the other way: the July 2026 revision removed server-initiated requests, and even the tasks extension is polling. The MCP server from 15.1 remains right — as an interface for a running agent, not as a doorbell.

**It is the held outgoing connection.** Whoever had the same problem found the same answer: GitHub's self-hosted runners hold an outgoing connection open and therefore need, in their words, "no need for an inbound connection"; Claude Code's remote control makes "outbound HTTPS requests only and never opens inbound ports". The client asks and waits, the server answers when there is something. No open port at the user's end, no reachable target, no SSRF surface — and server-side, `LISTEN`/`NOTIFY` with a deadline as the fallback is enough. **The ticket table is the queue; a broker would only rebuild a persistence that is already there.**

**For the MVP that costs one flag.** `pa next --wait 60` blocks until a matching ticket is there or the deadline passes (6.1). With that, a user has the full benefit in one line, without planaffe shipping anything:

```
while :; do pa next --claim --wait 60 --json | my-agent; done
```

Whether the server behind it simply looks in a loop at first or uses `LISTEN`/`NOTIFY` straight away is a question of implementation behind the same interface — and therefore not one this vision has to answer.

**The local runner is `pa watch`.** It takes one ready issue at a time over the outbound API and hands its result to review or records its question. It can start a command in the user's checkout or watch several projects from one machine. In the latter mode, local configuration maps issues to Git repositories and the runner prepares a persistent worktree for each issue. A failed process stops the runner and its claim can expire. The operator starts the runner in the foreground and chooses whether to supervise it after reboot. [Runner setup and command contract](docs/cli.md#local-runner).

**What this explicitly does not solve.** A daemon at the user's end only moves "nobody wakes the agent" to "nobody started the daemon". The difference is real — you start the daemon once, the agent otherwise per ticket — but it is a gain in **latency and clarity, not in autonomy**. Which is why the expiry deadline from 15.8 remains the duty.

**And what we deliberately do not build.** There would be a shorter route: individual vendors now offer an HTTP endpoint that starts an agent run out of the user's subscription. That would be 15.8 in one go — but it applies to exactly one vendor, sits under "research preview" behind a dated beta header, has no key against double execution, and runs in someone else's cloud instead of at the user's workplace. An unusually large share of what exists in this field at all carries such a caveat. **That is the strongest argument for making planaffe's wake-up mechanism dependent on none of these interfaces** — and a recipe in the documentation is the right place for it, not a feature in the product.

### 15.10 Further ideas in the same direction

Unsorted, not yet decided:

- **A handover state on abort.** When a claim expires or an agent gives up, it leaves two sentences on how far it got and where it is stuck. The next one does not start from zero. Costs almost nothing and makes crashed runs considerably less painful.
- **Ticket templates per project.** A Markdown structure proposed on creation — requirement, acceptance criteria, testing notes, whatever the project needs. That is our answer to fixed ticket sections: changeable and deletable as a template, instead of in the schema forever (guiding principle 5).
- **An abort signal.** Today there is no way to tell a running agent to stop — `claim --force` takes the claim but stops no process. Linear and Cursor both have an explicit stop signal; planaffe has a gap here. As soon as the waiting connection from 15.9 exists, this is a second event on the same line and almost free.
- **A budget per project.** Once the token data from 15.2 exists, a ceiling per epic or project is the obvious next thing.
- **A commit and PR reference on closing.** The agent records branch and PR when it closes. The little brother of the git integration, and possible without it. Since `review` exists (9.), it has a reader: whoever reviews has to find the pull request, and today it sits somewhere in the `result`. A reason to build this earlier than the rest of 15.1.

## 16. How We Measure Success

- From `git clone` to the first issue created in under five minutes, with a single command.
- An AI agent can carry out its complete working cycle through the CLI, without a human opening the UI.
- A status change and a claim cost exactly one action each.
- A ticket written in a conversation costs one command and one round trip — epic, labels and blockers included (2.2).
- The five-minute path in the README is the only documentation a new user needs for their first complete agent cycle.
- Operations consist of Postgres backups — nothing else.

## 17. Open Points

The substantive questions are settled: hierarchy, epics, sub-issues, the field set, the priority scale, the status set, labels and label groups, `ready` as a field, claim semantics (11.), history, the CLI (6.1), browser identity, project access and the human interface. Evidence for the field and hierarchy decisions: [`docs/research/hierarchy-and-fields.md`](docs/research/hierarchy-and-fields.md).

The wake-up mechanism is settled as well: a held outgoing connection instead of a webhook, `pa next --wait` as the smallest building block, the expiry deadline before the trigger (15.9). Evidence in [`docs/research/waking-agents-and-triggers.md`](docs/research/waking-agents-and-triggers.md).

The commissioning path, the life of a token (12.), the product language, pagination, deletion, versioning and the way out of the product (13., 6.1) were settled afterwards and are recorded where they belong, with the reasoning in [`docs/adr/`](docs/adr/). So were, in a second product review, what `done` means and the `review` status with its switch (9., [ADR 0014](docs/adr/0014-review-is-a-status-and-a-project-switch.md)), the birth status `todo`, the claim of a user that does not expire (11.), the label description (8.), the epic as a living document (7.) and the relation of project to repository (13.).

A third review settled the seams between those decisions: the user token as the human's key to the CLI, and that an agent is never an administrator (12., [ADR 0015](docs/adr/0015-a-token-is-an-agent-or-a-users-key-and-an-agent-is-never-an-administrator.md)); what an agent may do with `ready` under triage required and with `canceled` under review required, and that the way back from `review` is a comment, never a question (9., 10., ADR 0014); the parent's gates on its sub-issues (7., 10.); the closed epic and the unnamed open release (7.); the details of the claim (11.); what "needs you" contains and that it is a list of the API; and `--wait` on questions and on "needs you" (6.1, 10.).

Two things remain open, and neither blocks the start:

- **Due date:** deliberately left out, because a date without a notification wakes nobody. The research on waking changed nothing about that; it only sharpened the coupling: a date needs a **time-triggered** event, and therefore a scheduler on the server — exactly what 11. avoids with good reason for claims. The waiting mechanism from 15.9 does not help here, because it waits for events somebody triggers anyway. Defer further, and do not design for it while building `pa next --wait`.

- **The question does not close its own loop.** An agent asks, releases the ticket, and the ticket waits — for a human who has to look into "needs you" of their own accord, because transactional identity email does not imply event notifications. It is the only loop in the system that does not close by itself, and it sits precisely between two agent runs. Two things narrow it without closing it: `pa issue ask --wait` keeps the loop inside one run while a human is at the keyboard, and `pa needs-you --wait` lets the human be woken by a one-liner of their own (10.). What remains is the unattended case, and there is a second half to it: the human answers by talking to *one* agent, while the ticket is later picked up by *another*, which sees the question and the answer but not the conversation around them. Neither is a blocker — both are the reason general notifications sit as high on the roadmap as they do (15.1), and they are the measure of whether the question was worth being a state of its own.

A fourth review, on 12 September 2026, added the knowledge base (18.) — so far
the only deliberate widening of the product's boundary. It leaves 1.0 untouched
and is built after it; what it reverses in 7. is marked where those sentences
stand, and its own open points are at the end of the section.

With that, the vision and all three cuts are decided, and the order of building
is settled ([ADR 0009](docs/adr/0009-the-mvp-is-built-in-three-cuts.md)).

## 18. The Knowledge Base

> **Built, 13 September 2026.** The space, the tree, the interface, the search and the console stand, and the project's wiki is withdrawn: what was a project page was carried into a space of its own, and the instructions are a field on the project. What is below is the reasoning and it has not changed. Of what the last paragraph leaves open, none has been decided — a whole space still does not travel as a folder, the tree still sorts itself, and what happens to a page whose parent is deleted was answered by the tree rather than by this section: deleting takes the subtree along and restoring brings exactly it back.

The tracker answers one question: what has to be done. Everything in the
sections above either is an assignment or brackets one. This section is about
the other half of what a working instance holds — what is true regardless of
any assignment, and what belongs to no project: how a company handles data
protection, how a handover works, what was decided about a customer two years
ago and why. The page (7.) was the first answer to that and it was cut too
small: it hangs on a project, and knowledge of this kind has none.

**It is one product, separated in the interface, not in the deployment.** A
second application would mean a second identity model, a second search, a
second CLI and a second container — and every argument in 2.1 for one place for
tickets holds word for word for one place for knowledge. What it does need is a
visible border: whoever is in the knowledge base is not in the tracker, the way
Confluence is not Jira. One instance, one sign-in, two areas, and it is never
in doubt which one you are in.

### The space

A **space** is the bracket of the knowledge base and the only thing in it that
carries access: a company, a domain, a customer, a handbook. Pages live in it,
nothing lives beside it. Why it is a bracket of its own rather than a project,
and why the switch below names the agent instead of the interface, is
[ADR 0027](docs/adr/0027-the-knowledge-base-hangs-on-a-space-not-on-a-project.md).

**It is addressed by its name, not by a key** — `/spaces/handbook`, unique
across the instance, because there is no bracket above it in which it could be
unique instead. A space is named in running text like the pages in it, never
quoted in a commit message, so [ADR 0021](docs/adr/0021-a-pages-address-is-its-slug-not-a-key.md)
answers this one too: renaming is allowed, the old address leads nowhere
afterwards, and the whole knowledge base reads in one address form.

- **A human creates a space, never an agent.** The same line 12. draws for
  users, projects and tokens ([ADR 0015](docs/adr/0015-a-token-is-an-agent-or-a-users-key-and-an-agent-is-never-an-administrator.md)):
  whoever may open brackets may open one nobody watches. It also keeps the
  number of spaces small enough that granting access stays a decision somebody
  takes rather than a chore — which is the whole reason the level exists.
- **Access is granted per user, exactly as project access is.** A space is seen
  by the users named on it. No rights per page, no roles, no inheritance to
  reason about: the same coarse model as in 12., a second time, and not a
  second kind of model.
- **A space is open to agents or closed to them.** The switch sits on the
  space, and it is about the **agent**, not about the CLI — a space closed to
  agents is closed on every route an agent will ever have, the MCP server of
  15.1 included. An agent inherits its owner's spaces minus every closed one,
  and a closed space is not one it may see but not read: it is not there at
  all, not in a list, not in a search result, not under its own address.
- The point is not secrecy for its own sake. An instance an agent writes into
  will hold texts an agent has no business reading — a personnel matter, a
  customer's contract, the half of a company that has nothing to do with
  software. Without the switch those texts stay out of the product altogether,
  and the product is worth less for it.

### The page in a space

A page stays what "The Page" in 7. made it: a Markdown document with a title, a
body, a history of who changed what, and `updated_at` as its version with the
`If-Match` guard on it. Two things change, and both come from the bracket.

- **It has a place in a tree.** Pages hang under the space and under each
  other, **at most three levels deep**. The limit is deliberate and hard, like
  the sub-issue's one level: unlimited depth is the mechanism by which wikis of
  this kind rot, and three carries a company, a topic and its detail. Whoever
  needs a fourth has found a second space.
- **Its address carries the tree:** the space, then the names from the root
  down. Renaming stays allowed and the old address leads nowhere afterwards,
  for the reasons [ADR 0021](docs/adr/0021-a-pages-address-is-its-slug-not-a-key.md)
  gives — what that decision has to be told is that a slug is now unique under
  its parent rather than in a project.

What the page deliberately does not gain along with the tree: no comments, no
attachments, no WYSIWYG, no templates or macros, no draft-versus-published
state, no approval step, no access of its own. Guiding principles 3 and 6 hold
here unchanged. The tree is the one concession, and the bracket asked for it.

### Search, and getting the text out

**The search is the navigation, and it is now the second one.** One full-text
search across the knowledge base, over titles and bodies, with the same
Postgres means everything else uses (13.), and it never returns a page from a
space the caller cannot see — human or agent, one central check as in 12. It
stays separate from the ticket search: whoever searches the knowledge base is
asking a different question from whoever searches tickets, and one result list
mixing both would have to explain itself in every row.

**A page leaves as the Markdown it is.** One click downloads it as a `.md`
file, because the text was never ours to hold on to — `pg_dump` and `pa export`
are the instance's way out (13.), and this is the reader's. The CLI prints the
same body on stdout, so an agent needs nothing added for it. Whether a whole
space travels as a folder of files is worth having and not settled here.

### What the agent may do

Everything a human does with pages, minus one act:

- Read, create, edit, move and delete pages in the spaces open to it.
- Search the knowledge base, and receive one page complete — as `issue view`
  delivers one issue complete, while a list stays slim
  ([ADR 0012](docs/adr/0012-a-list-returns-a-slim-issue-and-only-a-single-issue-is-complete.md)).
- **Never create, rename or delete a space, and never grant access to one.**

That is the whole border, and it is the one 12. already draws: the agent works
inside the brackets, the human draws them.

### What this changes, and what it costs

**It contradicts 7., and the contradiction is deliberate.** "Flat, and it stays
flat" was written about a project's wiki and is right about one; this is not
one. And "whoever may see the tickets may see the knowledge" — the sentence
that kept a second permission model out — is exactly what falls. Knowledge
belonging to no project cannot inherit a project's access, so it has to carry
its own; the bracket and the hierarchy are the same decision seen twice
([ADR 0027](docs/adr/0027-the-knowledge-base-hangs-on-a-space-not-on-a-project.md)).

**The project's wiki is withdrawn.** Two wikis side by side would be the
configuration orgy 1. promises not to be: two addresses, two searches, two
places to look for the same sentence, and a rule nobody remembers about which
knowledge goes where. What was a project page becomes a page in a space. The
project keeps its tickets, its epics and its releases — and its instructions.

**The instructions come back to the project as a field of their own.** They are
the one text that cannot move: every agent is handed them with every ticket
(15.5), so they must follow project access and nothing else. In a space they
could be closed to the agent that needs them or invisible to a user who has the
project, and a text that is sometimes delivered is worse than one that is
always there. The argument that once sent them into a page — a second kind of
Markdown on the project — dies with the page (15.3).

**And the plan loses its free ride.** 7. put the plan-before-the-tickets on a
project page, where everyone with project access found it without being named
anywhere. It now lives in a space somebody is named on. That is what a bracket
of its own costs, it is paid once per person, and it is the smaller price
against knowledge that has nowhere to go.

**When.** After 1.0. The MVP (14.) does not grow by this, and
[ADR 0009](docs/adr/0009-the-mvp-is-built-in-three-cuts.md) orders the three
cuts it stands after — as the page already did.

**What is open.** Whether a whole space can be downloaded at once; whether the
tree may be reordered by hand or sorts itself; and what happens to a page whose
parent is deleted. None of them changes the shape above, and each belongs to
the epic that hits it first.
