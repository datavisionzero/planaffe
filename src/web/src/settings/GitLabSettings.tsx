import { useEffect, useState } from "react";
import { api, describe, type Schemas } from "@/api/client";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { ActionDialog } from "@/shared/ActionDialog";
import { useAct } from "@/shared/act";
import { Row, Rows, Secret, Section } from "./SettingsShell";

export function GitLabSettings({ project }: { project: string }) {
  const [connections, setConnections] = useState<Schemas["GitLabConnection"][]>();
  const [issued, setIssued] = useState<Schemas["ConnectedGitLab"]>();
  const [revision, setRevision] = useState(0);
  const [loadError, setLoadError] = useState("");
  const { busy, error, run } = useAct();

  useEffect(() => {
    const stop = new AbortController();
    void api.GET("/projects/{key}/gitlab", { params: { path: { key: project } }, signal: stop.signal })
      .then(({ data, error, response }) => {
        if (stop.signal.aborted) return;
        setConnections(data);
        setLoadError(data ? "" : describe(error, response.status));
      }, () => { if (!stop.signal.aborted) setLoadError("The instance did not answer."); });
    return () => stop.abort();
  }, [project, revision]);

  return <Section title="GitLab" description="Connect a repository to show its merge requests on the issues they mention.">
    <form className="mb-4 grid max-w-lg gap-2" onSubmit={(event) => {
      event.preventDefault();
      const form = event.currentTarget;
      const repository = String(new FormData(form).get("repository"));
      void run(async () => {
        const { data, error, response } = await api.POST("/projects/{key}/gitlab", {
          params: { path: { key: project } }, body: { repository },
        });
        if (!data) throw new Error(describe(error, response.status));
        setIssued(data);
        setRevision(n => n + 1);
        form.reset();
      });
    }}>
      <label className="text-sm">GitLab project URL<Input type="url" name="repository" required /></label>
      <Button className="w-fit" type="submit" disabled={busy}>Connect repository</Button>
    </form>
    {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
    {issued && <div className="mb-4 space-y-2 text-sm">
      <p>In the GitLab settings for {issued.repository}, add a webhook with this URL, paste the secret into <strong>Secret token</strong>, and select <strong>Merge request events</strong>.</p>
      <code className="break-all">{window.location.origin}/hooks/gitlab/{issued.id}</code>
      <Secret value={issued.secret} />
      <Button size="sm" variant="outline" onClick={() => setIssued(undefined)}>Hide secret</Button>
    </div>}
    {loadError && <p role="alert">{loadError} <button className="underline" onClick={() => setRevision(n => n + 1)}>Retry</button></p>}
    {connections && <Rows empty="No connected repositories.">{connections.map(connection =>
      <Row key={connection.id} title={connection.repository} detail={<code className="break-all">{window.location.origin}/hooks/gitlab/{connection.id}</code>}
        action={<ActionDialog trigger={<Button size="sm" variant="outline">Disconnect</Button>}
          title="Disconnect this repository?" description={`GitLab updates from ${connection.repository} will stop. Previously linked merge requests stay on their issues.`}
          confirmLabel="Disconnect" onConfirm={async () => {
            const result = await api.DELETE("/projects/{key}/gitlab/{id}", { params: { path: { key: project, id: connection.id } } });
            if (!result.response.ok) throw new Error(describe(result.error, result.response.status));
            if (issued?.id === connection.id) setIssued(undefined);
            setRevision(n => n + 1);
          }} />} />)}</Rows>}
  </Section>;
}
