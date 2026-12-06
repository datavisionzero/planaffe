import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes, useLocation } from "react-router";
import { afterEach, expect, it, vi } from "vitest";
import { SessionProvider } from "@/session/Session";
import { aProject, aUser, installInstance, renderAt } from "@/shared/testing";
import { ProjectSettingsView } from "./ProjectSettingsView";

afterEach(() => vi.unstubAllGlobals());

it("connects a GitLab repository and shows the webhook secret once", async () => {
  const repository = "https://gitlab.example.test/team/web";
  const connection = { id: "00000000-0000-4000-8000-000000000087", repository };
  let connected = false;
  const instance = installInstance({
    "GET /projects/PLAN/gitlab": () => connected ? [connection] : [],
    "POST /projects/PLAN/gitlab": () => { connected = true; return { ...connection, secret: "display-once" }; },
  });
  renderAt("/PLAN/settings/gitlab", <Routes><Route path="/:project/settings/*" element={<ProjectSettingsView />} /></Routes>);
  const user = userEvent.setup();
  await user.type(await screen.findByLabelText("GitLab project URL"), repository);
  await user.click(screen.getByRole("button", { name: "Connect repository" }));
  expect(await screen.findByText("display-once")).toBeVisible();
  expect(await instance.calls.find(call => call.method === "POST")!.json()).toEqual({ repository });
  await user.click(screen.getByRole("button", { name: "Hide secret" }));
  expect(screen.queryByText("display-once")).toBeNull();
  expect(screen.getByText(window.location.origin + "/hooks/gitlab/" + connection.id)).toBeVisible();
});

/** Where the click left the reader. */
function At() {
  return <span data-testid="at">{useLocation().pathname}</span>;
}

it("submits the project name and workflow switches", async () => {
  const changed = { ...aProject, name: "Planning", triage_required: true, review_required: true };
  const instance = installInstance({
    "GET /projects/PLAN": aProject,
    "GET /projects/PLAN/users": [],
    "PATCH /projects/PLAN": changed,
  });
  renderAt("/PLAN/settings/general", <SessionProvider value={{ me: aUser, signOut: vi.fn() }}><Routes><Route path="/:project/settings/*" element={<ProjectSettingsView />} /></Routes></SessionProvider>);
  const user = userEvent.setup();

  const name = await screen.findByLabelText("Name");
  await user.clear(name);
  await user.type(name, "Planning");
  await user.click(screen.getByLabelText("Require triage before agents take issues"));
  await user.click(screen.getByLabelText("Require review before issues are done"));
  await user.click(screen.getByRole("button", { name: "Save project" }));

  expect(await screen.findByRole("status")).toHaveTextContent("Saved.");
  const request = instance.calls.find((call) => call.method === "PATCH")!;
  expect(await request.json()).toEqual({ name: "Planning", triage_required: true, review_required: true });
});

// The screen sits under the project, so its own address is not a constant:
// the nav entries have to lead to `/PLAN/settings/…` and not to whatever the
// area currently is, plus an area.
it("moves between areas without growing the address", async () => {
  installInstance({ "GET /projects/PLAN": aProject, "GET /projects/PLAN/users": [] });
  renderAt(
    "/PLAN/settings/general",
    <SessionProvider value={{ me: aUser, signOut: vi.fn() }}>
      <Routes><Route path="/:project/settings/*" element={<ProjectSettingsView />} /></Routes>
      <At />
    </SessionProvider>,
  );
  const user = userEvent.setup();

  await user.click(await screen.findByRole("link", { name: "Members" }));

  expect(screen.getByTestId("at")).toHaveTextContent("/PLAN/settings/members");
  expect(await screen.findByRole("heading", { name: "Members" })).toBeInTheDocument();
});

// The instructions are a text on the project (`CONTEXT.md`, Instructions).
// They are written here, because since VISION 18 there is no document
// elsewhere to point at — and this is the one text that must follow project
// access and no second rule.
it("writes the text every agent is handed with every ticket", async () => {
  const instance = installInstance({
    "GET /projects/PLAN": { ...aProject, instructions: "Tests run with `just test`." },
    "GET /projects/PLAN/users": [],
    "PATCH /projects/PLAN": { ...aProject, instructions: "No dependency lands without asking." },
  });
  renderAt("/PLAN/settings/instructions", <SessionProvider value={{ me: aUser, signOut: vi.fn() }}><Routes><Route path="/:project/settings/*" element={<ProjectSettingsView />} /></Routes></SessionProvider>);
  const user = userEvent.setup();

  // What stands on the project is what the field opens with. By role, because
  // the section around it carries the same name.
  const field = await screen.findByRole("textbox", { name: "Instructions" });
  expect(field).toHaveValue("Tests run with `just test`.");

  await user.clear(field);
  await user.type(field, "No dependency lands without asking.");
  await user.click(screen.getByRole("button", { name: "Save instructions" }));

  expect(await screen.findByRole("status")).toHaveTextContent("Saved.");
  const request = instance.calls.find((call) => call.method === "PATCH")!;
  expect(await request.json()).toEqual({ instructions: "No dependency lands without asking." });
  expect(field).toHaveValue("No dependency lands without asking.");
});
