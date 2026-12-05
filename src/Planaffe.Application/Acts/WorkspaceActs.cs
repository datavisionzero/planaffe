using Planaffe.Application.Ports;
using Planaffe.Domain;
using Planaffe.Domain.Projects;
namespace Planaffe.Application.Acts;

public sealed record WorkspaceShape(Guid Id, string Name, string? Description)
{
    public static WorkspaceShape Of(Workspace workspace) => new(workspace.Id, workspace.Name, workspace.Description);
}
public sealed class WorkspaceActs(ICallerIdentity identity, IWorkspaces workspaces, ProjectScope scope)
{
    public async Task<IReadOnlyList<WorkspaceShape>> ListAsync(CancellationToken ct)
    {
        var visible = await workspaces.ListAsync(identity.Caller.Administrator ? null : scope.UserId, ct);
        return visible.Select(WorkspaceShape.Of).ToArray();
    }
    public async Task<WorkspaceShape> SaveAsync(Guid? id, string? name, string? description, CancellationToken ct)
    {
        identity.Caller.RequireAdministrator("manage workspaces");
        var workspace = id is null ? Validated.Field("name", () => Workspace.Create(name!, description)) : await FindAsync(id.Value, ct);
        if (id is not null) Validated.Field("name", () => { workspace.Change(name!, description); return true; });
        await workspaces.SaveAsync(workspace, id is null, ct);
        return WorkspaceShape.Of(workspace);
    }
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        identity.Caller.RequireAdministrator("dissolve a workspace");
        await workspaces.DeleteAsync(await FindAsync(id, ct), ct);
    }
    private async Task<Workspace> FindAsync(Guid id, CancellationToken ct) => await workspaces.FindAsync(id, ct) ?? throw new Refusal(RefusalCode.NotFound, "No such workspace.");
}
