namespace Planaffe.Application.Ports;

public interface IInstanceTitle
{
    Task<string?> ReadAsync(CancellationToken cancellationToken);
    Task SetAsync(string? title, CancellationToken cancellationToken);
}
