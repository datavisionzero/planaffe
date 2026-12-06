# The CLI

`pa` is planaffe from the console: the interface for agents and console-minded
humans (VISION 6.1), a client of the public API and nothing else (ADR 0003),
built as one static binary from `src/cli/`. Its shape is `pa <object> <verb>`,
like `gh` and `glab`. `pa next` selects work and `pa watch` runs it locally.

## Configuration

Two environment variables, two files, and one login:

| | |
|---|---|
| `PLANAFFE_URL` | the instance, scheme and host |
| `PLANAFFE_TOKEN` | a user token or an agent token; the server tells them apart, `pa` never says which it holds (ADR 0015) |
| `~/.config/planaffe/config` | what `pa login` wrote: the instance, and the path of a token file where one was chosen. No credential is in it |
| the keychain | where `pa login` keeps the user token it collected (ADR 0025) |
| `.planaffe` | the project file (`CONTEXT.md`): checked in at the root of a repository, found from the working directory upwards |

**The ladder is fixed, and `pa me` says which rung answered.** The address is
`PLANAFFE_URL`, then the instance `pa login` wrote down. The token is
`PLANAFFE_TOKEN`, then the token file saved by `pa login` for that instance, then
the keychain entry for that instance.

The environment wins, always. That is how an agent receives its own token, how
CI holds one and how a container is told who it is — so a `pa login` on the
machine can never quietly re-identify a run. It is also why a human at the
console should stop putting their own token in a shell profile: every agent
started from that shell inherits it, and with it a claim that never expires and
a close that goes past `review` (ADR 0025).

`$XDG_CONFIG_HOME` moves the configuration file where it says.

The project file is `key = value` lines, `#` for comments, and knows two keys:

```
project = PLAN
repo = repo/planaffe     # where one project spans several repositories: this one's label
```

Whoever is in the repository never has to name the project; `--project KEY`
overrides the file, and `--repo NAME` or `--repo none` overrides its label. An
unknown key in the file is a mistake, not a comment: a misspelt `projekt` that
silently did nothing would send every command to the wrong project.

## Local runner

The runner ships in the same `pa` binary as the rest of the CLI.
[Install the CLI](install.md) and check `pa watch --help`.

### One runner for several projects

Install Git and the coding CLI on the runner machine. Give Git access to the
repositories using the local account's SSH keys or HTTPS credential helper.
Set `PLANAFFE_URL` and `PLANAFFE_TOKEN` to the instance and an agent token
whose owner has access to the configured projects. Start in any directory.

```sh
pa watch --config runner.toml -- codex exec --sandbox workspace-write -
```

```toml
directory = "runner-data"

[[repository]]
project = "SHOP"
url = "git@example.org:shop/store.git"

[[repository]]
project = "BILL"
repo = "repo/api"
url = "https://example.org/billing/api.git"
base = "develop"
default = true

[[repository]]
project = "BILL"
repo = "repo/web"
url = "https://example.org/billing/web.git"
```

`directory` is relative to the configuration file or an absolute path. Use
one runner per data directory and instance. The configuration accepts the
single-line quoted strings, booleans, comments and tables shown above.
One mapping without a `repo` handles every ready, workable issue in its
project. To split work across repositories, give each mapping an existing
label in the project's `repo` group. An issue without a repo label goes to
the mapping with `default = true`. Without a default it stays unclaimed.

The runner checks multiple mappings in turn, starting after the last one
served. It handles one issue at a time. An empty sweep sleeps for `--wait`
seconds (default 60). With `--once` an empty sweep exits 8 immediately.
A single mapping uses the server's outbound long poll.

On the first claim for a repository, the runner clones it into its cache.
For each new issue worktree it fetches the remote and checks out
`agent/<issue key>`, using the configured base or the remote's default
branch. An existing local issue branch takes precedence, followed by a
published branch of the same name. The runner prints the worktree path
and starts the coding CLI there. An existing worktree resumes as it stands,
including edits saved before a question or interruption. Keep the data
directory across restarts. To hand work to a fresh machine, publish the
issue branch first. Commits, pushes, merge requests and cleanup are explicit
operator or agent actions.

### Run in an existing checkout

1. Sign in as a user and run `pa agent create --name local-coder`. Give the
   runner shell the returned agent token in `PLANAFFE_TOKEN` and set
   `PLANAFFE_URL` to your instance. A user token is refused before claiming.
