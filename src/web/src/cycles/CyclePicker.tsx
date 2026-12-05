import { useCycles } from "./useCycles";

export function CyclePicker({ project, value, onChange, disabled, empty = "Unplanned", label = "Cycle" }: {
  project?: string; value: string; onChange: (value: string) => void; disabled?: boolean; empty?: string; label?: string;
}) {
  const { cycles, error } = useCycles(project);
  const choices = cycles.filter(cycle => cycle.status !== "finished");
  return <label className="grid gap-1 text-xs text-muted-foreground">{label}
    <select name="cycle" className="h-8 rounded-lg border bg-background px-2 text-sm text-foreground" value={value}
      disabled={disabled || !!error} onChange={event => onChange(event.target.value)}>
      <option value="">{empty}</option>
      {value && !choices.some(cycle => cycle.id === value) && <option value={value}>{value}</option>}
      {choices.map(cycle => <option key={cycle.id} value={cycle.id}>{cycle.name} · {cycle.status}</option>)}
    </select>
    {error && <span role="alert" className="text-destructive">Cycle choices unavailable. {error}</span>}
  </label>;
}
