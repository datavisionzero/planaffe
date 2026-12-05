# Project navigation, issue boards and cycles

Product plan agreed on 2026-12-05, informed by **It's a Plan**. The delivery order is a monochrome shell with a prominent workspace selector, an issue board accessible from epics, then optional project cycles. React remains the web client and the .NET application owns the workflow. [Reference homepage][home] · [Reference repository][upstream] · [planaffe vision](../../VISION.md)

The implementation uses native browser drag and drop on desktop and a card action menu on keyboard and touch. Both use the same guarded .NET actions. The workspace API and CLI keep the previous project-group spellings as aliases. Finished cycles preserve status counts and resolve titles through the live issue. A deleted issue appears as an unnamed entry.

## What is worth borrowing

| In It's a Plan | What the user can do | Proposed place in planaffe |
| --- | --- | --- |
| Workspace switcher | See the current context and narrow the project choice. The reference also attaches roles and settings to a workspace. | Rename the existing project group to **workspace** and show it beside the current project. [Switcher][switcher] · [ADR 0030][groups] |
| Work items | Look at the same issues in different layouts. On the board, scan status columns and move a card. | Add **List / Board** to **All issues**. Both layouts open the same issue and share filters. [Reference board][flat] · [Current views][views] |
| Cycles | See a project's work for a bounded period, finish a running cycle, and transfer unfinished issues to another period or leave them unplanned. | Offer optional project cycles and a cycle-filtered issue view. [Cycle lifecycle][cycles] · [Transfer dialog][transfer] |
| Initiatives | Open a project goal, read its description, inspect linked issues and progress. The reference also tracks an owner, dates, priority and health. | Use the existing epic for shared context and progress. Add a direct route from an epic to its filtered board. [Initiative model][initiative] · [Current epic detail][epic] |
| Inbox | Read personal notifications about assignments, mentions, comments and changes. Read and snoozed states belong to the recipient. | Add a personal inbox across accessible projects after board and cycle work. Start with assignments and questions. [Reference inbox][inbox] |
| AI Team | Schedule agent work and connect steps in a workflow. The reference lists schedules in Community and workflows in paid editions. | Defer until there is a concrete job the existing agent CLI and wait mechanism cannot cover. [Reference edition table][upstream] · [Agent wake-up research](waking-agents-and-triggers.md) |

## Monochrome shell and project selection

The follow-up to the reference screenshot places the switcher in the desktop
sidebar header. A two-column flyout opens to its right with workspaces on the
left and a searchable project list on the right. **Recent** reflects visits by
the signed-in account on this browser. The phone layout puts the same control
in the top bar and uses a compact workspace selector.

The public board screenshot shows a dark canvas, a slightly lighter sidebar and cards, and a narrow strip for the active view and filters. A column's title and count line up above the issue titles. The screen still uses colour for selected cards, labels and status. The reference design guide describes a corresponding light theme. This gives us a more precise target than simply turning down saturation. [Board screenshot][screen] · [Design guide][design]

Use neutral greys for the page, sidebar, cards, buttons and selected navigation in both themes. Give the issue title the strongest weight on a card, its key a quieter monospace line, and the claim holder and priority a compact place below. Keep a visible focus ring and pair status and attention colours with a label or icon. Start with planaffe's existing IBM Plex, Tailwind tokens and Base UI components. Today the shared theme includes warm surfaces and a teal brand token used by links and navigation. Review the project overview, issue list, board and issue detail together at desktop and phone widths. A keyboard user should be able to identify the active view, focused card and available action in both themes. [Current tokens][tokens] · [ADR 0017][ui]

In the header, show the workspace alongside the current project name and key. Opening that control focuses the searchable switcher, where users can see all workspaces or find projects with no workspace. Switching projects preserves the current view. An issue link opened directly shows its project and workspace. On a phone, the same control opens above the single-column view. Preserve the overview's attention ordering and indicators for collapsed workspaces. [Current navigation](../human-interface.md#project-selection-and-groups) · [Shell decision][shell]

Selecting a workspace keeps the switcher open and narrows its project list. Selecting a project then opens it in the current view. For example, someone switching from one project's board to another's arrives directly on the second board. A separate link in the switcher opens the selected workspace's project overview.

