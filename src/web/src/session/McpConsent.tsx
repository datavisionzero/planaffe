import { useEffect, useState } from "react";
import { type Me } from "@/api/client";
import { Button } from "@/components/ui/button";
import { AuthFrame } from "./SignIn";

type RequestDetails = {
  client_name: string;
  redirect_uri: string;
  agents: { id: string; name: string }[];
};

// This browser step belongs to the OAuth authorization endpoint. The server
// validates the registered callback on both the read and the decision.
async function consent<T>(query: string, approve?: boolean, agentId?: string): Promise<T> {
  const request = new Request(new URL("/oauth/consent" + query, window.location.origin), {
    method: approve === undefined ? "GET" : "POST",
    credentials: "same-origin",
    cache: "no-store",
    headers: approve === undefined ? { Accept: "application/json" } : {
      Accept: "application/json", "Content-Type": "application/json", "X-Planaffe-CSRF": "1",
    },
    body: approve === undefined ? undefined : JSON.stringify({ approve, agent_id: agentId || null }),
  });
  const result = await fetch(request);
  if (result.status === 401) {
    window.location.reload();
    throw new Error("Your session expired. Sign in again.");
  }
  if (!result.ok) {
    const problem = await result.json().catch(() => ({}));
    throw new Error(problem.error_description || problem.detail || "The instance could not authorize this request.");
  }
  return result.json();
}

export function McpConsent({ query, me }: { query: string; me: Me }) {
  const [details, setDetails] = useState<RequestDetails | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [agentId, setAgentId] = useState("");
  const [sending, setSending] = useState(false);

  useEffect(() => {
    let current = true;
    void consent<RequestDetails>(query)
      .then(result => { if (current) setDetails(result); })
      .catch((cause: Error) => { if (current) setError(cause.message); });
    return () => { current = false; };
  }, [query]);

  async function decide(approve: boolean) {
    setSending(true);
    setError(null);
    try {
      const result = await consent<{ redirect_uri: string }>(query, approve, agentId);
      window.location.replace(result.redirect_uri);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "The instance did not answer.");
      setSending(false);
    }
  }

  return <AuthFrame>
    <h1 className="text-xl font-semibold">Connect an MCP client</h1>
    {!details && !error && <p role="status">Checking the authorization request…</p>}
    {error && <p role="alert" className="text-destructive text-sm">{error}</p>}
    {details && <>
      <p className="text-sm">The client named <strong className="break-all"><bdi>{details.client_name}</bdi></strong> is
        requesting the full permissions of a planaffe agent owned by <strong>{me.name}</strong>.
        It can read and change issues, epics, releases and knowledge-base pages the agent can access.</p>
      <div className="space-y-1 text-sm">
        <p>After your decision, your browser will return to</p>
        <p className="break-all font-mono">{details.redirect_uri}</p>
      </div>
      <div className="space-y-2">
        <label htmlFor="mcp-agent" className="block text-sm font-medium">Agent</label>
        <select id="mcp-agent" className="border-input bg-background w-full rounded-md border p-2 text-sm"
          value={agentId} onChange={(e) => setAgentId(e.target.value)}>
          <option value="">Create a new agent for this connection</option>
          {details.agents.map(agent => <option key={agent.id} value={agent.id}>{agent.name}</option>)}
        </select>
        <p className="text-muted-foreground text-sm">Revoking this agent’s token disconnects clients using it.</p>
      </div>
      <div className="space-y-3">
        <Button type="button" className="w-full" disabled={sending} onClick={() => void decide(true)}>Allow access</Button>
        <Button type="button" className="w-full" variant="outline" disabled={sending} onClick={() => void decide(false)}>Deny access</Button>
      </div>
    </>}
  </AuthFrame>;
}
