# planaffe

A lean, self-hosted issue tracker for software development in the agentic age.
Humans work in a web interface. Agents connect over MCP
to take the next workable issue and claim it in one atomic operation.

It is opinionated on purpose: few fields, one fixed workflow, no configuration.
See [VISION.md](VISION.md) for what planaffe is and, just as importantly, what it
deliberately is not.

## Who it is for

Solo developers and small teams who host their own tools and get most of their
implementation work done with AI agents. Whoever uses `git`, `gh` and a coding
agent every day should feel at home; enterprise portfolio management and
helpdesk work are not what this is for.

## Status

**Before 1.0, and released.** Tagged versions are published as
[GitHub releases](https://github.com/datavisionzero/planaffe/releases), with
the image under `ghcr.io/datavisionzero/planaffe` and the `pa` binaries;
`:latest` is the newest stable one. The product is being built in three cuts
([ADR 0009](docs/adr/0009-the-mvp-is-built-in-three-cuts.md)), and all three
are standing:

- **Cut one, the backend**, exists and is tested against a real Postgres: users,
  agents and tokens; projects and labels; issues with their bulk create, the
  two shapes, the guarded change and the edges; the claim, its expiry and its
  takeover; `next`; close, review, reopen and parking; comments, questions and
  the history; epics; soft deletion with the purge; the `Idempotency-Key`.
- **Cut two, unattended operation**: sub-issues and the recursive blocker-chain
  rule, `--wait` on `LISTEN`/`NOTIFY` for `next`, for a question's answer and
  for the paginated `needs-you` list, releases, full-text search, the agent
  metadata back channel, bulk changes, and `pa export --json`. The CLI (`pa`)
  covers all of it, and so do the container image and the Compose file.
- **Cut three, the interface for humans**: every screen of the matrix in
  [`docs/human-interface.md`](docs/human-interface.md) is built — the shell with
  its project switcher, command palette and shortcuts, the shared issue list
  with its filters in the URL, the issue, epic and release screens, needs-you,
  labels, and the three administration areas. Bulk changes, export and the
  waiting operations are available through the programmatic interfaces.

The console signs in through a browser: `pa login` runs the device-code flow —
a short code in the terminal, confirmed in a browser on any machine — and keeps
the user token it collects in the operating system's keychain
([ADR 0025](docs/adr/0025-the-console-signs-in-through-a-browser-and-keeps-a-user-token.md)).
An agent still receives its token in `PLANAFFE_TOKEN`, which keeps precedence.

What is left is not a missing area but the polish inside one: the screens are
sharpened ticket by ticket until 1.0 is worth publishing.

The contract is [`docs/api/openapi.json`](docs/api/openapi.json), captured from
a running instance and checked in; [`docs/api.md`](docs/api.md) describes it in
prose and [`docs/storage.md`](docs/storage.md) what it stands on.

## Running it

**Have your agent do it.** Give it this address and nothing else:

```
https://github.com/datavisionzero/planaffe/blob/main/docs/install.md
```

[`docs/install.md`](docs/install.md) is a sequence from nothing to the first
ticket, written for an agent to execute: one command per step, the output that
means it worked, and the condition under which it stops and asks you. The three
things only a person can decide — the administrator's email, a password, DNS —
are marked as exactly that. The certificate is not among them: Caddy stands in
front of the instance and fetches and renews it for whatever domain
`PLANAFFE_SITE_ADDRESS` names. It names no agent and no harness.

Or type it yourself. It is two commands:

```sh
cp deploy/.env.example deploy/.env      # set POSTGRES_PASSWORD and the three bootstrap values
docker compose -f deploy/docker-compose.yml up -d
```

The instance applies its own migrations and, on the first start, creates the
first administrator and their token from `PLANAFFE_BOOTSTRAP_ADMIN`,
`PLANAFFE_BOOTSTRAP_EMAIL` and `PLANAFFE_BOOTSTRAP_TOKEN`. From there, `pa init`
connects a repository to the instance and `pa issue create` is the fifth minute;
[`docs/cli.md`](docs/cli.md) has the CLI and
[`docs/operations.md`](docs/operations.md) every variable, the upgrade and the
backup.

## Run a coding agent on your computer

Set `PLANAFFE_URL` and an agent's `PLANAFFE_TOKEN`. Use a runner configuration
to take work across projects, or start in an existing project checkout.

```sh
pa watch --config runner.toml -- codex exec --sandbox workspace-write -
pa watch --once -- codex exec --sandbox workspace-write -
```

The runner waits for a ready issue, claims it and gives the local command
the complete issue. Its result goes to review or becomes a question in
**Needs you**. Omit `--once` to keep taking work. See the
[local runner setup](docs/cli.md#local-runner) for the configuration file, other commands
and recovery after an interrupted run.

## Remote MCP

Connect an OAuth-capable MCP client to the instance at `https://plan.example.org/mcp`.
The server runs in the API container and works with the same issues, claims,
epics, releases and knowledge base as the CLI. Enter the URL in Claude Desktop,
Claude Code or Codex, sign in with planaffe, and approve the connection. [Remote MCP setup](docs/mcp.md)

## Agent skills

Six optional [agent skills](docs/skills.md) cover a read-only project overview
with a next-step recommendation, planning an epic into issues, answering open
questions together with a user, and delivery through implementation, commits
and merge — of a whole epic, of the next workable issue, or of the ready issues
that belong to no epic. Compatible MCP clients discover them from the connected
instance. The workflows use the instance's tools directly.

## Working on it

The .NET 10 SDK and Docker for the server, Node 24 for the web application in
`src/web`, and Go at the version `src/cli/go.mod` names for the CLI. The
integration tests bring up their own Postgres with Testcontainers; the unit
tests need nothing installed.

```
dotnet build Planaffe.slnx
dotnet test tests/Planaffe.UnitTests
dotnet test tests/Planaffe.IntegrationTests
(cd src/web && npm ci && npm run test)
(cd src/cli && go generate ./... && go test ./...)
```

[`docs/codebase.md`](docs/codebase.md) says where everything lives and which way
the dependencies point; [`docs/adr/`](docs/adr/) holds the decisions;
[`CONTEXT.md`](CONTEXT.md) is the language the code, the contract and the CLI
speak. Contributions arrive as pull requests from forks
([`CLAUDE.md`](CLAUDE.md) has the house rules).

## Security

planaffe is meant to be reachable by the agents and people that use it, over the
network. To report a vulnerability, see [SECURITY.md](SECURITY.md).

## License

planaffe is released under the MIT License. See [LICENSE](LICENSE).

## Trademark

"planaffe" is a trademark of datavisionzero. The MIT License covers the source
code and grants no rights to the project name or logo. Forks and derivative
works are welcome, but please distribute them under a different name so that
users can tell whose software they are running.
