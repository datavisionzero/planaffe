# Connect a remote MCP client

The API container serves MCP at `/mcp` over HTTPS. Each connection acts as a
planaffe agent. Its owner determines the projects it can see. Spaces closed
to agents stay hidden. The endpoint is disabled until OAuth is configured.

## Configure the authorization server

Use an OAuth authorization server with authorization server metadata (RFC 8414)
or OpenID Connect discovery, authorization code with PKCE S256, resource
indicators (RFC 8707) and token introspection (RFC 7662).

1. Register the exact public MCP URL, including `/mcp`, as the resource.
   Define the delegated scope `planaffe:mcp` for it.
2. Register the MCP client with its exact callback URI, or configure the
   issuer to accept Client ID Metadata Documents for compatible clients. Enable
   the authorization code grant and require S256. Grant the scope only to
   the intended clients and users. Configure consent and refresh token rotation
   at the issuer if refresh tokens are issued.
3. Register a confidential client for the planaffe server to introspect tokens
   using `client_secret_basic`. The introspection response for an authorized
   access token must contain `active: true`, `token_type: Bearer`, the exact
   issuer in `iss`, a stable user subject in `sub`, the MCP URL in `aud`, an
   unexpired Unix timestamp in `exp`, and `planaffe:mcp` in the space-separated
   `scope`. The server also honors `nbf`. Configure claim mappers to include
   the subject and audience in introspection where necessary. Refresh tokens
   must never introspect as valid bearer access tokens for this resource.

For example, on Keycloak 26.8.2 the flow works with the
`resource-indicators` feature enabled. Set the resource client's ID and its
Resource URL to the full MCP URL. On the public MCP client, enable Standard
Flow, select S256, attach the optional `planaffe:mcp` scope and configure
audience and subject mappers to include their claims in token introspection.
Use the confidential resource client's credentials for introspection.

## Bind an identity and enable MCP

As the intended owner, create an agent in planaffe or choose an existing one.
Find its current token ID under `token.id` in `pa agent list --json`.
The ID is a UUID. The token secret is unnecessary for MCP.

In `deploy/.env`, set `PLANAFFE_SITE_ADDRESS` to the public hostname and
`PLANAFFE_PUBLIC_URL` to its HTTPS origin. Set all five `PLANAFFE_MCP_*`
variables shown in the example environment file. Set `ISSUER` to the exact
issuer identifier, `INTROSPECTION_URL` to its introspection endpoint, and
`CLIENT_ID` and `CLIENT_SECRET` to the server's introspection credentials.
`PLANAFFE_MCP_SUBJECTS` is a JSON object mapping each issuer subject to the
current token ID of the intended agent. For example, replace both placeholders
in the following line with values from your issuer and instance.

```dotenv
PLANAFFE_MCP_SUBJECTS='{"<issuer subject>":"<agent token UUID>"}'
```

Recreate the service to apply the settings.

```sh
docker compose -f deploy/docker-compose.yml up -d
curl -fsS https://plan.example.org/.well-known/oauth-protected-resource/mcp
```

The metadata must name your public MCP URL and issuer. A request to `/mcp`
without credentials should receive HTTP 401 with a Bearer challenge containing
`resource_metadata`. Revoking the agent token or disabling its owner takes
effect on the next request. After rotating a token, update the binding to the
new token ID and recreate the service.

## Connect and verify

In the MCP client, choose **Streamable HTTP**, enter the public MCP URL and
select OAuth. If using a pre-registered client, enter that client's ID and
its credentials as appropriate. The client discovers the issuer, opens its
sign-in page, and requests `planaffe:mcp` for the MCP resource. The
introspection credentials stay on the planaffe server.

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
