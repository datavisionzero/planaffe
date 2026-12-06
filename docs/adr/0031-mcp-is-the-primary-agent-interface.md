# MCP is the primary agent interface

A running agent connects to the instance over HTTPS, authorizes as a planaffe
agent, and discovers its tools and six workflows there. An instance serves
the exact skill files it was built with. Each workflow uses MCP tools and
resolves the project from the user's request or the checkout's project file.

This updates the CLI-first premise in [ADR 0003](0003-the-cli-is-go-not-a-second-dotnet-binary.md).
The Go CLI still ships for console users, scripts and local operations.
[ADR 0015](0015-a-token-is-an-agent-or-a-users-key-and-an-agent-is-never-an-administrator.md)
governs permissions on both interfaces. New agent operations are reviewed for
the MCP catalog and use the same handlers and guards as the HTTP API.
