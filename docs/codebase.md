# The Codebase

`VISION.md` describes what planaffe does. This one describes where that will
live: how the repository is laid out, which project holds what, which way the
dependencies point, and what is built by which toolchain.

**`src/` holds the four .NET projects, the Go CLI and the web application.**
Domain carries the types of cut one, named
after `CONTEXT.md`; Infrastructure carries the schema (`Persistence/`: the
context, one configuration per table, the migrations and the migrator that
applies them); Api is the host that runs the migrator before it serves. The
skeleton was built before there was anything to break so that CI could be green
from the first commit (ADR 0001). This document is kept accurate from here on: a
file that lands somewhere it does not describe means one of the two is wrong.

Three decisions shape all of it: the backend is **four layers**
([ADR 0002](./adr/0002-the-backend-is-four-layers-not-one-project.md)), the
frontend is **React on its own toolchain**
([ADR 0004](./adr/0004-the-frontend-is-react-not-blazor.md)), and the CLI is
**Go** ([ADR 0003](./adr/0003-the-cli-is-go-not-a-second-dotnet-binary.md)). The
repository therefore carries three languages, and the artifact an operator runs
carries two of them.

## The shape of the repository

```
planaffe/
├─ .github/
│  ├─ workflows/              ci on every push, release on every tag, the registry and the advisories on a clock
│  ├─ scripts/                what a workflow step is too long to be, and its tests
│  └─ dependabot.yml          version updates for the actions, packages and base images
├─ .config/dotnet-tools.json  the pinned local tools: `dotnet ef`
├─ docs/                      the product, the decisions, and this
│  ├─ adr/
│  ├─ research/
│  ├─ install.md              from nothing to the first ticket, written for an agent to execute
│  ├─ storage.md              the data model: tables, constraints, what is derived on read
│  ├─ api.md                  the HTTP surface: endpoints, shapes, errors, exit codes
│  ├─ human-interface.md      the screens, browser actions and permission matrix
│  ├─ operations.md           running, upgrading, the variables, backups
│  ├─ mcp.md                  connecting remote MCP clients and configuring OAuth
│  ├─ cli.md                  pa: configuration, exit codes, verbs
│  ├─ agents-md.md            the AGENTS.md block a user copies into their own repository
│  ├─ skills.md               discovering and using the product skills
│  └─ api/openapi.json        the HTTP contract, checked in
├─ skills/                    single-file MCP workflows embedded in the API assembly
│  ├─ planaffe-project-overview/
│  ├─ planaffe-plan-epic/
│  ├─ planaffe-answer-questions/
│  ├─ planaffe-deliver-epic/
│  ├─ planaffe-deliver-next-issue/
│  └─ planaffe-deliver-standalone-issues/
├─ deploy/                    the Dockerfile and its ignore file, the Caddyfile, Compose (production and
│                             development) and the `.env.example` it reads, and nothing else
├─ src/
│  ├─ Planaffe.Domain/        the rules
│  ├─ Planaffe.Application/   the use cases and their ports
│  ├─ Planaffe.Infrastructure/ Postgres, the notifier, SMTP and the password hash
│  ├─ Planaffe.Api/           HTTP and the composition root
│  ├─ cli/                    the Go CLI — `pa`
│  └─ web/                    the single-page application
├─ tests/
│  ├─ Planaffe.UnitTests/
│  └─ Planaffe.IntegrationTests/
├─ VISION.md                  what planaffe is and is not
├─ CONTEXT.md                 the glossary
├─ AGENTS.md                  the instructions for coding agents; CLAUDE.md is a link to it
├─ SECURITY.md                how to report a vulnerability
├─ .planaffe                  the project file (`CONTEXT.md`) that `pa` reads in this repository
├─ .editorconfig              formatting and naming, checked by `dotnet format whitespace` in CI
└─ Planaffe.slnx              plus global.json and the Directory.* properties
```

`src/` and `tests/` is the convention a .NET contributor arrives expecting, and
the open-source intent of `VISION.md` is reason enough to meet it rather than
invent something more descriptive.

