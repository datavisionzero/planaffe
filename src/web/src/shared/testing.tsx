import { render } from "@testing-library/react";
import type { ReactElement } from "react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { vi } from "vitest";
import { ThemeProvider } from "@/components/theme-provider";
import { TooltipProvider } from "@/components/ui/tooltip";
import { forgetLabels } from "@/projects/useLabels";
import { SessionProvider } from "@/session/Session";
import { AttentionContext } from "@/shell/attention";

/**
 * An instance to stand in front of the generated client: a route table of
 * `METHOD /path` to what it answers. The sample project starts with no cycles.
 * Other routes not listed answer 404 with a
 * problem document, the way the real one would. A route may answer with a
 * promise, for a test that holds one read back while another overtakes it.
 */
export type Answer = { status?: number; body?: unknown } | Record<string, unknown> | unknown[];
export type Route = Answer | ((request: Request) => Answer | Promise<Answer>);

export function installInstance(routes: Record<string, Route>) {
  const calls: Request[] = [];

  // A new instance is a new label set; the shared one outlives a test
  // otherwise, and the next one reads answers this one gave.
  forgetLabels();

  const fetch = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = input instanceof Request ? input : new Request(input, init);
    calls.push(request);

    const url = new URL(request.url);
    const route = `${request.method} ${url.pathname}`;
    // The sample project starts with optional planning periods empty.
    const answer = routes[route] ?? (route === "GET /projects/PLAN/cycles" ? [] : undefined);

    if (answer === undefined) {
      return problem(404, `no route ${route}`);
    }

    const resolved = await (typeof answer === "function" ? answer(request) : answer);
    const { status, body } = isEnvelope(resolved) ? resolved : { status: 200, body: resolved };

    return new Response(body === undefined ? null : JSON.stringify(body), {
      status: status ?? 200,
      headers: { "content-type": "application/json" },
    });
  });

  vi.stubGlobal("fetch", fetch);

  return { calls, fetch };
}

function isEnvelope(value: unknown): value is { status?: number; body?: unknown } {
  return typeof value === "object" && value !== null && ("status" in value || "body" in value) && !("key" in value);
}

export function problem(status: number, detail: string): Response {
  return new Response(JSON.stringify({ type: "about:blank", title: "refused", status, detail }), {
    status,
    headers: { "content-type": "application/problem+json" },
  });
}

export function renderAt(path: string, element: ReactElement) {
  const router = createMemoryRouter([{ path: "*", element }], { initialEntries: [path] });
  return render(
    <ThemeProvider storageKey="test.theme">
      <TooltipProvider>
        <SessionProvider value={{ me: aUser, signOut: () => undefined }}>
          <AttentionContext.Provider value={{ needsYou: null, inProgress: null, pulse: 0, issuesPulse: 0 }}>
            <RouterProvider router={router} />
          </AttentionContext.Provider>
        </SessionProvider>
      </TooltipProvider>
    </ThemeProvider>,
  );
}

export const aUser = {
  id: "0199a000-0000-7000-8000-000000000001",
  kind: "user" as const,
  name: "maintainer",
  administrator: true,
  email: "maintainer@example.test",
  owner: null,
  token: { prefix: "pa_abcd", created_at: "2026-09-02T10:00:00Z" },
  metadata: null,
  metadata_reported_at: null,
  deletion_grace_days: 7,
};

export const aProject = {
  key: "PLAN",
  name: "planaffe",
  triage_required: false,
  review_required: false,
  instructions: null,
  created_at: "2026-09-02T10:00:00Z",
  updated_at: "2026-09-02T10:00:00Z",
};

export const aSpace = {
  name: "handbook",
  title: "The company handbook",
  closed_to_agents: false,
  author: { id: aUser.id, kind: "user" as const, name: aUser.name },
  created_at: "2026-09-02T10:00:00Z",
  updated_at: "2026-09-02T10:00:00Z",
  deleted_at: null,
};

/**
 * A page of a space, from its address: the slug, the parent and the depth are
 * what the address already says (ADR 0028), so a test writes the address and
 * not the same thing four times.
 */
/**
 * One hit of the knowledge base's search, as `GET /pages` answers it: where
 * the page stands, and the excerpt in pieces with a flag each.
 */
export function aHit(
  path: string,
  title: string,
  excerpt: { text: string; hit: boolean }[],
  space = aSpace,
  trail: { path: string; title: string }[] = [],
) {
  return { path, space: space.name, space_title: space.title, title, trail, excerpt };
}

export function aPage(path: string, title: string, space = aSpace.name) {
  const segments = path.split("/");

  return {
    path,
    space,
    slug: segments[segments.length - 1]!,
    parent: segments.length > 1 ? segments.slice(0, -1).join("/") : null,
    depth: segments.length - 1,
    title,
    body: "",
    author: { id: aUser.id, kind: "user" as const, name: aUser.name },
    updated_by: { id: aUser.id, kind: "user" as const, name: aUser.name },
    created_at: "2026-09-02T10:00:00Z",
    updated_at: "2026-09-02T10:00:00Z",
  };
}
