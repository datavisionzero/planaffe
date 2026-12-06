using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planaffe.Domain.Identities;
using Planaffe.Domain.Issues;

namespace Planaffe.Infrastructure.Persistence.Configurations;

internal sealed record RunnerRow(Guid Id, Guid Agent, Guid Session, string Name, string Driver, DateTimeOffset Seen, bool Connected);
internal sealed record RunnerRunRow(Guid Id, Guid Runner, Guid Session, Guid Issue, string Driver, DateTimeOffset Started,
    DateTimeOffset? Finished, string Outcome, long? Tokens);

internal sealed class RunnerConfiguration : IEntityTypeConfiguration<RunnerRow>, IEntityTypeConfiguration<RunnerRunRow>
{
    public void Configure(EntityTypeBuilder<RunnerRow> b)
    {
        b.ToTable("runner");
        b.HasKey(r => r.Id);
        b.HasOne<Agent>().WithMany().HasForeignKey(r => r.Agent);
        b.HasIndex(r => r.Agent);
    }

    public void Configure(EntityTypeBuilder<RunnerRunRow> b)
    {
        b.ToTable("runner_run");
        b.HasKey(r => r.Id);
        b.HasOne<RunnerRow>().WithMany().HasForeignKey(r => r.Runner);
        b.HasOne<Issue>().WithMany().HasForeignKey(r => r.Issue);
        b.HasIndex(r => new { r.Runner, r.Started });
        b.HasIndex(r => new { r.Runner, r.Session }).IsUnique().HasFilter("\"Finished\" IS NULL");
    }
}