2. In the repository to work on, use its existing `.planaffe` project file or
   pass `--project KEY`. For a project with several repositories, set the
   checkout's `repo` label in that file. Install and sign in to the coding CLI on this machine.
   The command runs with the local account's access in the current directory.
3. Mark an issue ready. Start one of the following from the checkout:

```sh
pa watch --once -- codex exec --sandbox workspace-write -
pa watch --once -- claude -p --output-format text
pa watch --label implementation -- ./my-local-agent
```

The first two examples handle one issue. The last keeps waiting and requires
the `implementation` label. Select the coding CLI's unattended permissions for
the work you intend to give it. Every request selects ready, workable issues
for this identity and honors the repository label in `.planaffe`. With
`--once`, an empty wait exits 8 after `--wait` seconds (default 60). Continuous
mode opens the next wait. Waiting uses an outbound connection to planaffe.

**Command contract.** Arguments after `--` go directly to the executable.
It receives a short instruction followed by the complete issue as JSON on
stdin. The runner sets `PLANAFFE_ISSUE`, `PLANAFFE_URL` and `PLANAFFE_TOKEN`
for the command. The issue is already claimed. Return one JSON object on
stdout, write logs to stderr and exit zero. Examples:

```json
{"review":"Implemented the change. The checkout contains the patch. All five tests pass."}
```

```json
{"question":"The CSV export is implemented. Which date format should it use?"}
```

A review writes the result and releases the claim into `review`, including
in projects that allow agents to close directly. A question appears in
**Needs you**. The runner then releases the claim so that answering the
question can make the issue workable again. The runner prints the issue key
and the proposed outcome as a JSON line on stdout before sending it. Status
and command diagnostics go to stderr.

**Stopping and recovery.** Ctrl-C ends the wait or stops the running command.
While a command runs, the runner checks the claim every 15 seconds and stops
the command if the claim has changed or the check fails. The original claim
deadline bounds a run. A command failure, invalid output or failed hand-in ends
the runner. Inspect the issue and the checkout, where partial changes may
remain. A claim still held can be released with `pa issue release KEY` or
left to expire. If a question was recorded before release failed, it is
already on the issue. For parallel runners, use separate checkouts or worktrees.

## Commitments to agents

- **Data to stdout, errors to stderr**, always. `--json` prints the object as
  the API answered it — the complete issue from `next --claim`, the slim page
  from `next` — and nothing else on stdout.
- **Never interactive.** No prompt, no editor, no pager; stdin is read only where
  a flag says so.
- **Every write carries an `Idempotency-Key`** `pa` generates itself: 32 hex
  characters per invocation, numbered `-1`, `-2`, … per write. A write whose
  connection fails before any answer is sent again with the same key, up to
  three times in all, and the instance answers the repetition from what it kept
  of the first (docs/api.md, Idempotency). Running the command again is a new
  key and a new request: after exit 10 on a write, look before repeating it.
- **`User-Agent: pa/<version> (<os>/<arch>)`** on every request, and the
  instance's `Planaffe-Version` compared on every answer: a `pa` of another major,
  or older than the instance's minor, stops with exit 9 and says which of the two
  moves (ADR 0011). A development build of either side is not checked.
- **A success has to be the shape the contract promises.** The instance serves
  the web application from the same port and falls back to `index.html` for
  every path no endpoint took, so an endpoint this `pa` knows and that instance
  does not answers `200` with a page of HTML. That is exit 1 saying so, never a
  crash: a body that is not JSON is not a success, whatever the status says.

## Exit codes

The table of `docs/api.md`, derived from the status and the problem document:

| exit | meaning |
|---|---|
| 0 | success |
| 1 | unexpected: a 500, an answer `pa` cannot parse, a bug in `pa` |
| 2 | usage: bad arguments, no instance and no login, no token anywhere, a `.planaffe` file `pa` cannot read |
| 3 | not found, deleted included |
| 4 | refused: validation, every 422, the 410 of a one-time thing that is gone — a used link, a device login that ran out — and the 429 of `login-throttled`, whose message says how long to wait |
| 5 | conflict: `claim-held`, `claim-lost`, `idempotency-mismatch`, `idempotency-pending`, `already-shown`, `release-exists`, `device-pending` |
| 6 | stale |
| 7 | denied: 401, 403 |
| 8 | empty: `next` found nothing, or another waiting command reached its deadline |
| 9 | version skew |
| 10 | unreachable |
| 130 | interrupted: Ctrl-C, whether `pa` was waiting on the instance or on its own clock |