**Workspace** is the agreed name for today's *project group*. Each project can belong to one workspace or stand on its own. Project access determines which projects and counts a user sees. A knowledge-base space stays independent. The rename supersedes the terminology in ADR 0030 and preserves its rules for navigation and access. Plan the HTTP and CLI migration together, preserving group IDs and existing links. Check the switcher with an administrator, a user with access to one project in a workspace, and a user whose only project has no workspace. [Glossary](../../CONTEXT.md) · [ADR 0030][groups] · [Knowledge base decision][spaces]

## The issue board

**Opening All issues.** On a user's first visit to a project, open the list. On later visits through the navigation, restore that user's last choice of list or board for that project. A link that specifies a layout opens that layout even when the recipient prefers the other one.

**Opening a card.** On desktop, open the issue in a right-hand detail panel and preserve the board's scroll position. Escape closes the panel and returns focus to the card. On a phone, or when someone follows a direct issue link, open the full issue page.

**Using the board on a phone.** Show one status column at a time with full-width cards. Above the cards, show the selected status and its filtered issue count, for example **Review · 4**. Tapping it lists all six statuses with their filtered counts. Selecting a status opens that column directly and preserves the filters. To move an issue, use the action in its card menu.

**Creating from the board.** Prefill the epic and cycle when the active filters identify a single value for each respective field. Show those choices in the form so the user can change them. The add action in Backlog or Todo also selects that column's status. After saving, the new card appears in its status column if the issue matches the current filters.

**Closed columns.** Start with **Done** and **Canceled** collapsed. Each header shows the status and the number of matching issues and accepts drops for permitted transitions. Expanding it reveals its cards. A user can close an issue from the card menu as well.

Open **All issues**, choose **Board**, filter by epic, and share the URL. The recipient should see the same project, layout and filters within their access. Column headings follow the six existing statuses. Counts describe the filtered set, including issues beyond the first page. Keep the existing sort within each column. A board position carries no scheduling priority. The board works for projects that never adopt cycles. This delivers the lightweight board already envisaged in VISION §15.1 and extends the current human-interface specification, which explicitly describes an interface without a board. [Vision](../../VISION.md) · [Human interface](../human-interface.md) · [Slim issue lists][slim]

