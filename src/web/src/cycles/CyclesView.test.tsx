import { fireEvent, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes } from "react-router";
import { afterEach, expect, it, vi } from "vitest";
import { installInstance, renderAt } from "@/shared/testing";
import { CyclesView, CycleView } from "./CyclesView";

afterEach(() => vi.unstubAllGlobals());

it("creates a cycle and submits the individual carry decisions when finishing", async () => {
  const first = { id: "first", name: "December", status: "active", start_date: "2026-12-01", end_date: "2026-12-10" };
  const second = { ...first, name: "Next", id: "next", status: "planned" };
  const instance = installInstance({
    "GET /projects/PLAN/cycles": [second],
    "POST /projects/PLAN/cycles": { status: 201, body: first },
    "GET /projects/PLAN/cycles/first": { cycle: first, open: 2, done: 0, canceled: 0, issues: [
      { key: "PLAN-1", title: "Keep going", status: "in_progress" }, { key: "PLAN-2", title: "Reconsider", status: "todo" },
    ] },
    "POST /projects/PLAN/cycles/first/finish": { status: 204 },
  });
  renderAt("/PLAN/cycles", <Routes><Route path="/:project/cycles" element={<CyclesView />} /><Route path="/:project/cycles/:id" element={<CycleView />} /></Routes>);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("button", { name: "New cycle" }));
  await user.type(screen.getByLabelText("Name"), "December");
  fireEvent.change(screen.getByLabelText("Start date"), { target: { value: first.start_date } });
  fireEvent.change(screen.getByLabelText("End date"), { target: { value: first.end_date } });
  await user.click(screen.getByRole("button", { name: "Create cycle" }));
  await user.click(await screen.findByRole("button", { name: "Finish cycle" }));
  await user.selectOptions(await screen.findByLabelText("Successor"), second.id);
  await user.click(screen.getByLabelText("PLAN-1 · Keep going"));
  await user.click(screen.getByLabelText("Start the successor now"));
  await user.click(screen.getByRole("button", { name: "Confirm finish" }));
  const posted = await waitFor(() => {
    const request = instance.calls.find(call => call.url.endsWith("/first/finish"));
    expect(request).toBeDefined();
    return request!;
  });
  expect(await posted.json()).toEqual({ successor: second.id, start_successor: true, carry: ["PLAN-1"], unplan: ["PLAN-2"] });
});