A success with no body where the contract promises one — a proxy answering
`200` for an instance behind it — is exit 1 like the page of HTML; only a `204`
and a `202` may be empty. A panic is exit 1 too, as the bug in `pa` it is,
never the 2 the runtime would leave behind. A device code that runs out on
`pa`'s own clock is 4, the same as the instance's `device-expired`.

`pa next` without `--claim` finding nothing is exit 8 with the reasons on
stdout; `pa next --json` finding nothing is exit 0, because the page it prints
— empty items, reasons and all — is the answer a script asked for.

## Verbs

Connecting a repository is the one step before the rest:

```
pa init                      # the key from the directory name; creates the project or takes it
pa init PLAN [--name planaffe] [--force] [--json]
```

It checks the two variables one after the other and says which of them was
wrong, because that is the mistake a newcomer makes first: an address nothing
answered at is exit 10 naming `PLANAFFE_URL`, a token the instance does not
know is exit 7 naming `PLANAFFE_TOKEN`. Then it takes the project of that key
or creates it, writes the `.planaffe` — over an existing one only with
`--force` — and prints what is left for a person: the `AGENTS.md` block of
[`agents-md.md`](./agents-md.md), and, where the run came in on
`PLANAFFE_TOKEN`, `pa login` — a human's token in a shell profile is inherited
by every agent started from that shell (ADR 0025). Nothing is asked: a
directory whose name makes no key is an error saying so, not a prompt
(VISION 6.1).

```
pa next                      # the ready-for-agents list, in the order next hands out
pa next --claim              # take the highest-ranked workable issue and claim it
pa next --claim --wait 60    # wait up to 60 seconds for one; exit 8 at the deadline
pa next --claim --ready      # only flagged issues, even where triage is not required
pa next --claim --epic PLAN-E3 --label cut-1 --repo none
pa next --claim --ready --epic none  # only flagged issues without an epic
pa next --json               # the page, with reasons
pa needs-you                 # questions, review, unready under triage, then stuck blocker chains
                             # an instance without an agent is said once on stderr, not per ticket
pa needs-you --wait 3600     # wait until the list gains an entry; exit 8 at the deadline
pa needs-you --limit 20 --json
pa standing                  # how every project you can see is standing, worst first
                             # the one command that takes no project: no key, no .planaffe
pa standing --json

pa issue create "Title" --description-file - --priority 3 --ready --label feature --epic PLAN-E2 --blocked-by PLAN-40
pa issue create --file batch.json          # several wired-up issues in one transaction (below)
pa issue list --status todo --label bug --assignee me --sort priority   # a row is key, priority, status, the epic where the page has any, title
pa issue list --sort epic                  # by epic: one unbroken run per group, no epic last
pa issue list -q '"for update" -flaky' # full text: issue fields, comments and questions
pa issue list --deleted                    # the grace period, the one read that sees deleted rows
pa issue view PLAN-42 [--json]             # the context package: the project's instructions, the epic's description, the ticket, what its blockers decided
pa issue edit PLAN-42 --title "…" --priority 2 --assignee none --label a --label b --if-match "<updated_at>"
pa issue edit PLAN-42 PLAN-43 --priority 2     # same change, one transaction, all or none
pa issue edit PLAN-42 --status backlog     # parking; every other status move is an act
pa issue delete PLAN-42 PLAN-43 · pa issue restore PLAN-42 · pa issue history PLAN-42
pa issue label add PLAN-42 feature · pa issue label remove PLAN-42 feature
pa issue block PLAN-42 --by PLAN-40 · pa issue unblock PLAN-42 --by PLAN-40
```

The batch file is the bulk body of `docs/api.md`: `project` may be left out
and is taken from the file or `--project`; `ref` is a handle valid inside the
request; `blocked_by` and `blocks` take refs and keys alike; the `repo` label is
added to every item unless `--repo none`.

```json
{ "issues": [
  { "ref": "schema",   "title": "The schema", "priority": 3, "ready": true, "labels": ["feature"] },
  { "ref": "contract", "title": "The contract", "blocked_by": ["schema", "PLAN-6"] }
] }
```

The acts (ADR 0016), each printing the complete issue it acted on:

