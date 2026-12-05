using Microsoft.EntityFrameworkCore;
using Npgsql;
using Planaffe.Application.Ports;
using Planaffe.Domain;
using Planaffe.Domain.Projects;
namespace Planaffe.Infrastructure.Persistence;

public sealed class Workspaces(PlanaffeDbContext context) : IWorkspaces
{
    public async Task<IReadOnlyList<Workspace>> ListAsync(Guid? userId, CancellationToken ct)
    {
        var workspaces = context.Set<Workspace>().AsNoTracking();
        if (userId is { } user)
        {
            var visible = Projects.VisibleTo(context, user);
            workspaces = workspaces.Where(workspace => visible.Any(project => project.WorkspaceId == workspace.Id));
        }
        return await workspaces.OrderBy(workspace => workspace.Name).ToListAsync(ct);
    }

    public Task<Workspace?> FindAsync(Guid id, CancellationToken ct) => context.Set<Workspace>().SingleOrDefaultAsync(g => g.Id == id, ct);
    public async Task SaveAsync(Workspace workspace, bool create, CancellationToken ct)
    {
        if (create) context.Add(workspace);
        try { await context.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { throw Refusal.Validation("name", "A workspace with that name already exists."); }
    }
    public async Task DeleteAsync(Workspace workspace, CancellationToken ct)
    {
        context.Remove(workspace);
        await context.SaveChangesAsync(ct);
    }
}
