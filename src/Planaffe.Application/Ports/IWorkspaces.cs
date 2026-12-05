using Planaffe.Domain.Projects;
namespace Planaffe.Application.Ports;

public interface IWorkspaces
{
    /// <summary>Groups containing an accessible live project, or every workspace when the administrator requests them.</summary>
    Task<IReadOnlyList<Workspace>> ListAsync(Guid? userId, CancellationToken ct);
    Task<Workspace?> FindAsync(Guid id, CancellationToken ct);
    Task SaveAsync(Workspace workspace, bool create, CancellationToken ct);
    Task DeleteAsync(Workspace workspace, CancellationToken ct);
}
