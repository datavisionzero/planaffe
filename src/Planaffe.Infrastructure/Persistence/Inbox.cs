using Microsoft.EntityFrameworkCore;
using Planaffe.Application.Ports;
using Planaffe.Domain.Issues;

namespace Planaffe.Infrastructure.Persistence;

public sealed class Inbox(PlanaffeDbContext context) : IInbox
{
    public async Task DeliverAsync(Guid recipient, Guid project, Guid issue, Guid? question, DateTimeOffset at, CancellationToken ct)
    {
        if (await context.ProjectAccesses.AnyAsync(a => a.UserId == recipient && a.ProjectId == project, ct))
            context.Add(InboxEntry.Deliver(recipient, issue, question, at));
    }

    public async Task<InboxRows> ListAsync(Guid recipient, string? project, Guid? workspace, Guid? before, int count, CancellationToken ct)
    {
        var projects = Projects.VisibleTo(context, recipient);
        if (project is not null) projects = projects.Where(p => p.Key == project);
        if (workspace is not null) projects = projects.Where(p => p.WorkspaceId == workspace);
        var visible = from entry in context.Set<InboxEntry>()
                      join issue in context.IssueReads on entry.IssueId equals issue.Id
                      join p in projects on issue.ProjectId equals p.Id
                      where entry.RecipientId == recipient
                      select new { Entry = entry, Issue = issue, Project = p };
        var total = await visible.CountAsync(ct);
        if (before is { } id) visible = visible.Where(row => row.Entry.Id.CompareTo(id) < 0);
        var items = await (from row in visible
                           let entry = row.Entry
                           join q in context.Questions on entry.QuestionId equals q.Id into questions
                           from q in questions.DefaultIfEmpty()
                           orderby entry.Id descending
                           select new InboxItem(entry.Id, row.Project.Key, row.Project.Name, row.Issue.Number, row.Issue.Title,
                               entry.QuestionId, q == null ? null : q.Text, q != null && q.AnsweredAt != null,
                               entry.CreatedAt, entry.Read)).Take(count).ToListAsync(ct);
        return new(items, total);
    }

    public async Task<bool> MarkReadAsync(Guid recipient, Guid entry, CancellationToken ct)
    {
        var visible = from issue in context.IssueReads
                      join project in Projects.VisibleTo(context, recipient) on issue.ProjectId equals project.Id
                      select issue.Id;
        return await context.Set<InboxEntry>()
            .Where(e => e.Id == entry && e.RecipientId == recipient && visible.Contains(e.IssueId))
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.Read, true), ct) != 0;
    }
}
