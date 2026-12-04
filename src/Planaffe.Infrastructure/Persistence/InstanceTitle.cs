using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planaffe.Application.Acts;
using Planaffe.Application.Ports;

namespace Planaffe.Infrastructure.Persistence;

internal sealed class InstanceTitleRow
{
    public int Id { get; set; }
    public string? Title { get; set; }
}

internal sealed class InstanceTitleConfiguration : IEntityTypeConfiguration<InstanceTitleRow>
{
    public void Configure(EntityTypeBuilder<InstanceTitleRow> builder)
    {
        builder.ToTable("instance_title", table => table.HasCheckConstraint("ck_instance_title_singleton", "id = 1"));
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(row => row.Title).HasColumnName("title").HasMaxLength(SetInstanceTitle.MaxLength);
        builder.HasData(new InstanceTitleRow { Id = 1 });
    }
}

internal sealed class InstanceTitle(PlanaffeDbContext context) : IInstanceTitle
{
    public Task<string?> ReadAsync(CancellationToken cancellationToken) =>
        context.Set<InstanceTitleRow>().Select(row => row.Title).SingleAsync(cancellationToken);

    public async Task SetAsync(string? title, CancellationToken cancellationToken) =>
        await context.Set<InstanceTitleRow>().ExecuteUpdateAsync(update => update.SetProperty(row => row.Title, title), cancellationToken);
}
