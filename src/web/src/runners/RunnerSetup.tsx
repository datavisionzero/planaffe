import { useState } from "react";
import { ArrowLeftIcon, CheckIcon, CopyIcon } from "lucide-react";
import { Link } from "react-router";
import { Button } from "@/components/ui/button";
import { drivers } from "./drivers";

function Command({ children }: { children: string }) {
  const [status, setStatus] = useState("");
  return <div className="my-3 rounded-lg border bg-muted/50 p-3">
    <pre className="overflow-auto text-xs leading-relaxed"><code>{children}</code></pre>
    <Button className="mt-2" size="xs" variant="outline" onClick={async () => {
      try { await navigator.clipboard.writeText(children); setStatus("Copied"); }
      catch { setStatus("Select the text to copy"); }
    }}>{status === "Copied" ? <CheckIcon /> : <CopyIcon />}{status || "Copy"}</Button>
  </div>;
}

export function RunnerSetup() {
  const [driver, setDriver] = useState("codex");
  const [shell, setShell] = useState("bash");
  const url = window.location.origin;
  const env = shell === "bash" ? "export PLANAFFE_URL='" + url + "'\nread -rsp 'Agent token: ' PLANAFFE_TOKEN; echo\nexport PLANAFFE_TOKEN" :
    "$env:PLANAFFE_URL = '" + url + "'\n$env:PLANAFFE_TOKEN = Read-Host 'Agent token' -MaskInput";
  return <main className="mx-auto w-full max-w-3xl space-y-6 p-4 sm:p-7">
    <title>Connect a runner · planaffe</title>
    <Link className="inline-flex items-center gap-1 text-sm hover:underline" to="/runners"><ArrowLeftIcon className="size-4" /> Runners</Link>
    <header><h1 className="text-3xl font-semibold tracking-tight">Connect a runner</h1><p className="mt-2 text-muted-foreground">Run your coding CLI on a machine that can reach this instance and your Git repositories.</p></header>
    <section><h2 className="text-lg font-semibold">Install the tools and connect an agent</h2>
      <p className="mt-2 text-sm">Install Git, <a className="underline" href="https://github.com/datavisionzero/planaffe/releases">the pa binary for your instance version</a>, and your chosen coding CLI. Put them on PATH and sign in to the coding CLI on this machine. In <Link className="underline" to="/settings/agents">Settings → Agents</Link>, create an agent and copy its token.</p>
      <label className="mt-3 flex items-center gap-2 text-sm">Shell <select name="shell" className="rounded border bg-background p-1" value={shell} onChange={e => setShell(e.target.value)}><option value="bash">Bash</option><option value="pwsh">PowerShell 7.1+</option></select></label>
      <Command key={env}>{env}</Command>
    </section>
    <section><h2 className="text-lg font-semibold">Choose the repositories</h2><p className="mt-2 text-sm">Save this as <code>runner.toml</code>. Replace the project key and clone URL with yours. Add a repository section for each additional project.</p>
      <Command>{'directory = "runner-data"\n\n[[repository]]\nproject = "SHOP"\nurl = "https://example.org/team/shop.git"'}</Command>
    </section>
    <section><h2 className="text-lg font-semibold">Start listening for issues</h2>
      <label className="mt-3 flex items-center gap-2 text-sm">Coding CLI <select name="driver" className="rounded border bg-background p-1" value={driver} onChange={e => setDriver(e.target.value)}>
        {Object.entries(drivers).filter(([id]) => id !== "custom").map(([id, name]) => <option key={id} value={id}>{name}</option>)}
      </select></label>
      <Command key={driver}>{"pa watch --name " + driver + "-01 --config runner.toml --driver " + driver}</Command>
      <p className="text-sm">The runner appears on the <Link className="underline" to="/runners">Runners screen</Link> as soon as it connects. Mark an eligible issue ready to give it work. Stop the process with Ctrl+C.</p>
    </section>
    <section className="rounded-xl border bg-card p-4"><h2 className="font-semibold">How many runners fit on a machine?</h2>
      <p className="mt-2 text-sm">Each process provides one slot. Start with one. If all slots stay busy and eligible work is waiting, add another process with its own name, configuration file and data directory. CPU, memory, disk space and provider rate limits determine how far you can scale.</p>
      <p className="mt-2 text-sm">Run directly on your machine to reuse installed tools and Git credentials. For reproducible tools or resource limits, use your own container image with Git, pa and the coding CLI. Give each container a persistent runner directory and provide Git and provider credentials at runtime. The planaffe server image serves the web application.</p>
    </section>
  </main>;
}
