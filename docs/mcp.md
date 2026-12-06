# Connect a remote MCP client

Use the instance's HTTPS URL with `/mcp` appended. For example, an instance
at `https://plan.example.org` serves MCP at `https://plan.example.org/mcp`.
The same planaffe container handles discovery, browser sign-in, authorization,
token renewal and tool calls.

## Connect

**Claude Desktop** — Open **Customize → Connectors → Add custom connector**,
enter the MCP URL and choose **Connect**. Use **Register automatically** if
asked how to register the OAuth client. Claude Desktop's remote connector
connects from Anthropic's servers and needs a publicly reachable HTTPS URL
on port 443. [Claude connector setup](https://support.claude.com/en/articles/11175166-get-started-with-custom-connectors-using-remote-mcp)

**Claude Code** — Add the URL and sign in. In an interactive session,
`/mcp` also provides the authentication action.

```sh
claude mcp add --transport http planaffe https://plan.example.org/mcp
claude mcp login planaffe
```

**Codex CLI** — Add the URL and follow the sign-in prompt. To start sign-in
again, run the second command.

```sh
codex mcp add planaffe --url https://plan.example.org/mcp
codex mcp login planaffe
```

Sign in on the planaffe page. Check the client name and callback address,
choose an existing agent you own or let planaffe create an agent, and select
**Allow access**. Each tool call uses that agent's project and space access.
Revoking or rotating its token disconnects the corresponding OAuth grants.
For independent revocation, use a separate agent for each connection.

## Instance setup

A public HTTPS installation configured as described in [the installation
guide](install.md) already serves MCP. The built-in authorization server
uses `PLANAFFE_PUBLIC_URL` as its canonical origin. With Compose, the
bare domain in `PLANAFFE_SITE_ADDRESS` also supplies that origin when the
public URL is unset. The plain HTTP trial has no remote OAuth endpoint.

To check discovery, request
`/.well-known/oauth-protected-resource/mcp`. The response names the
MCP URL as its resource and the public origin as its authorization server.
That origin serves `/.well-known/oauth-authorization-server`, including
registration, authorization, token and revocation endpoints. Clients use the
authorization code grant with PKCE S256. Access tokens last up to one hour,
and each refresh replaces the previous refresh token within a 30-day grant.

## Working through MCP

Call `read_me` to check the agent identity and `list_projects` to check its
visibility. Discover the tool names and argument schemas with `tools/list`.
For example, `create_issues` accepts
`{"project":"PLAN","issues":[{"title":"Document the rollout"}]}`.
To retry a write safely, include an `idempotency_key` on the first attempt
and reuse it with the same arguments. Send `if_match` on guarded edits to
catch concurrent changes. Waits are supported on the same operations as the
CLI and end when the connection is canceled or the requested wait expires.

Clients using revision `2026-07-28` can start with `server/discover` or call
a tool directly. Clients using `2025-11-25` start with `initialize`. The
server answers with JSON and holds no protocol sessions. A browser-originated
request must come from the configured public origin. Local CLI operations
such as keychain login and project-file setup belong to
the machine running the CLI. Human and administrator operations remain in
the web application and CLI.

The wire protocol and discovery rules follow the
[MCP specification](https://modelcontextprotocol.io/specification/2026-07-28)
and its [authorization model](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization).

## Discover and use agent skills

After authorization, a client on revision `2026-07-28` discovers
`resources` and `io.modelcontextprotocol/skills` in `server/discover`.
Call `skills/list` to see the six workflows. For a first read-only run,
select `planaffe-project-overview` and name a project. Its manifest is
available from `skills/get` and its Markdown from `resources/read`, both
with `uri: "skill://planaffe-project-overview/SKILL.md"`. Each manifest
includes the byte size and SHA-256 digest of the shipped file. Clients on
revision `2025-11-25` can list and read the files as ordinary resources.
See the [workflows and local loading option](skills.md) and the official
[Skills extension](https://skills.extensions.modelcontextprotocol.io/specification/beta/skills).

A remote connection has no checkout context. Read the local `.planaffe` or
use the project key the user supplies. Pass its optional repository label in
`repo` on `preview_next` and `take_next` during repository-scoped delivery.
Omit that filter for a whole-project overview. Code changes, checks, Git and
forge operations run in the agent's own environment.

## CLI workflows over MCP

| Workflow | MCP operations |
| --- | --- |
| Identity, project context and queue | `read_me`, `read_project`, `list_workspaces`, `read_standing`, `list_needs_you`, `preview_next`, `take_next` |
| Plan and deliver | Create related issues with `create_issues`. Use the issue, claim, blocker, question, comment, epic, label and release tools from `tools/list`. |
| Project cycles | `list_cycles`, `read_cycle`, `create_cycle`, `assign_cycle`, `start_cycle`, `finish_cycle`. Supply the project in `key`. To unplan issues, send `cycle: null` to `assign_cycle`. |
| Knowledge | List accessible spaces, search, then read or change pages by their space and path. |
| Assemble a project export | Read the version, project, labels and releases. Page through epics with `status: all` and issues with all six statuses. Read each epic, release and issue in full and include each issue's history. The caller writes the resulting document locally. |
| Sign in or disconnect | Use the MCP client's OAuth connection settings. Personal inbox, user credentials, and administration use the human identity in the web interface or CLI. |

## Existing external OAuth deployments

Installations with the five external-issuer variables from v0.17 continue
to use their configured issuer. To switch to built-in sign-in, remove
`PLANAFFE_MCP_ISSUER`, `PLANAFFE_MCP_INTROSPECTION_URL`,
`PLANAFFE_MCP_CLIENT_ID`, `PLANAFFE_MCP_CLIENT_SECRET` and
`PLANAFFE_MCP_SUBJECTS`, recreate the service, and reconnect the clients.
Select the previous agent during consent to retain its identity and history.
See the [external issuer setup for v0.17](https://github.com/datavisionzero/planaffe/blob/v0.17.0/docs/mcp.md)
when maintaining that configuration.
