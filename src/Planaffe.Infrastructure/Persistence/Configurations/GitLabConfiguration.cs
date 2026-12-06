using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planaffe.Domain.Identities;
using Planaffe.Domain.Issues;
using Planaffe.Domain.Projects;

namespace Planaffe.Infrastructure.Persistence.Configurations;

public sealed class GitLabConfiguration : IEntityTypeConfiguration<GitLabConnection>, IEntityTypeConfiguration<MergeRequest>
{
    public void Configure(EntityTypeBuilder<GitLabConnection> builder)
    {
        builder.ToTable("gitlab_connection");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id");
        builder.Property(c => c.ProjectId).HasColumnName("project_id");
        builder.Property(c => c.Repository).HasColumnName("repository");
        builder.Property(c => c.SecretHash).HasColumnName("secret_hash");
        builder.Property(c => c.ConfiguredBy).HasColumnName("configured_by");
        builder.HasOne<Project>().WithMany().HasForeignKey(c => c.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.ConfiguredBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.ProjectId, c.Repository }).IsUnique();
    }

    public void Configure(EntityTypeBuilder<MergeRequest> builder)
    {
        builder.ToTable("merge_request");
        builder.HasKey(m => new { m.IssueId, m.Repository, m.Number });
        builder.Property(m => m.IssueId).HasColumnName("issue_id");
        builder.Property(m => m.Repository).HasColumnName("repository");
        builder.Property(m => m.Number).HasColumnName("number");
        builder.Property(m => m.Title).HasColumnName("title");
        builder.Property(m => m.State).HasColumnName("state");
        builder.Property(m => m.TargetBranch).HasColumnName("target_branch");
        builder.Property(m => m.UpdatedAt).HasColumnName("updated_at");
        builder.Ignore(m => m.Url);
        builder.HasOne<Issue>().WithMany().HasForeignKey(m => m.IssueId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(m => new { m.Repository, m.Number });
    }
}