## The four layers

Dependencies point inward and only inward: Domain depends on nothing, Application
on Domain, Infrastructure on Application, and Api on both of the outer two as the
composition root. Domain carries no package references at all, which is the
cheapest possible check that nothing has leaked into it.

**`Planaffe.Domain` holds the rules.** The issue with its closed field set and
its key, the status set and what closes an issue, the priority scale and the
order it sorts in, the eight conditions of workability, the claim and its expiry,
the label and the group that admits one value at a time, the epic as a bracket,
the release as a record rather than a plan, the question that is a state rather
than a comment. The test of whether something belongs here is stated in ADR
0002: **anything the vision already states as a rule.** A claim that can be
constructed without an expiry, or a status that can reach `done` without closing
the issue, is a rule that escaped.

**Every type here is a term in [`CONTEXT.md`](../CONTEXT.md)**, spelled the way
that file spells it. This is the layer the glossary is written for: a type named
after an `_Avoid_` word is a naming bug rather than a preference, and a concept
that needs a name the glossary does not have gets added there first.

**`Planaffe.Application` holds the acts and the ports** — `Acts/` and `Ports/`,
named as the vision names them: an act is one thing a caller does, a port is
one thing the acts need answered. Creating issues —
several related ones in one act, which is the moment the vision calls the most
important (VISION 10) — reading an issue as the context package an agent gets,
taking the next ready issue and claiming it in one operation, releasing it,
asking and answering a question, closing with a result, publishing a release,
searching and filtering, the token and project acts. Beside them the ports:
stores for the rows, the identity of the caller, the id source, the wake-up
channel a waiting client listens on, and the clock — which is `TimeProvider` from
the base class libraries rather than a port of ours.

The agent metadata back channel is one of those acts: an agent changes only its
own last report, while Infrastructure writes the same snapshot to its history
in the same transaction. The history deliberately has no read port yet; cut two
keeps it for later without opening a second surface before one is needed.

**`Planaffe.Infrastructure` answers those ports.** EF Core declares the tables
and owns the self-applying migrations, so there is exactly one place that creates
schema. A migration is added with the pinned tool in `.config/dotnet-tools.json`
— `dotnet tool restore`, then `dotnet ef migrations add <Name> --project
src/Planaffe.Infrastructure` — without a running instance anywhere; what the
model cannot say, the `issue_read` view and the expression index on an
identity's name, is SQL inside the migration that created it. The acts that have to be atomic are written as the conditional updates
they are, in one transaction, close to the SQL rather than assembled by a
caller — claiming is the whole reason this product exists (VISION 11). The two
rules that are derived on read rather than written — an expired claim, and a
soft-deleted row ([ADR 0013](./adr/0013-deleting-is-a-soft-delete-with-a-floor-and-identities-are-never-deleted.md)) —
live here in one place each, because a query that forgets either of them is how
both decisions fail. Waiting is
`LISTEN`/`NOTIFY` on its own connection outside any pool, with a deadline as the
fallback (VISION 13). Beside `Persistence/` stand the answers to two ports that
are not about rows: `Email/SmtpEmailSender.cs`
sends the transactional mail of ADR 0018, and
`Identity/Argon2idPasswordHasher.cs` hashes and verifies passwords. The logging
providers are configured by the Api host
([ADR 0029](./adr/0029-logging-uses-framework-providers.md)).

