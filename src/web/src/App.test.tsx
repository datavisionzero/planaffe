import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { aUser, installInstance, renderAt } from "@/shared/testing";
import { App } from "./App";

afterEach(() => vi.unstubAllGlobals());

describe("the first paint", () => {
  // `docs/human-interface.md`: loading is a designed state, not a blank page.
  it("says what it is waiting for while it asks who the browser is", async () => {
    vi.stubGlobal("fetch", vi.fn(() => new Promise<Response>(() => undefined)));

    renderAt("/", <App />);

    expect(await screen.findByRole("status")).toHaveTextContent("Checking your session");
    expect(screen.getByRole("main")).toHaveAttribute("aria-busy");
  });
});

describe("sign-out", () => {
  it.each([
    ["connection loss", () => { throw new TypeError("Network error"); }, 204],
    ["server failure", () => ({ status: 503 }), 401],
    ["an unexpected success response", () => ({ status: 200, body: {} }), 204],
  ] as const)("allows retry after %s", async (_reason, fail, retryStatus) => {
    let attempts = 0;
    installInstance({
      "GET /me": aUser,
      "GET /projects": [],
      "DELETE /session": () => ++attempts === 1 ? fail() : { status: retryStatus },
    });
    const user = userEvent.setup();
    renderAt("/", <App />);
    await user.click(await screen.findByRole("button", { name: "Account: maintainer" }));
    await user.click(await screen.findByRole("menuitem", { name: "Sign out" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("This browser may still be signed in.");
    expect(screen.queryByLabelText("Password")).not.toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Retry sign-out" }));
    expect(await screen.findByLabelText("Password")).toBeInTheDocument();
    expect(attempts).toBe(2);
  });
});

it.each<[string | null, string]>([
  ["Workshop", "Workshop"],
  [null, "unnamed instance"],
])("shows the public sign-in title for %s", async (title, expected) => {
  const { calls } = installInstance({
    "GET /me": { status: 401 },
    "GET /instance/title": { title },
  });
  renderAt("/", <App />);

  expect(await screen.findByText(expected)).toBeVisible();
  expect(document.title).toBe(expected);
  expect(screen.getByRole("main")).not.toHaveTextContent("planaffe");
  expect(calls.some((request) => new URL(request.url).pathname === "/version")).toBe(false);
});
