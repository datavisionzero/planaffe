using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planaffe.Domain.Identities;

namespace Planaffe.Infrastructure.Persistence.Configurations;

internal sealed class McpGrantConfiguration : IEntityTypeConfiguration<McpGrant>
{
    public void Configure(EntityTypeBuilder<McpGrant> builder)
    {
        builder.ToTable("mcp_grant");
        builder.HasKey(g => g.CodeHash).HasName("pk_mcp_grant");
        builder.Property(g => g.CodeHash).HasColumnName("code_hash").ValueGeneratedNever();
        builder.Property(g => g.AgentTokenId).HasColumnName("agent_token_id");
        builder.Property(g => g.ClientId).HasColumnName("client_id");
        builder.Property(g => g.Resource).HasColumnName("resource");
        builder.Property(g => g.RedirectUri).HasColumnName("redirect_uri");
        builder.Property(g => g.Challenge).HasColumnName("challenge");
        builder.Property(g => g.ExpiresAt).HasColumnName("expires_at");
        builder.Property(g => g.AccessHash).HasColumnName("access_hash");
        builder.Property(g => g.AccessExpiresAt).HasColumnName("access_expires_at");
        builder.Property(g => g.RefreshHash).HasColumnName("refresh_hash");
        builder.HasIndex(g => g.AccessHash).IsUnique().HasFilter("access_hash is not null").HasDatabaseName("mcp_grant_access");
        builder.HasIndex(g => g.ExpiresAt).HasDatabaseName("mcp_grant_expiry");
        builder.HasOne<Token>().WithMany().HasForeignKey(g => g.AgentTokenId)
            .HasConstraintName("fk_mcp_grant_token").OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class McpRefreshTokenConfiguration : IEntityTypeConfiguration<McpRefreshToken>
{
    public void Configure(EntityTypeBuilder<McpRefreshToken> builder)
    {
        builder.ToTable("mcp_refresh_token");
        builder.HasKey(r => r.Hash).HasName("pk_mcp_refresh_token");
        builder.Property(r => r.Hash).HasColumnName("hash").ValueGeneratedNever();
        builder.Property(r => r.Grant).HasColumnName("grant_hash");
        builder.HasIndex(r => r.Grant).HasDatabaseName("mcp_refresh_grant");
        builder.HasOne<McpGrant>().WithMany().HasForeignKey(r => r.Grant)
            .HasConstraintName("fk_mcp_refresh_grant").OnDelete(DeleteBehavior.Cascade);
    }
}