A drop requests one of the acts a user can already perform. Show the act on the target and in a keyboard- and touch-accessible card menu. The following examples use the current contract. [Transition table](../api.md#the-acts-on-an-issue) · [ADR 0016][acts] · [ADR 0014][review]

| Gesture | Meaning to the person moving the issue |
| --- | --- |
| Backlog ↔ Todo on an unclaimed issue | Park or unpark. These are the two ordinary status edits. |
| Todo → In progress | Claim the issue as the signed-in user. Show the holder on the card. A drag must never silently force a claim. |
| In progress → Todo | Release the claim. Show whose claim is being released. |
| In progress → Review | Hand in the work using the existing review action and result field. |
| Review → Done or Canceled | Close with the chosen outcome. Render the status returned by the server, including when a CLI agent's close instead lands in review under the project's review policy. |
| Review, Done or Canceled → Todo | Reopen. Keep the result and offer the existing comment field when returning reviewed work. |

Offer targets according to the contract, surface server refusals, and refresh a stale card and its counts after a competing claim or status change. One drop should never imply several acts. **Ready for agents**, open questions and blockers remain visible conditions on issues. They do not become columns. On a phone, try moving an issue using the card menu while scrolling with one hand. Test a keyboard-only move, an empty destination column, and a second client claiming the same issue during a drag. Check that the CLI reads the same holder and history afterward.

### How the reference board is built

It's a Plan uses React and Next.js for the web app and TypeScript with Bun and Elysia for its API. Its Kanban board is an application component. `KanbanBoard` selects flat columns or horizontal swimlanes. In the flat layout, `DndContext` from **dnd-kit** coordinates draggable cards and droppable columns or insertion slots. The target receives the dragged issue IDs. Manual sorting enables insertion between cards. Columns use **TanStack Virtual** to render the visible portion. The shared input code configures mouse, touch and keyboard sensors. [Web manifest][webpkg] · [API manifest][apipkg] · [Layout selection][kanban] · [Flat board][flat] · [Column][column] · [Drop handler][dnd] · [Input sensors][sensors]

The reference declares `@dnd-kit/core` ^6.3.1, `@dnd-kit/sortable` ^10.0.0 and `@dnd-kit/utilities` ^3.2.2. planaffe already ships React and TanStack Virtual. Reuse its slim issue reads, filters and named .NET actions. Express the board in planaffe's own components under its MIT licence. The reference application publishes its source under AGPL-3.0. For a drag implementation, compare a dnd-kit prototype with the card menu on keyboard and touch, check the candidate dependency tree and licences, and measure its incremental production bundle cost before seeking dependency approval. Board access and transitions can be evaluated before selecting a drag library. [Reference manifest][webpkg] · [Reference licence][license] · [planaffe web manifest](../../src/web/package.json) · [Dependency decision][deps]

## Cycles and epics answer different questions

**Finding cycles.** Show **Cycles** beside **Epics** in every project's navigation. Before the first cycle exists, the page offers **Create first cycle**. A user can start planning there without enabling a project setting.

**Assigning issues.** In **All issues**, a user can filter by epic, select several issues and choose **Assign cycle** once for that selection. Only the selected issues move. A user planning one issue can also assign its cycle from the issue detail.

An epic answers **what belongs together?** A cycle answers **what do we intend to work on during this period?** A release answers **what shipped?** For example, an epic for improving sign-in can contain five issues. Two can be selected for the next cycle, alongside an unrelated bug. Finishing the cycle with one sign-in issue still open leaves the epic meaningful. Publishing a release continues to record the work that actually closed. [Glossary](../../CONTEXT.md) · [Reference cycle lifecycle][cycles]

**Optional project cycles.** A user creates a named period with start and end dates in one project. They add or remove existing issues, see planned, active and finished periods, and open the period's issues as a list or board. Show closed, canceled and still-open counts separately. Issues may be unplanned and can belong to at most one current or upcoming cycle at a time. Cycle assignment should have no effect on a claim, the ready flag or the default selection by `pa next`. Users and agents should be able to inspect the period and change assignments through the API and CLI. Existing projects begin with all issues unplanned. The vision defers sprint planning from the MVP and explicitly leaves room for an optional sprint level later. [Vision §§5, 7 and 15.1](../../VISION.md) · [Hierarchy research](hierarchy-and-fields.md)

**Finished cycles.** At finish, record the issues in the cycle and their statuses before carrying any work forward. The finished cycle's list and counts show that recorded state. An issue in review on Friday still appears under Review in the finished cycle after it closes on Monday. Its link opens the current issue. The identity finishing the cycle chooses which unfinished issues to carry into a subsequent cycle and which to leave unplanned. A claimed issue keeps its holder and existing expiry across either choice. [Reference cycle service][cycles] · [Transfer behaviour][transfer]

**Starting and finishing.** Users and agents with project access can manage cycles, including starting and finishing them. Record the identity that performed each of those two acts. A project can have several planned cycles with overlapping dates and at most one active cycle. Starting a cycle is explicit. Finishing the current cycle can also start a selected successor in the same action.

**End date.** The planned end date is inclusive. For a Friday end date, the API, CLI and web interface show “End date reached” from Saturday at midnight in the instance's time zone. The cycle stays active until explicitly finished.

**Agent selection.** An explicit current-cycle filter on `pa next` restricts selection to workable issues assigned to the active cycle. For example, `pa next --claim --cycle current` claims the highest-ranked eligible issue in that cycle. If there is no active cycle or it contains no workable issue, report the reason and leave all other issues alone. Omitting the filter keeps the existing project-wide selection. [Current CLI behaviour](../cli.md)

**Independent sub-issue planning.** A sub-issue may be assigned to a different cycle from its parent or planned while its parent has no cycle. Moving the parent preserves each sub-issue's assignment. The parent's existing rules for workability and shipping still apply. [Glossary](../../CONTEXT.md)

**Cycle walkthrough.** Plan two cycles with overlapping dates and start the first as a user. Let its end date pass, then have an agent finish it and start the second in one action. Verify the recorded identities. Move a carried issue from Review to Done and compare its Friday status in the finished cycle with its current status on the successor's board. Check that the CLI reports the same historical counts and selects work from the active cycle.

**Initiatives.** Start on the existing epic detail, which already shows the description, number closed, number canceled and linked issues. Add **Open board** beside its issue-list link, retaining the epic filter when a user opens an issue and returns. Validate whether a user can identify what remains and which issue is holding up the goal. Consider an owner, target date or health indicator only if that exercise reveals a missing decision. A new portfolio level would contradict the settled hierarchy in VISION §7. Closing an epic today leaves its issues workable. [Current epic detail][epic] · [Glossary](../../CONTEXT.md) · [Reference initiative][initiative]

## Personal inbox

The inbox spans every project the signed-in user can access. Each entry identifies the project and issue. Workspace and project filters narrow the list.

Create an entry when someone assigns an issue to the recipient. When someone asks a question, send it to the issue's human assignee. If the issue has no human assignee and an agent asks, send it to the user who owns the asking agent, provided that user has project access. Open questions also appear in the project's **Needs you** view, including those with no inbox recipient.

Reading the entry changes only the recipient's read state. When someone answers the question, keep the entry, mark it **Answered** and link to the answer. An answer received before the recipient opens the entry leaves it unread.

## Delivery order and decision points

| Order | Scope | Evidence to move on |
| --- | --- | --- |
| 1 | Introduce the monochrome shell and rename project groups to workspaces. Show the workspace in project navigation. | A user can find a project with no workspace, switch by keyboard and recognize a waiting project in either theme. Existing links still open the intended projects. |
| 2 | Build one project board with the existing filters, card menu and epic entry point. Evaluate drag on the same board. | A user can filter, claim, hand in and review an issue. On a phone, they can jump from Backlog to Review with the epic filter still applied and see its matching cards and count. A pasted link reproduces the view. A rejected move and a result set spanning multiple pages both display accurately. |
| 3 | Walk through one complete cycle with unfinished work, then define the .NET use cases, HTTP and CLI contract, followed by the web view. | A user can explain where unfinished issues went, an agent can retrieve the same selection, and a project using cycles can publish a release independently. |
| Later | Deliver the personal inbox for assignments and questions. | Assign issues in two projects to one user and filter their inbox by project. Have an agent ask about an unassigned issue, then answer before the agent's owner reads it. The owner's entry still shows as unread and links to the answer. |
| Deferred | Revisit AI Team schedules and workflows. | Bring one concrete recurring job or handoff. Compare it with the current claim, wait and review flow before deciding who would run it. |

[home]: https://itsaplan.dev/
[upstream]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/README.md
[screen]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/assets/screenshots/board-app-dark.png
[design]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/DESIGN.md
[switcher]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/web/src/components/layout/ProjectSwitcherNavWorkspace.tsx
[flat]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/web/src/features/work-items/components/kanban/FlatBoard.tsx
[kanban]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/web/src/features/work-items/components/kanban/KanbanBoard.tsx
[column]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/web/src/features/work-items/components/kanban/BoardColumn.tsx
[dnd]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/web/src/features/work-items/hooks/useBoardDnd.ts
[sensors]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/web/src/lib/dnd.ts
[webpkg]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/web/package.json
[apipkg]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/api/package.json
[license]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/LICENSE
[cycles]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/api/src/modules/cycles/service.ts
[transfer]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/web/src/features/cycles/components/TransferIssuesDialog.tsx
[initiative]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/api/src/modules/initiatives/model.ts
[inbox]: https://github.com/croffasia/itsaplan/blob/ea3b56847d1788cf1910da24385a418413204d47/apps/web/messages/en/inbox.json
[views]: ../../src/web/src/shell/views.ts
[tokens]: ../../src/web/src/index.css
[epic]: ../../src/web/src/epics/EpicView.tsx
[groups]: ../adr/0030-project-groups-organize-navigation-without-owning-access.md
[spaces]: ../adr/0027-the-knowledge-base-hangs-on-a-space-not-on-a-project.md
[shell]: ../adr/0006-the-web-application-is-a-shell-before-it-is-a-screen.md
[ui]: ../adr/0017-the-web-application-is-drawn-by-tailwind-and-base-ui-components-the-repository-owns.md
[slim]: ../adr/0012-a-list-returns-a-slim-issue-and-only-a-single-issue-is-complete.md
[acts]: ../adr/0016-status-transitions-are-acts-not-a-field-you-write.md
[review]: ../adr/0014-review-is-a-status-and-a-project-switch.md
[deps]: ../adr/0023-a-dependency-is-a-decision-a-human-takes.md
