namespace Planaffe.Application.Ports;

/// <summary>OAuth client metadata established when an MCP client registers with this instance.</summary>
public sealed record RegisteredMcpClient(
    Guid Id, string Name, string[] RedirectUris, string AuthenticationMethod, byte[]? SecretHash);

public interface IMcpClients
{
    Task AddAsync(RegisteredMcpClient client, CancellationToken cancellationToken);
    Task<RegisteredMcpClient?> FindAsync(Guid id, CancellationToken cancellationToken);
}
