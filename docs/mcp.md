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
such as keychain login, skill installation and project-file setup belong to
the machine running the CLI. Human and administrator operations remain in
the web application and CLI.

The wire protocol and discovery rules follow the
[MCP specification](https://modelcontextprotocol.io/specification/2026-07-28)
and its [authorization model](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization).

## Existing external OAuth deployments

Installations with the five external-issuer variables from v0.17 continue
to use their configured issuer. To switch to built-in sign-in, remove
`PLANAFFE_MCP_ISSUER`, `PLANAFFE_MCP_INTROSPECTION_URL`,
`PLANAFFE_MCP_CLIENT_ID`, `PLANAFFE_MCP_CLIENT_SECRET` and
`PLANAFFE_MCP_SUBJECTS`, recreate the service, and reconnect the clients.
Select the previous agent during consent to retain its identity and history.
See the [external issuer setup for v0.17](https://github.com/datavisionzero/planaffe/blob/v0.17.0/docs/mcp.md)
when maintaining that configuration.
