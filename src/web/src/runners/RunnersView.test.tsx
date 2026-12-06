import { afterEach, expect, it, vi } from "vitest";
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { installInstance, renderAt } from "@/shared/testing";
import { RunnersView } from "./RunnersView";
import { RunnerSetup } from "./RunnerSetup";

afterEach(() => vi.unstubAllGlobals());

it("excludes offline slots and shows unreported usage separately from zero", async () => {
  const available = { id: "01", name: "Builder", agent: "Agent", driver: "codex", online: true, busy: false, last_seen: "2026-01-01T10:00:00Z" };
  const run = { id: "one", runner_id: "01", issue: "PLAN-1", title: "First build", driver: "codex", started: available.last_seen, outcome: "review", tokens: 0 };
  installInstance({ "GET /me/runners": { ready: 4, runners: [available, { ...available, id: "02", name: "Other", busy: true, online: false }],
    runs: [run, { ...run, id: "two", runner_id: "02", issue: "PLAN-2", tokens: null }] } });
  renderAt("/runners", <RunnersView />);
  expect(await screen.findByText("Available")).toBeVisible();
  expect(screen.getByText("Offline")).toBeVisible();
  expect(screen.getByText("Tokens unreported")).toBeVisible();
  expect(screen.getByText("0 tokens")).toBeVisible();
  await userEvent.selectOptions(screen.getByLabelText("Filter history by runner"), "01");
  expect(screen.queryByText("Tokens unreported")).toBeNull();
  expect(screen.getByRole("link", { name: /PLAN-1/ })).toHaveAttribute("href", "/PLAN/issues/1");
});

it("provides launch commands for each driver and shell", async () => {
  renderAt("/runners/setup", <RunnerSetup />);
  for (const id of ["codex", "claude", "antigravity", "opencode"]) {
    await userEvent.selectOptions(screen.getByLabelText("Coding CLI"), id);
    expect(screen.getByText("pa watch --name " + id + "-01 --config runner.toml --driver " + id)).toBeVisible();
  }
  await userEvent.selectOptions(screen.getByLabelText("Shell"), "pwsh");
  expect(screen.getByText(/Read-Host/)).toBeVisible();
});
