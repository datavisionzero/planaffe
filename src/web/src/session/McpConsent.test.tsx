import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { App } from "@/App";
import { aUser, installInstance, renderAt } from "@/shared/testing";

afterEach(() => vi.unstubAllGlobals());

describe("MCP consent", () => {
  it("preserves the authorization request through sign-in and waits for an explicit decision", async () => {
    let signedIn = false;
    const { calls } = installInstance({
      "GET /me": () => signedIn ? aUser : { status: 401 },
      "POST /session": () => { signedIn = true; return { status: 204 }; },
      "GET /oauth/consent": {
        client_name: "MCP client", redirect_uri: "https://client.example.org/callback",
        agents: [{ id: "agent-id", name: "existing agent" }],
      },
      "POST /oauth/consent": { status: 400, body: { error_description: "The agent was revoked." } },
    });

    renderAt("/oauth/approve?state=client-state", <App />);
    const user = userEvent.setup();
    await user.type(await screen.findByLabelText("Email"), "maintainer@example.test");
    await user.type(screen.getByLabelText("Password"), "a long first password");
    await user.click(screen.getByRole("button", { name: "Sign in" }));

    expect(await screen.findByText("MCP client")).toBeInTheDocument();
    expect(screen.getByText("https://client.example.org/callback")).toBeInTheDocument();
    expect(calls.filter(call => new URL(call.url).pathname === "/oauth/consent")).toHaveLength(1);
    expect(screen.getByRole("button", { name: "Deny access" })).toBeEnabled();

    await user.selectOptions(screen.getByLabelText("Agent"), "agent-id");
    await user.click(screen.getByRole("button", { name: "Allow access" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("The agent was revoked.");
    const decision = calls.at(-1)!;
    expect(new URL(decision.url).search).toBe("?state=client-state");
    expect(decision.headers.get("X-Planaffe-CSRF")).toBe("1");
    expect(await decision.json()).toEqual({ approve: true, agent_id: "agent-id" });
  });
});
