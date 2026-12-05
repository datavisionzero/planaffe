using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planaffe.Domain.Identities;
using Planaffe.Domain.Issues;

namespace Planaffe.Infrastructure.Persistence.Configurations;

public sealed class InboxEntryConfiguration : IEntityTypeConfiguration<InboxEntry>
{
    public void Configure(EntityTypeBuilder<InboxEntry> builder)
    {
        builder.ToTable("inbox_entry");
        builder.HasKey(e => e.Id).HasName("pk_inbox_entry");
        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(e => e.RecipientId).HasColumnName("recipient_id");
        builder.Property(e => e.IssueId).HasColumnName("issue_id");
        builder.Property(e => e.QuestionId).HasColumnName("question_id");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at");
        builder.Property(e => e.Read).HasColumnName("read");
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.RecipientId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Issue>().WithMany().HasForeignKey(e => e.IssueId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Question>().WithMany().HasForeignKey(e => e.QuestionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => new { e.RecipientId, e.Id }).HasDatabaseName("inbox_recipient");
    }
}
