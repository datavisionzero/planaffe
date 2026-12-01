using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planaffe.Application.Ports;

namespace Planaffe.Infrastructure.Persistence.Configurations;

public sealed class McpClientConfiguration : IEntityTypeConfiguration<RegisteredMcpClient>
{
    public void Configure(EntityTypeBuilder<RegisteredMcpClient> builder)
    {
        builder.ToTable("mcp_client");
        builder.HasKey(c => c.Id).HasName("pk_mcp_client");
        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.Name).HasColumnName("name");
        builder.Property(c => c.RedirectUris).HasColumnName("redirect_uris").HasColumnType("text[]");
        builder.Property(c => c.AuthenticationMethod).HasColumnName("authentication_method");
        builder.Property(c => c.SecretHash).HasColumnName("secret_hash");
    }
}
