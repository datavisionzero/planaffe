using Microsoft.EntityFrameworkCore;
using Planaffe.Application.Ports;
using Planaffe.Domain.Issues;

namespace Planaffe.Infrastructure.Persistence;

public sealed class Runners(PlanaffeDbContext db) : IRunners
{
    // Three missed 15-second heartbeats make a slot unavailable.
    internal const int LeaseSeconds = 45;

    public async Task<bool> SignalAsync(Guid agent, Guid id, RunnerSignal s, CancellationToken ct)
    {
        if (s.Signal == "connect")
            return await db.Database.ExecuteSqlInterpolatedAsync($"""
                insert into runner ("Id", "Agent", "Session", "Name", "Driver", "Seen", "Connected")
                values ({id}, {agent}, {s.Session}, {s.Name}, {s.Driver}, now(), true)
                on conflict ("Id") do update set "Session" = excluded."Session", "Name" = excluded."Name",
                    "Driver" = excluded."Driver", "Seen" = now(), "Connected" = true
                where runner."Agent" = excluded."Agent" and (runner."Session" = excluded."Session" or
                    not runner."Connected" or runner."Seen" < now() - make_interval(secs => {LeaseSeconds}))
                """, ct) == 1;
        return await db.Database.ExecuteSqlInterpolatedAsync($"""
            update runner set "Seen" = now(), "Connected" = {s.Signal == "heartbeat"}
            where "Id" = {id} and "Agent" = {agent} and "Session" = {s.Session} and "Connected"
            """, ct) == 1;
    }

    public async Task<bool> ReportAsync(Guid agent, Guid id, Guid run, RunnerRunReport r, CancellationToken ct)
    {
        if (r.Outcome == "running")
            return await db.Database.ExecuteSqlInterpolatedAsync($"""
                insert into runner_run ("Id", "Runner", "Session", "Issue", "Driver", "Started", "Outcome")
                select {run}, s."Id", s."Session", i.id, s."Driver", now(), 'running'
                from runner s join identity a on a.id = s."Agent"
                join project_access pa on pa.user_id = a.owner_id join project p on p.id = pa.project_id
                join issue_read i on i.project_id = p.id and i.claimed_by = a.id
                where s."Id" = {id} and s."Session" = {r.Session} and s."Connected" and a.id = {agent}
                  and p.key || '-' || i.number = {r.Issue}
                on conflict do nothing
                """, ct) == 1;
        return await db.Database.ExecuteSqlInterpolatedAsync($"""
            update runner_run t set "Finished" = now(), "Outcome" = {r.Outcome}, "Tokens" = {r.Tokens}
            from runner s where s."Id" = t."Runner" and s."Agent" = {agent} and s."Id" = {id}
                and t."Id" = {run} and t."Session" = {r.Session} and t."Finished" is null
            """, ct) == 1;
    }

    public async Task<RunnerOverview> OverviewAsync(Guid owner, CancellationToken ct)
    {
        var runners = await db.Database.SqlQuery<RunnerSummary>($"""
            select s."Id", s."Name", a.name as "Agent", s."Driver", s."Seen" as "LastSeen",
                (s."Connected" and s."Seen" >= now() - make_interval(secs => {LeaseSeconds})) as "Online",
                (t."Id" is not null) as "Busy", p.key || '-' || i.number as "Issue"
            from runner s join identity a on a.id = s."Agent"
            left join runner_run t on t."Runner" = s."Id" and t."Session" = s."Session" and t."Finished" is null
            left join issue_read i on i.id = t."Issue"
            left join project_access pa on pa.project_id = i.project_id and pa.user_id = {owner}
            left join project p on p.id = pa.project_id
            where a.owner_id = {owner} order by "Online" desc, "Busy" desc, s."Name", s."Id"
            """).ToListAsync(ct);
        var runs = await db.Database.SqlQuery<RunnerRunSummary>($"""
            select t."Id", s."Id" as "RunnerId", p.key || '-' || i.number as "Issue", i.title as "Title",
                t."Driver", t."Started", t."Finished", t."Tokens",
                case when t."Finished" is null and (not s."Connected" or t."Session" <> s."Session"
                    or s."Seen" < now() - make_interval(secs => {LeaseSeconds})) then 'signal lost'
                    else t."Outcome" end as "Outcome"
            from runner_run t join runner s on s."Id" = t."Runner" join identity a on a.id = s."Agent"
            join issue_read i on i.id = t."Issue" join project p on p.id = i.project_id
            join project_access pa on pa.project_id = p.id and pa.user_id = {owner}
            where a.owner_id = {owner} order by t."Started" desc, t."Id" desc limit 100
            """).ToListAsync(ct);
        var visible = Projects.VisibleTo(db, owner);
        var ready = await db.IssueReads.CountAsync(i => i.Ready && i.Status == IssueStatus.Todo
            && visible.Any(p => p.Id == i.ProjectId), ct);
        return new(runners, runs, ready);
    }
}