**`Planaffe.Api` is the adapters and the composition root.** `Http/` holds the
endpoints, bearer and browser-session authentication that answer the caller port, the version
header and the one place a refusal becomes a problem document; `Hosting/` the
services that run before anything is served — the migrations, the bootstrap —
and what the host is configured with around them: the logging providers
(`LogConfiguration.cs`), the one line per request (`RequestLoggingMiddleware.cs`)
and the version the instance reports (`InstanceVersion.cs`).
It also owns browser-session authentication, CSRF and login rate limits, the
central direct-key project-scope door, the static files of the built SPA and
SMTP composition around the application's email port. That door reads the route
pattern an endpoint was registered under rather than the path a caller typed,
because routing matches literals without regard to case and a guard that
compared the path let `/Issues/PLAN-1` past unchecked. It is not the only
check: every act that loads project content asks the same scope itself, and
collection acts carry it into their store queries, so search and unfiltered
lists cannot step around it either. Several of the SPA's addresses are
endpoints as well — `/projects`, `/admin/projects`, `/spaces` — because the API
carries no prefix and both are served from one origin, so
`Http/BrowserNavigation.cs` is the one place that says which of the two a `GET`
belongs to: it reads the browser's own `Sec-Fetch-Dest` before routing chooses,
and `src/web/vite.config.ts` makes the same decision for the development server
from the other side. The remote MCP adapter lives in the same host. `Http/McpEndpoint.cs` serves
Streamable HTTP, `Http/McpOAuth.cs` authenticates the agent and
`Http/McpTools.cs` binds tool arguments to an explicit set of named endpoints
using the embedded HTTP contract. Those handlers invoke the same acts as the CLI.
Client registration, authorization and token exchange are served by the same API.
The web application signs the user in and displays the consent decision.
The infrastructure stores client registrations and hashes of authorization
codes and tokens in Postgres.

## The CLI is a client, not a layer

`src/cli/` is an ordinary Go module (`cmd/pa` the binary, `internal/` the
packages). It references nothing in `src/` and knows the installation only
through the generated client of `docs/api/openapi.json`
([ADR 0005](./adr/0005-the-contract-is-checked-in-and-both-clients-are-generated-from-it.md)),
produced into `internal/api/` by `go generate` and never committed;
[`cli.md`](./cli.md) has the rest.
It ships as its own release artifact — a static binary per platform, built by the
release workflow — and is versioned with the server it was cut from.

**It keeps two things between invocations now, and neither is a credential in a
file it chose** ([ADR 0025](./adr/0025-the-console-signs-in-through-a-browser-and-keeps-a-user-token.md)):
`~/.config/planaffe/config`, which holds the instance and the path of a token
file where one was named, and an entry in the operating system's keychain,
reached through `internal/keychain` — three functions injected into the command
tree, so that a test never touches the store belonging to whoever is running
the tests. `internal/config` is where the ladder lives: the environment, then a
named file, then the keychain, and every command is told which of the three
answered.

Operational verbs that need the database are **not** here: migrations, backups
and the first account belong to the .NET binary that has the connection string.
`pa` is a client of the public API and nothing else, which is what lets it run
from a laptop, a CI runner or an agent's container.

The local runner lives in the same CLI. `internal/cmd/watch.go` takes work
through the generated client and supervises a command. `watch_config.go`
reads local repository mappings and `watch_git.go` prepares or resumes the
issue worktree. The platform-specific process files handle cancellation on Windows,
Linux and macOS.

## The frontend is built separately and joined once

`src/web/` is an ordinary Vite project with its own `package.json`, and nothing
in the .NET build knows it exists. It is drawn by Tailwind and Base UI in
components the repository owns
([ADR 0017](./adr/0017-the-web-application-is-drawn-by-tailwind-and-base-ui-components-the-repository-owns.md)). Development runs the two side by side — the
Vite dev server against `dotnet run` — and the only place they are joined is the
`Dockerfile`, which builds the SPA in a Node stage and copies it into the
published output.