```
pa issue claim PLAN-42 [--force]           # taken, extended, or claim-held (exit 5); --force takes over
pa issue release PLAN-42                   # let go: the claim cleared, the status todo
pa issue close PLAN-42 --done --result-file -      # a missing result is pointed out on stderr, never refused
pa issue close PLAN-42 --canceled --result-file why.md
pa issue review PLAN-42 [--result-file F]  # hand in explicitly
pa issue reopen PLAN-42 --comment "…"      # back to todo; from review, a missing comment is pointed out
pa issue park PLAN-42 · pa issue unpark PLAN-42
pa issue comment PLAN-42 "…" | --file -    # whoever can go on comments
pa issue ask PLAN-42 "…" | --file -        # whoever cannot go on asks; the claim stays
pa issue ask PLAN-42 "…" --wait 600        # wait for the answer, at most for the rest of that claim
pa question list [--answered | --all] [--issue PLAN-42] [-q "serializable"]
pa question answer <id> "…" | --file -
```

Projects, labels, epics and releases:

```
pa project create PLAN "planaffe" [--triage-required] [--review-required]
pa project list · pa project view [KEY] · pa project edit PLAN --review-required true --name "…"
pa project edit PLAN --instructions-file -           # the text every agent is handed with every ticket; a blank text takes it away
pa project access list PLAN
pa project access grant PLAN <user-id> · pa project access revoke PLAN <user-id> # administrators only
pa project delete PLAN --confirm PLAN      # the key typed twice, never prompted for; administrators only
pa project restore PLAN
pa label list                              # the project's schema: name, group, description
pa label create area:infra --group area --description "Compose, CI, the image."
pa label edit area:infra --group none · pa label delete area:infra · pa label restore area:infra
pa epic create "Backend" --description-file plan.md --label feature
pa epic list [--status open|closed|all] [--label L] · pa epic view PLAN-E2
pa epic edit PLAN-E2 --description-file - --if-match "<updated_at>"
pa epic close PLAN-E2 [--cancel-open | --park-open]   # lists what is still open; cancels or parks it on a flag, never interactively
                                                      # every page of it; one that refuses is named, the rest go on, the exit is that refusal's code
pa epic reopen PLAN-E2 · pa epic delete PLAN-E2 · pa epic restore PLAN-E2

pa space list                               # the knowledge base: every space you may see, the closed ones marked
pa space view handbuch                      # one space: the head, and the tree of the pages in it
pa page list handbuch                       # the tree alone: the address, when it last moved, the title
pa page view handbuch/company/onboarding                # the head, then the Markdown as it is stored
pa page create handbuch/company/onboarding --title "Onboarding" --body-file -
pa page edit handbuch/company/onboarding --body-file - --if-match "<updated_at>"
pa page rename handbuch/company/onboarding einarbeitung   # the old address leads nowhere (ADR 0028)
pa page move handbuch/company/onboarding --under handbuch/product   # under another parent, subtree and all
pa page move handbuch/company/onboarding --under archive            # into another space, at the top of it
pa page move handbuch/company/onboarding                            # to the top of the space it is in
pa page delete handbuch/company · pa page restore handbuch/company
pa space search "onboarding pate"           # the space, the address, the title, the excerpt under it
pa space search "vertrag" --space personal  # one space by name
pa space search "claim-held" --limit 5 --json

pa release list
pa release view unreleased | pa release view 1.2.0
pa release publish 1.2.0 [--description-file notes.md]
pa release notes 1.2.0                  # Markdown, with sub-issues indented under their parent
pa release notes 1.2.0 --description-file -   # replace its annotation first, then print the notes
pa release add PLAN-42                  # into the open release by hand
pa release remove PLAN-42               # out of it: it has not shipped yet
pa release rename 1.2.O 1.2.0           # the newest publication only
pa release retract 1.2.0                # take the publication back; it is the open release again
```

A release in the tracker is named without the `v` its git tag carries: the tag
`v1.2.0` is the release `1.2.0`. `notes` with `--description-file` replaces the
Markdown annotation the release carries above its issues — the same text
`publish --description-file` sets — and then prints the notes as they now read,
so that a publication made without one can be finished afterwards.

Signing in (ADR 0025) — the device-code flow, because SSH sessions, CI jobs,
containers and agent sandboxes have no browser of their own:

