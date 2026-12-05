namespace Planaffe.Domain.Projects;

public sealed class Workspace
{
    private Workspace() { }
    public Guid Id { get; private init; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public static Workspace Create(string name, string? description)
    {
        var workspace = new Workspace { Id = Guid.CreateVersion7() };
        workspace.Change(name, description);
        return workspace;
    }
    public void Change(string name, string? description)
    {
        Name = Project.NormalizeName(name);
        var text = description?.Trim();
        if (text?.Length > 500) throw new ArgumentException("A workspace description is at most 500 characters.");
        Description = string.IsNullOrEmpty(text) ? null : text;
    }
}