Its own layout follows the shell
([ADR 0006](./adr/0006-the-web-application-is-a-shell-before-it-is-a-screen.md)):
one folder per area — `shell`, `issues`, `epics`, `cycles`, `releases`,
`projects`, `spaces`, `settings`, `session`, `shared`, `api`, beside the
`components`, `hooks` and `lib` of the component layer — where each area owns its screens and
`shell/Shell.tsx` owns the routes. `spaces` is the knowledge base, which is the
second area of the same application rather than a second application
([ADR 0027](./adr/0027-the-knowledge-base-hangs-on-a-space-not-on-a-project.md)):
the shell reads the address, and under `/spaces` the header carries the space
switcher and the sidebar the space's page tree instead of a project's views.
That tree is read once for the frame — `spaces/useSpaces.ts`, beside the spaces
themselves — and handed to the screens through a context, because it is the
navigation and the path above a page at the same time, and asking twice would
make the two disagree. Every key the application binds is declared
once in `shell/shortcuts.ts`, which the handlers in the shell, the list and the
palette compare against and which `shell/ShortcutsDialog.tsx` draws, so the
overview a reader opens cannot drift away from what is bound. What is waiting
for a human and what is under way are read once for the whole frame in
`shell/useAttention.ts`: the counts on "Needs you" and "In progress" in the
navigation and the screen that lists the same work are readers of one state,
not requests asking the same question twice. That state holds the long poll of
`docs/api.md`, Waiting — one connection per list and tab, given up while the
tab is hidden — and hands the screen the wake pulse instead of a second
connection. A third held read of recently updated issues wakes ordinary lists
and open issues after another actor changes them. Neither count writes its
filter down again: `shell/views.ts` is
where a view says what it shows, and `viewOf` is how the number beside a link
asks the question the link leads to.
Everything written in the application goes through
`shared/MarkdownField.tsx`, and only `shared/Editor.tsx` behind it knows
CodeMirror: the field is what the screens import, the editor is a chunk of its
own that arrives when a field is first put on a screen (ADR 0006, ADR 0023), and
what the toolbar does to a selection is a set of pure functions in
`shared/markdownCommands.ts` so that it can be tested without a browser. jsdom
lays nothing out, so the tests write into `shared/StandInEditor.tsx` in the
editor's place; CodeMirror itself is checked in a browser.
`components/ui/` is what the shadcn CLI
generated, together with what it brought along — `components/theme-provider.tsx`
for light, dark and the system's choice, `hooks/use-mobile.ts` for the narrow
layout and `lib/utils.ts` for joining class names — and `index.css` is the
token layer; all of it is the repository's to edit. `api/client.ts` is the one way to the instance — `openapi-fetch` over the
types `npm run generate` writes from the contract — and it adds the CSRF proof
to cookie-authenticated writes.

The application signs in with email and password and keeps only an opaque
session cookie (`session/`). `session/DeviceLogin.tsx` is the other half of
`pa login`: `/device`, outside the shell like activation and recovery, where a
human confirms what a terminal printed (ADR 0025). The bootstrap user token may be exchanged once to
set the first administrator's password, but is never kept in browser storage.
Bearer tokens remain the CLI and direct API door (ADR 0015). A local `npm run build` lands in
`src/Planaffe.Api/wwwroot/`, which the API serves with every path no endpoint
took falling back to `index.html`, so that `/PLAN/ready` is a link that works.

## The HTTP contract is an artifact, not an intention

`docs/api/openapi.json` is checked in, captured from a running installation, and
verified by CI against the document the installation serves. Both clients are
generated from it before every build, typecheck and test, and neither generated
output is committed
([ADR 0005](./adr/0005-the-contract-is-checked-in-and-both-clients-are-generated-from-it.md)).

A change to an endpoint is a change to the document, in the same commit. The
integration test `ContractTests` compares what the instance serves with the
checked-in file, structurally, and fails until they agree; regenerating is the
same test with the switch that writes the file:

```sh
PLANAFFE_CAPTURE_CONTRACT=1 dotnet test tests/Planaffe.IntegrationTests --filter ContractTests
```

It writes the same bytes CI's capture step would, so the two never differ by
formatting.

## Tests are split by what they need

**`Planaffe.UnitTests`** runs in seconds and needs nothing installed: the rules
of Domain and the use cases of Application against substituted ports.
**`Planaffe.IntegrationTests`** brings up Postgres with Testcontainers, because
the parts no substitute can vouch for are precisely the ones this product is
about — that two concurrent claims produce exactly one winner, that an expired
claim makes an issue selectable again, that readiness is evaluated as the vision
states it, that migrations apply, and that a waiting client is woken. The split
is by what a test needs rather than by what it covers, because that is the
distinction CI has to act on.