```
pa login [--url ADDRESS]                   # prints a code, waits for a human to confirm it in a browser
pa login --token-file ~/.config/planaffe/token   # write it to a file you chose, instead of the keychain
pa logout                                  # revoke this machine's token and forget it
```

`login` prints eight characters and the address to open, polls on the interval
the instance names, and stops when the instance says refused, expired or
unknown. What it collects is an ordinary user token; the secret is never
printed, not even under `--json`. Where there is no keychain — a headless Linux
without a Secret Service, most often — it says so, **writes nothing**, and names
the two ways on. `logout` refuses a token that came from `PLANAFFE_TOKEN`: `pa`
did not put it there, and it is most likely an agent's. If revocation fails,
`pa logout` keeps the local token for a retry. A successful revocation or an
instance response identifying the token as unknown clears the local login.

An explicit `--url` is where the login goes, even with `PLANAFFE_URL` set:
"the environment wins" decides which identity a run acts as, not the target of
a login somebody typed out. Where the two differ, `login` says so on stderr —
every later command in that environment still goes to `PLANAFFE_URL`.
`--token-file` is stored as an absolute path, a leading `~/` expanded and a
relative one read against the directory `login` ran in, so that the next
command finds it wherever it starts. The file is written fresh beside the old
one with mode 0600 and renamed over it, so a token file that was there with a
looser mode ends up private too; a path that is there and is not a regular file
is refused before a code is printed.

Identities (ADR 0015) — a secret is printed once, to stdout, and nowhere else:

```
pa me                                      # who the token says you are, and where pa read the token
pa me set --kind codex --harness cli --environment container --version 1.2.3
                                           # agents report stable metadata; `none` clears a field
pa version                                 # pa's version and the instance's; exit 9 when they do not fit; needs no token
pa export --json                           # one readable document containing the current project
pa user create NAME --email ADDRESS [--administrator] # administrators only; sends an invitation
pa user list
pa user resend USER                        # the user by name or id, here and below
pa user invitation-link USER               # print the activation link instead of mailing it
pa user password-link USER                 # print a password link; the way in without SMTP
pa user deactivate USER · pa user reactivate USER
pa user administrator USER --enabled=true|false   # --enabled is required: saying nothing grants nothing
pa me email ADDRESS                         # sends confirmation to the new address
pa agent create [--name NAME]              # users only; the agent's one token, once
pa agent list · pa agent view AGENT · pa agent rename AGENT --name NAME
pa agent rotate AGENT                      # the next token, once; the one it held stops working
pa agent revoke AGENT
pa token create · pa token list · pa token revoke <id>   # a token has no name; its id is the only address
```

`pa space search` is the knowledge base's search and it is not the ticket
search: whoever searches the knowledge base is asking a different question from
whoever searches tickets, and one list holding both would have to explain
itself in every row. It searches the titles and the bodies of the pages in
every space the caller may see, best first — `--space` narrows to one by name,
`--limit` is 1 to 100 — and a hit prints as the space, the address and the
title, with the excerpt under it, on one line however many the body had. The
words that matched are drawn bold where the output is a terminal and as plain
text everywhere else, `NO_COLOR` included: the instance sends the excerpt in
pieces that say which of them matched, so nothing here is guessed and nothing
is written into a pipe that a parser has to step over. A search with no words
is a usage mistake (exit 2) rather than a question to the instance; a space the
caller has not got is `not-found` in the instance's own words, because it is
the answer a space that does not exist gives (ADR 0027). Nothing found prints
one sentence and is exit 0 — under `--json` it is the empty list and nothing
else.

**The pages are `pa page` and the bracket is `pa space`.** They stood together
under `pa space page` while `pa page` was the project's wiki, because a
`pa page view` that answered about one of two wikis would have been the one
ambiguity this product must not have. The wiki is withdrawn (`VISION.md` 18.),
the word is free, and a page is simply a page again — the address, the verbs
and the flags are the ones that group already had.

`pa space list` is one line per space — the name, the title, and `closed to
agents` where the switch is set. `pa space view` is one space whole: the head,
and then the tree of the pages in it, each row carrying its address and
indented by its depth. That is the division [ADR 0012](./adr/0012-a-list-returns-a-slim-issue-and-only-a-single-issue-is-complete.md)
draws for the issue, a second time — a list stays slim, a single object is
complete — and the tree is what makes a space complete, because its head is
four lines. Under `--json` `view` is the space as the route answered it and the
tree is not fetched at all; the tree has its own verb.

