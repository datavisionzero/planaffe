using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planaffe.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMcpAuthorization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "mcp_client",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    redirect_uris = table.Column<string[]>(type: "text[]", nullable: false),
                    authentication_method = table.Column<string>(type: "text", nullable: false),
                    secret_hash = table.Column<byte[]>(type: "bytea", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "mcp_grant",
                columns: table => new
                {
                    code_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    agent_token_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_id = table.Column<string>(type: "text", nullable: false),
                    redirect_uri = table.Column<string>(type: "text", nullable: false),
                    resource = table.Column<string>(type: "text", nullable: false),
                    challenge = table.Column<string>(type: "text", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    access_hash = table.Column<byte[]>(type: "bytea", nullable: true),
                    access_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    refresh_hash = table.Column<byte[]>(type: "bytea", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_grant", x => x.code_hash);
                    table.ForeignKey(
                        name: "fk_mcp_grant_token",
                        column: x => x.agent_token_id,
                        principalTable: "token",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "mcp_refresh_token",
                columns: table => new
                {
                    hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    grant_hash = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_refresh_token", x => x.hash);
                    table.ForeignKey(
                        name: "fk_mcp_refresh_grant",
                        column: x => x.grant_hash,
                        principalTable: "mcp_grant",
                        principalColumn: "code_hash",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "mcp_grant_access",
                table: "mcp_grant",
                column: "access_hash",
                unique: true,
                filter: "access_hash is not null");

            migrationBuilder.CreateIndex(
                name: "mcp_grant_expiry",
                table: "mcp_grant",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "mcp_refresh_grant",
                table: "mcp_refresh_token",
                column: "grant_hash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mcp_client");

            migrationBuilder.DropTable(
                name: "mcp_refresh_token");

            migrationBuilder.DropTable(
                name: "mcp_grant");
        }
    }
}
