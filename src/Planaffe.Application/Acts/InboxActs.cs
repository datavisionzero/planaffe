using Planaffe.Application.Ports;
using Planaffe.Domain;

namespace Planaffe.Application.Acts;

public sealed record InboxPage(IReadOnlyList<InboxItem> Items, int Total, bool HasMore, string? NextCursor);

public sealed class InboxActs(ICallerIdentity caller, IInbox inbox)
{
    private sealed record Position(string Filter, Guid Before);

    public async Task<InboxPage> ListAsync(string? project, Guid? workspace, string? cursor, int? limit, CancellationToken ct)
    {
        var recipient = caller.Caller.RequireUser("open the personal inbox").Id;
        var count = Paging.Limit(limit, 50);
        project = project?.Trim().ToUpperInvariant();
        var filter = Cursor<Position>.Fingerprint(new { recipient, project, workspace });
        var position = cursor is null ? null : Cursor<Position>.Decode(cursor);
        if (cursor is not null && position?.Filter != filter)
            throw new Refusal(RefusalCode.CursorInvalid, "The cursor does not belong to this inbox selection.");

        var rows = await inbox.ListAsync(recipient, project, workspace, position?.Before, count + 1, ct);
        if (rows.Items.Count <= count) return new(rows.Items, rows.Total, false, null);
        var items = rows.Items.Take(count).ToArray();
        return new(items, rows.Total, true, Cursor<Position>.Encode(new(filter, items[^1].Id)));
    }

    public async Task MarkReadAsync(Guid entry, CancellationToken ct)
    {
        var recipient = caller.Caller.RequireUser("read a personal inbox entry").Id;
        if (!await inbox.MarkReadAsync(recipient, entry, ct))
            throw new Refusal(RefusalCode.NotFound, "No such inbox entry.");
    }
}