The frontend carries its own tests inside `src/web/`, and the CLI its own inside
`src/cli/`, each run by the CI job that builds it.

## One workflow, and it is the gate

`.github/workflows/ci.yml` runs on every push to `main`, every pull request and
on demand. There is no review step and no environment between a commit and a
release ([ADR 0001](./adr/0001-the-repository-is-a-trunk.md)), so that workflow
is the only thing standing between a mistake and the trunk: unit tests behind
`dotnet format whitespace`, integration tests on Testcontainers, the web build
with the performance budget of [`human-interface.md`](./human-interface.md)
held against what it wrote, the CLI build behind `gofmt`, the tests of the
workflow scripts, and the contract check that fails when the installation
serves a document other than the one checked in. The image is then started
once, against a Postgres of its own, and has to answer `/version` and serve the
web application before anything is pushed (`.github/scripts/smoke-image.sh`).
A trunk commit that passes all of them publishes the image to
`ghcr.io/datavisionzero/planaffe` under `:main` and under the commit, and never
under `:latest` — a stranger's installation upgrades into that, and the trunk
has no claim on it. A pull request builds the image and pushes nothing.

The jobs whose subject does not exist yet **skip rather than fail** — the
workflow was written whole before the four toolchains were, and a first job asks
for the one file each subject cannot exist without. Nothing has to come back and
enable them: `src/cli/go.mod` arriving with the CLI is what starts the Go job.

The image is built on two native runners, one per architecture, and a third job
merges their digests into the manifest index that carries the tags — so a pull
on an ARM machine gets the ARM image without anybody naming a platform.

Runs queue per ref: the trunk's one behind the other and never cancelled, a
pull request's replaced by its next push, and neither able to cancel the other.
Every job has a timeout, every action is pinned to a commit with its version in
a comment, and `.github/dependabot.yml` is what moves those pins and the
package manifests forward — as pull requests, through the same gate.

Whatever else stands in that directory is not a gate and blocks no commit.
`registry.yml` runs on a clock and takes away the `sha-` tags nobody can still
be pinned to, and the rule it applies is `.github/scripts/prune-registry.py`,
which is a file rather than a step so that it can be read and run against the
live registry without starting a workflow; a registry that does not answer for
a version that stays ends the run before anything is taken.
`vulnerabilities.yml` asks once a week whether the npm packages that reach the
browser or the NuGet packages of the solution have an advisory against them,
and a finding makes that run red and does nothing else.

`release.yml` runs on a `v*` tag, and a tag is the only thing that makes a
version: it is the one place `Directory.Build.props` and
`internal/version.Version` are told something other than `0.0.0-dev`
([ADR 0011](./adr/0011-the-api-carries-no-version-and-migrations-only-run-forward.md)).
It refuses a tag that is not semver, refuses a commit the gate never passed on
a push to `main`, starts the image once as CI does, publishes it under `:1.2.3`,
`:1.2` and `:latest` — `:1.2` only for the highest stable patch of its minor,
`:latest` only for the highest stable release of all, so that neither ever
moves backwards and a prerelease moves neither — cuts
`pa` for five platforms with their checksums, and creates the GitHub release
those hang on. Run again for a tag that already has one, it replaces the assets
and leaves the notes a maintainer may have written.

## What is deliberately not here

- **No second issue shape beyond the two that are declared.** A list returns the
  slim issue, a single read returns the complete one, and both are named types in
  the contract ([ADR 0012](./adr/0012-a-list-returns-a-slim-issue-and-only-a-single-issue-is-complete.md)).
- **No shared types across the three languages.** Settled in ADR 0004 and ADR
  0003; the contract is `docs/api/openapi.json` and it is checked.
- **No second read path and no second write path.** Every adapter — HTTP today,
  MCP — calls the same use cases.
- **No context split.** This is a single-context repository, and `src/` is laid
  out by layer rather than by bounded context.
- **No generated code checked in.** The two API clients are generated at build
  time; the document is the artifact, its output is not.
- **No prototypes on `main`.** Code that measures something not yet decided
  lives on its own branch and stays unmerged.
