import { useState } from "react";
import { renderHook, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, it, vi } from "vitest";
import { useLocation } from "react-router";
import { aProject, installInstance, renderAt } from "@/shared/testing";
import { ProjectChooser } from "./ProjectSwitcher";
import { useRecentProjects } from "./useRecentProjects";

const workspace = { id: "0199a000-0000-7000-8000-000000000010", name: "Products", description: null };
const projects = [
  { ...aProject, workspace_id: workspace.id },
  { ...aProject, key: "LOG", name: "logaffe", workspace_id: workspace.id },
  { ...aProject, key: "WEB", name: "Website", workspace_id: null },
];

function Picker({ administrator = false }: { administrator?: boolean }) {
  const [open, setOpen] = useState(true);
  const location = useLocation();
  return (
    <>
      <output aria-label="Location">{location.pathname}{location.search}</output>
      {open && <ProjectChooser projects={{ at: "known", projects }} current={projects[0]} viewPath="in-progress"
        onOpenChange={setOpen} reload={vi.fn()} recentKeys={["LOG", "PRIVATE", "PLAN"]} administrator={administrator} />}
    </>
  );
}

function setup(administrator = false) {
  installInstance({ "GET /workspaces": [workspace] });
  renderAt("/PLAN/in-progress", <Picker administrator={administrator} />);
  return userEvent.setup();
}

it("puts accessible recent projects first, followed by the remaining choices without duplicates", async () => {
  setup();
  const options = within(screen.getByRole("listbox")).getAllByRole("option");
  expect(options).toHaveLength(3);
  expect(options[0]).toHaveTextContent("logaffe");
  expect(options[1]).toHaveTextContent("planaffe");
  expect(options[2]).toHaveTextContent("Website");
  expect(options[1]).toHaveAttribute("aria-current", "true");
  expect(screen.getByText("Recently opened")).toBeInTheDocument();
  expect(screen.getByText("More projects")).toBeInTheDocument();
  expect(screen.queryByText("PRIVATE")).not.toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "New workspace" })).not.toBeInTheDocument();
  await screen.findByRole("button", { name: /Products/ });
});

it("searches all visible names, keys and workspaces, and keeps the view when opening a keyboard result", async () => {
  const user = setup();
  const search = screen.getByRole("combobox", { name: "Search projects" });
  expect(search).toHaveFocus();
  expect(search).toHaveAttribute("autocomplete", "off");
  expect(search).toHaveAttribute("data-protonpass-ignore", "true");
  await screen.findByRole("button", { name: /Products/ });
  await user.type(search, "Products");
  const list = within(screen.getByRole("listbox"));
  expect(list.getAllByRole("option")).toHaveLength(2);
  expect(list.getByRole("option", { name: /logaffe/ })).toHaveAttribute("aria-selected", "true");
  await user.keyboard("{ArrowDown}");
  expect(list.getByRole("option", { name: /planaffe/ })).toHaveAttribute("aria-selected", "true");
  await user.clear(search);
  await user.type(search, "WEB{Enter}");
  expect(screen.getByLabelText("Location")).toHaveTextContent("/WEB/in-progress");
  expect(screen.queryByRole("listbox")).not.toBeInTheDocument();
});

it("scopes a search, clears it when switching workspaces, and links to the scoped overview", async () => {
  const user = setup();
  const search = screen.getByRole("combobox", { name: "Search projects" });
  await user.click(await screen.findByRole("button", { name: /No workspace/ }));
  expect(search).toHaveFocus();
  const list = within(screen.getByRole("listbox"));
  expect(list.getAllByRole("option")).toHaveLength(1);
  await user.type(search, "missing");
  expect(screen.getByText("No matching projects")).toBeInTheDocument();
  await user.selectOptions(screen.getByRole("combobox", { name: "Project scope" }), workspace.id);
  expect(search).toHaveValue("");
  expect(list.getAllByRole("option")).toHaveLength(2);
  await user.click(screen.getByRole("button", { name: "Workspace overview" }));
  expect(screen.getByLabelText("Location")).toHaveTextContent("/projects?workspace=" + workspace.id);
});

it("offers the administrator the workspace creation form", async () => {
  const user = setup(true);
  await user.click(screen.getByRole("button", { name: "New workspace" }));
  expect(screen.getByLabelText("Location")).toHaveTextContent("/projects?new-workspace=1");
});

it("keeps the original address when reopening the current project", async () => {
  const url = "/PLAN/issues?layout=board&status=todo";
  installInstance({ "GET /workspaces": [workspace] });
  renderAt(url, <Picker />);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("option", { name: /planaffe/ }));
  expect(screen.getByLabelText("Location")).toHaveTextContent(url);
  expect(screen.queryByRole("listbox")).not.toBeInTheDocument();
});

it("persists most recent distinct visits and scopes them to the signed-in user", () => {
  type Visit = { user: string; project?: string };
  const visits = renderHook(({ user, project }: Visit) => useRecentProjects(user, project), {
    initialProps: { user: "one", project: "PLAN" } as Visit,
  });
  visits.rerender({ user: "one", project: "LOG" });
  visits.rerender({ user: "one", project: "PLAN" });
  expect(visits.result.current).toEqual(["PLAN", "LOG"]);
  visits.rerender({ user: "two" });
  expect(visits.result.current).toEqual([]);
  visits.unmount();
  const restored = renderHook(() => useRecentProjects("one", undefined));
  expect(restored.result.current).toEqual(["PLAN", "LOG"]);
});
