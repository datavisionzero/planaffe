import { useEffect, useState } from "react";
import { useParams } from "react-router";
import { api, describe, type Project, type Schemas } from "@/api/client";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { useWorkspaces } from "@/projects/useWorkspaces";
import { useContext } from "react";
import { ProjectsContext } from "@/projects/context";
import { useSession } from "@/session/useSession";
import { ActionDialog } from "@/shared/ActionDialog";
import { MarkdownField } from "@/shared/MarkdownField";
import { useAbandon } from "@/shared/abandon";
import { useDraft } from "@/shared/useDraft";
import { GitLabSettings } from "./GitLabSettings";
import { submitting } from "./forms";
import { Row, Rows, Said, Section, SettingsShell } from "./SettingsShell";

type User = Schemas["UserSummary"];

/**
 * The project's own settings. Labels used to be a section here that was only a
 * link to another screen — a seam that explained nothing but that the split
 * had not been thought through. They are a daily working screen of the
 * project's navigation and not a setting, so the pseudo-section is gone.
 */
export function ProjectSettingsView() {
  const { project: key } = useParams();

  return (
    <SettingsShell
      title={`${key} settings`}
      areas={[
        { to: "general", label: "General", element: <General /> },
        { to: "instructions", label: "Instructions", element: <Instructions /> },
        { to: "gitlab", label: "GitLab", element: <GitLabSettings key={key} project={key!} /> },
        { to: "members", label: "Members", element: <Members /> },
      ]}
    />
  );
}

function General() {
  const { workspaces, failed: workspacesFailed, loading: workspacesLoading } = useWorkspaces();
  const projectList = useContext(ProjectsContext);
  const { project: key } = useParams();
  const { me } = useSession();
  const [project, setProject] = useState<Project>();
  const [notice, setNotice] = useState("");

  useEffect(() => {
    let current = true;
    void (async () => {
      const { data } = await api.GET("/projects/{key}", { params: { path: { key: key! } } });
      if (current) setProject(data);
    })();
    return () => { current = false; };
  }, [key]);

  return (
    <>
      <Section title="Project" description="The key is permanent; the name and workflow switches can change.">
        {project && (
          <form className="grid max-w-lg gap-3" onSubmit={(e) => void submitting(e, setNotice, async (data) => { const r = await api.PATCH("/projects/{key}", { params: { path: { key: key! } }, body: { name: String(data.get("name")), triage_required: data.has("triage"), review_required: data.has("review"), ...(me.administrator && !workspacesFailed && !workspacesLoading && data.has("workspace") && (data.get("workspace") || null) !== (project.workspace_id ?? null) ? { workspace_id: data.get("workspace") || null } : {}) } as never }); if (!r.data) throw new Error(describe(r.error, r.response.status)); setProject(r.data); await projectList?.reload(); })}>
            <label className="text-sm">Name<Input name="name" defaultValue={project.name} /></label>
            {me.administrator && <label className="grid gap-1 text-sm">Workspace<select name="workspace" disabled={workspacesFailed || workspacesLoading} key={`${project.workspace_id}-${workspaces.length}`} defaultValue={project.workspace_id ?? ""} className="rounded-md border bg-background p-2"><option value="">No workspace</option>{workspaces.map(g => <option key={g.id} value={g.id}>{g.name}</option>)}</select><span className="text-xs text-muted-foreground">Workspaces organize navigation. Access stays with this project.</span></label>}
            <label className="flex gap-2 text-sm"><input name="triage" type="checkbox" defaultChecked={project.triage_required} /> Require triage before agents take issues</label>
            <label className="flex gap-2 text-sm"><input name="review" type="checkbox" defaultChecked={project.review_required} /> Require review before issues are done</label>
            <Button type="submit" className="w-fit">Save project</Button>
          </form>
        )}
        <Said notice={notice} />
      </Section>
      {me.administrator && (
        <Section title="Project lifecycle" description="Deletion is reversible during the instance grace period.">
          <ActionDialog
            trigger={<Button variant="destructive">Delete project</Button>}
            title={`Delete project ${key}?`}
            description="The project and its content will disappear, but can be restored during the instance grace period."
            confirmLabel="Delete project"
            onConfirm={async () => {
              const result = await api.DELETE("/projects/{key}", { params: { path: { key: key! } } });
              if (!result.response.ok) throw new Error(describe(result.error, result.response.status));
              window.location.assign("/");
            }}
          />
        </Section>
      )}
    </>
  );
}

/**
 * The text every agent is handed with every ticket (`CONTEXT.md`,
 * Instructions). It is a field on the project and not a document somewhere
 * else: it travels inside the context package, so it has to follow project
 * access and no second rule — in a space it could be closed to the agent that
 * needs it (VISION 18). One text and not a mark on any number of documents,
 * because the context an agent carries is the budget the whole idea is about.
 */
function Instructions() {
  const { project: key } = useParams();
  const [project, setProject] = useState<Project>();

  useEffect(() => {
    let current = true;
    void (async () => {
      const { data } = await api.GET("/projects/{key}", { params: { path: { key: key! } } });
      if (!current) return;
      setProject(data);
    })();
    return () => { current = false; };
  }, [key]);

  return (
    <Section
      title="Instructions"
      description="Delivered to every agent with every ticket — what holds for all work here, whoever does it and in whichever repository."
    >
      {project && <InstructionsEditor project={project} onSaved={setProject} />}
    </Section>
  );
}

function InstructionsEditor({ project, onSaved }: { project: Project; onSaved: (project: Project) => void }) {
  const { value: instructions, setValue: setInstructions, clear, recovery } = useDraft(`project:${project.key}:instructions`, project.instructions ?? "", project.updated_at);
  const [notice, setNotice] = useState("");
  const changed = instructions !== (project.instructions ?? "");
  const cancel = () => { clear(); setInstructions(project.instructions ?? ""); };
  const { leave, permit, dialog } = useAbandon(changed, cancel, clear);

  async function save() {
    setNotice("");
    const r = await api.PATCH("/projects/{key}", {
      params: { path: { key: project.key } },
      // Only this field: every property of the change is required in the
      // contract, and a change that names the others would write them too.
      body: { instructions } as never,
    });
    if (!r.data) { setNotice(describe(r.error, r.response.status)); return; }
    clear(); permit(); onSaved(r.data);
    setInstructions(r.data.instructions ?? "");
    setNotice("Saved.");
  }

  return (
    <>
        <div className="grid max-w-3xl gap-3">
          {recovery}
          <MarkdownField
            label="Instructions"
            value={instructions}
            onChange={setInstructions}
            onSubmit={() => void save()}
            hint="Markdown. Leave it empty and agents are handed the ticket and nothing else."
          />
          <div className="flex gap-2"><Button type="button" onClick={() => void save()}>Save instructions</Button><Button type="button" variant="outline" onClick={leave}>Cancel</Button></div>
        </div>
      <Said notice={notice} />
      {dialog}
    </>
  );
}

function Members() {
  const { project: key } = useParams();
  const [users, setUsers] = useState<User[]>([]);

  useEffect(() => {
    let current = true;
    void (async () => {
      const { data } = await api.GET("/projects/{key}/users", { params: { path: { key: key! } } });
      if (current) setUsers(data ?? []);
    })();
    return () => { current = false; };
  }, [key]);

  return (
    <Section title="Members" description="Project access is managed by administrators.">
      <Rows empty="Nobody has access.">
        {users.map((u) => <Row key={u.id} title={u.name} detail={`${u.email} · ${u.state}${u.administrator ? " · administrator" : ""}`} />)}
      </Rows>
    </Section>
  );
}
