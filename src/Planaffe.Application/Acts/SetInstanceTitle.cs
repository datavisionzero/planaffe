using Planaffe.Application.Ports;
using Planaffe.Domain;

namespace Planaffe.Application.Acts;

public sealed class SetInstanceTitle(ICallerIdentity caller, IInstanceTitle store)
{
    public const int MaxLength = 200;

    public async Task ExecuteAsync(string? title, CancellationToken cancellationToken)
    {
        caller.Caller.RequireAdministrator("set the instance title");

        title = title?.Trim();
        if (title?.Length > MaxLength)
        {
            throw Refusal.Validation("title", $"The instance title can contain at most {MaxLength} characters.");
        }

        await store.SetAsync(string.IsNullOrEmpty(title) ? null : title, cancellationToken);
    }
}
