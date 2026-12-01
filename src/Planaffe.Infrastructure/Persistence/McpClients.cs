using Microsoft.EntityFrameworkCore;
using Planaffe.Application.Ports;

namespace Planaffe.Infrastructure.Persistence;

public sealed class McpClients(PlanaffeDbContext database) : IMcpClients
{
    public async Task AddAsync(RegisteredMcpClient client, CancellationToken cancellationToken)
    {
        database.Add(client);
        await database.SaveChangesAsync(cancellationToken);
    }

    public Task<RegisteredMcpClient?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        database.Set<RegisteredMcpClient>().AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
}