**Nothing under `pa space` takes a project**, and none of it reads a
`.planaffe`: the knowledge base belongs to no project, so there is nothing for a
key to narrow. What the caller may not see is not filtered here but absent from
the answer — a space closed to an agent is missing from an agent's list, and
under its own name it is `not-found`, which is what a space that never existed
answers ([ADR 0027](./adr/0027-the-knowledge-base-hangs-on-a-space-not-on-a-project.md)).

**A page is one argument, and the argument is its address.** `handbuch/company/onboarding`
is the space in front and the slugs from the root down behind it — the address
of [ADR 0028](./adr/0028-a-pages-address-carries-its-tree-and-a-slug-is-unique-under-its-parent.md),
the path in the HTTP route, and what stands in the browser's location bar, all
spelled the same way. An address is copied out of a tree, a search hit or a
sentence, and taking it as two arguments would mean editing it first. `pa` cuts
at the first slash; a word without one names a space rather than a page and is
a usage mistake (exit 2) that never reaches the instance. The slashes travel to
the instance as slashes: this is the one path parameter in the contract that
contains them, and a client that percent-encodes them names nothing.

`create` reads the tree out of that same address: **the last slug is the page's
own, everything in front of it is its parent.** `handbuch/company/onboarding`
is `onboarding` under `company`, `handbuch/company` is `company` directly under
the space. The slug is given and never derived from the title
(ADR 0021). `view` prints the head and then the body unchanged,
so the output pipes straight back into `--body-file -`.

`rename` is its own verb rather than a flag on `edit`, because moving an
address is not the same kind of act as editing a text: nothing forwards, and
with a page the address of every page under it moves too. It takes a slug and
not an address — what the page is called where it stands is `rename`, where it
stands is `move`. There is no `--label` on a page in a space, and that is not
an omission: a label is defined per project and a space has none.

**Moving is a step of its own and one flag covers both ends of it.** `--under`
takes the same address form as everything else: `handbuch/product` is a page,
and a word without a slash is a space — `archive` means "directly under the
space archive". Left out, the page lands directly under the space it is already
in, which is the way up and wants no second spelling. It is not a field on
`edit` because it rewrites the depth of everything below the page and has
refusals no other change has: under itself, past the third level, or onto a
slug that is taken where it would land. pa hands each of those over in the
instance's own words.

`delete` takes the subtree with it and says how many pages went, because
whoever asked about one page has to learn that three are gone. `restore` brings
back exactly what went along; a page whose parent is still deleted is refused
with the address to restore first. Both addresses stay spent until the purge,
so a restore never lands on a name somebody has taken meanwhile (ADR 0013).

**Creating a space, renaming it, the switch, deleting it and granting access to
it are not on the console.** They are a human's acts, the one border VISION 18
draws around what an agent does in the knowledge base, and they are done in the
browser. The CLI deliberately does not mirror the whole interface here: the
border is the bracket, not the work inside it.

`pa standing` is the one verb with no project in it: it is the overview
(`human-interface.md`), and everything the caller can see is the point. Each
line carries the step as its **word** rather than as the icon the browser
draws — what runs into a pipe stays readable, and a terminal without the right
font would put a box where a thumb was meant to be — then what produced the
step, with its number, and then the three counts. A project with nothing open
prints no counts, and an instance with no agent is told once under the list
rather than on every line.

Descriptions, results, comments, questions and answers come from an argument, a
file or stdin (`-`), never an editor. Stdin is read once, so only one flag of
a command may be `-`; a second is exit 2 rather than the empty text it would
have read. Two flags where one would silently win — `--comment` and
`--comment-file`, `--answered` and `--all` — are exit 2 as well. The whole
agent cycle of VISION 6.1 is `pa next --claim`, work, `pa issue comment`, `pa
issue ask`, and `pa issue close --done --result-file -`; a human answers with
`pa question answer`. A ticket the agent writes itself ends that cycle the
same way it would end a claim: with `--ready` when it is implementable as
written, and otherwise with a `pa issue ask` naming what a human has to decide
first, because `ready` selects nothing where triage required is off. The three waiting commands accept any
positive number of seconds and split waits longer than the server's one-hour
limit into rounds. `pa issue ask --wait` stops no later than the expiry of the
caller's claim; `pa needs-you --wait` first reads the current page and then
uses its ETag for the long poll. The tag covers the whole page, the count of
agents included, so a page that comes back changed and still empty — an agent
token created or revoked meanwhile — is not an answer: the wait goes on from
the new tag for whatever is left of it. A deadline is exit 8.

