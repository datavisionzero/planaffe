import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes, useLocation } from "react-router";
import { afterEach, expect, it, vi } from "vitest";
import { ProjectsContext } from "@/projects/context";
import { WorkspaceContext } from "@/projects/useWorkspaces";
import { aProject, installInstance, renderAt } from "@/shared/testing";
import { InboxView } from "./InboxView";

afterEach(() => vi.unstubAllGlobals());

it("filters by workspace and project, and opens an unread answered question at its answer", async () => {
  const question = "cbd2b1d5-2710-4ba7-8a67-75d032f46fda";
  const entry = "19f426be-6173-42de-abbb-941606f9c2de";
  const workspace = { id: "4f491ace-985f-4d60-adab-be720ff795cf", name: "Products", description: null };
  const calls = installInstance({
    "GET /me/inbox": {
      items: [{ id: entry, project: "PLAN", project_name: "planaffe", issue_number: 4, title: "Test a build",
        question_id: question, question: "Which build?", answered: true, read: false }],
      next_cursor: null, has_more: false, total: 1,
    },
    [`PUT /me/inbox/${entry}/read`]: { status: 204 },
  }).calls;
  const user = userEvent.setup();
  function Destination() { const at = useLocation(); return <p>{at.pathname}{at.hash}</p>; }
  renderAt("/inbox", <ProjectsContext.Provider value={{ projects: { at: "known", projects: [
    { ...aProject, group_id: workspace.id, workspace_id: workspace.id },
    { ...aProject, key: "DOC", name: "Docs", group_id: null, workspace_id: null },
  ] }, reload: vi.fn() }}>
    <WorkspaceContext.Provider value={{ workspaces: [workspace], loading: false, failed: false, ensure: vi.fn(), reload: vi.fn() }}>
      <Routes><Route path="/inbox" element={<InboxView />} /><Route path="/:project/issues/:number" element={<Destination />} /></Routes>
    </WorkspaceContext.Provider>
  </ProjectsContext.Provider>);
  await user.selectOptions(await screen.findByLabelText("Workspace"), workspace.id);
  expect(screen.queryByRole("option", { name: /DOC · Docs/ })).toBeNull();
  await user.selectOptions(screen.getByLabelText("Project"), "PLAN");
  await waitFor(() => expect(calls.some(r => {
    const url = new URL(r.url);
    return url.searchParams.get("project") === "PLAN" && url.searchParams.get("workspace") === workspace.id;
  })).toBe(true));
  const link = await screen.findByRole("link", { name: /Answered · Unread.*Which build/ });
  expect(link).toHaveAttribute("href", `/PLAN/issues/4#question-${question}`);
  await user.click(link);
  expect(await screen.findByText(`/PLAN/issues/4#question-${question}`)).toBeVisible();
  expect(calls.filter(r => r.method === "PUT")).toHaveLength(1);
});
