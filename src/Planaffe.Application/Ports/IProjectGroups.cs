using Planaffe.Domain.Projects;
namespace Planaffe.Application.Ports;

public interface IProjectGroups
{
    /// <summary>Groups containing an accessible live project, or every group when the administrator requests them.</summary>
    Task<IReadOnlyList<ProjectGroup>> ListAsync(Guid? userId, CancellationToken ct);
    Task<ProjectGroup?> FindAsync(Guid id, CancellationToken ct);
    Task SaveAsync(ProjectGroup group, bool create, CancellationToken ct);
    Task DeleteAsync(ProjectGroup group, CancellationToken ct);
}