That cycle is also written out as a paragraph to copy: [`agents-md.md`](./agents-md.md)
is the block a user pastes into the `AGENTS.md` of their own repository, so that
nobody has to explain to every project again how tickets work here.

## GitLab merge requests

`pa project gitlab connect KEY REPOSITORY_URL` prints a webhook URL and
one-time secret for the GitLab project's merge request events. Use
`pa project gitlab list KEY` to see connection IDs and
`pa project gitlab disconnect KEY CONNECTION_ID` to revoke one.
These commands require a user with project access. `pa issue view KEY`
includes the linked merge requests and their latest reported state.

## Project cycles

`pa cycle create "December" 2026-12-01 2026-12-14` creates a planned period. `pa cycle list` shows its ID. Use that ID wherever a command below shows `ID`.

```sh
pa cycle assign ID PLAN-12 PLAN-19
pa cycle start ID
pa issue list --cycle ID
pa next --claim --cycle current
pa cycle view ID
pa cycle finish ID --successor NEXT_ID --carry PLAN-12 --unplan PLAN-19 --start-successor
```

Use `pa issue create "Write release notes" --cycle ID` to plan an issue at creation. Use `pa cycle assign none PLAN-12` to unplan it. Each unfinished issue needs a decision when the cycle finishes. Omit `--start-successor` to leave the selected successor planned. The finished period keeps the issue statuses and counts it had at finish. Ordinary `pa next` continues to select across the project.

## Personal inbox

`pa inbox list` shows the signed-in user's assignments and questions across
accessible projects. Set `--project KEY` or `--workspace ID` to narrow the
selection. Follow `--cursor` to the next page. `pa inbox read ID` marks the
listed entry as read. Questions carry their answered state independently.

## Working on it

```sh
cd src/cli
go generate ./...     # the client, from ../../docs/api/openapi.json (not committed)
go test ./...
go build ./cmd/pa
```

The generated client is `internal/api/client.gen.go`, produced by `oapi-codegen`
as a Go tool dependency of the module; CI runs the same three commands. A
release builds `cmd/pa` per platform with
`-ldflags "-X github.com/datavisionzero/planaffe/src/cli/internal/version.Version=<tag>"`.

## Workspaces

Use `pa workspace list` to see accessible workspaces. Administrators can create
one with `pa workspace create NAME --description TEXT`, replace its details with
`pa workspace edit ID NAME --description TEXT`, and dissolve it with
`pa workspace dissolve ID`. Projects survive dissolution.
`pa project edit KEY --workspace UUID` assigns a project. Pass an empty string
to remove its assignment. The former command `project-group` and flag `--group`
remain available. All commands support `--json`.

### Runner activity and coding CLIs

Open **Runners** in the sidebar for the live capacity of your own agent identities.
On an instance with runner monitoring, `pa watch` automatically reports its
presence. Give it a stable name to recognize it across restarts:

```sh
pa watch --name workshop-01 --config runner.toml --driver codex
```

Choose `codex`, `claude`, `antigravity` or `opencode`. Install the corresponding
executable (`codex`, `claude`, `agy` or `opencode`) and configure its provider
login and local tool permissions. Each built-in driver starts a fresh
noninteractive session in the issue checkout, reads the final answer and
extracts the CLI's reported token usage. For a custom executable, keep using
`-- COMMAND [ARG...]`; its review/question protocol carries no usage.
The runner never estimates missing usage. Different providers count cache
and reasoning tokens differently. The totals describe usage, not invoices.

Each process supplies one slot. Concurrent processes need distinct names per
agent and separate managed data directories (or separate existing checkouts).
Use a native process to reuse local tools. Containers can set CPU and memory
limits and pin tools, with pa, Git and the coding CLI installed in the image.
Persist each runner's worktrees and provide its credentials at runtime.

The runner sends a heartbeat every 15 seconds. The server marks it offline
after 45 seconds of silence or on disconnect. The newest 100 visible attempts
include failures and runs whose signal was lost. Monitoring starts when an
updated runner connects. Open **Connect a runner** for shell commands.
