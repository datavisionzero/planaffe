using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planaffe.Domain.Identities;
using Planaffe.Domain.Issues;
using Planaffe.Domain.Projects;

namespace Planaffe.Infrastructure.Persistence.Configurations;

public sealed class CycleConfiguration : IEntityTypeConfiguration<Cycle>, IEntityTypeConfiguration<CycleAssignment>, IEntityTypeConfiguration<CycleSnapshot>
{
    public void Configure(EntityTypeBuilder<Cycle> b)
    {
        b.ToTable("cycle", t =>
        {
            t.HasCheckConstraint("ck_cycle_dates", "start_date <= end_date");
            t.HasCheckConstraint("ck_cycle_lifecycle", "(started_by is null) = (started_at is null) and (finished_by is null) = (finished_at is null) and (finished_at is null or started_at is not null)");
        });
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).HasColumnName("id");
        b.Property(c => c.ProjectId).HasColumnName("project_id");
        b.Property(c => c.Name).HasColumnName("name").HasMaxLength(200);
        b.Property(c => c.StartDate).HasColumnName("start_date");
        b.Property(c => c.EndDate).HasColumnName("end_date");
        b.Property(c => c.StartedBy).HasColumnName("started_by");
        b.Property(c => c.StartedAt).HasColumnName("started_at");
        b.Property(c => c.FinishedBy).HasColumnName("finished_by");
        b.Property(c => c.FinishedAt).HasColumnName("finished_at");
        b.HasOne<Project>().WithMany().HasForeignKey(c => c.ProjectId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Identity>().WithMany().HasForeignKey(c => c.StartedBy).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Identity>().WithMany().HasForeignKey(c => c.FinishedBy).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(c => c.ProjectId).IsUnique().HasFilter("started_at is not null and finished_at is null").HasDatabaseName("cycle_active");
        b.HasIndex(c => new { c.ProjectId, c.StartDate });
    }

    public void Configure(EntityTypeBuilder<CycleAssignment> b)
    {
        b.ToTable("cycle_assignment");
        b.HasKey(a => a.IssueId);
        b.Property(a => a.IssueId).HasColumnName("issue_id").ValueGeneratedNever();
        b.Property(a => a.CycleId).HasColumnName("cycle_id");
        b.HasOne<Issue>().WithMany().HasForeignKey(a => a.IssueId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Cycle>().WithMany().HasForeignKey(a => a.CycleId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(a => a.CycleId);
    }

    public void Configure(EntityTypeBuilder<CycleSnapshot> b)
    {
        b.ToTable("cycle_snapshot");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(s => s.CycleId).HasColumnName("cycle_id");
        b.Property(s => s.IssueId).HasColumnName("issue_id");
        b.HasIndex(s => s.CycleId);
        b.HasIndex(s => s.IssueId);
        b.HasOne<Issue>().WithMany().HasForeignKey(s => s.IssueId).OnDelete(DeleteBehavior.SetNull);
        b.Property(s => s.Status).HasColumnName("status").HasConversion(new SnakeCaseEnumConverter<IssueStatus>());
        b.HasOne<Cycle>().WithMany().HasForeignKey(s => s.CycleId).OnDelete(DeleteBehavior.Cascade);
    }
}
