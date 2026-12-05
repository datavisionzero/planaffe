using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planaffe.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCyclesAndPersonalInbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cycle",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    started_by = table.Column<Guid>(type: "uuid", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finished_by = table.Column<Guid>(type: "uuid", nullable: true),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cycle", x => x.id);
                    table.CheckConstraint("ck_cycle_dates", "start_date <= end_date");
                    table.CheckConstraint("ck_cycle_lifecycle", "(started_by is null) = (started_at is null) and (finished_by is null) = (finished_at is null) and (finished_at is null or started_at is not null)");
                    table.ForeignKey(
                        name: "FK_cycle_identity_finished_by",
                        column: x => x.finished_by,
                        principalTable: "identity",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_cycle_identity_started_by",
                        column: x => x.started_by,
                        principalTable: "identity",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_cycle_project_project_id",
                        column: x => x.project_id,
                        principalTable: "project",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "inbox_entry",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    issue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    read = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inbox_entry", x => x.id);
                    table.ForeignKey(
                        name: "FK_inbox_entry_identity_recipient_id",
                        column: x => x.recipient_id,
                        principalTable: "identity",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_inbox_entry_issue_issue_id",
                        column: x => x.issue_id,
                        principalTable: "issue",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_inbox_entry_question_question_id",
                        column: x => x.question_id,
                        principalTable: "question",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cycle_assignment",
                columns: table => new
                {
                    issue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cycle_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cycle_assignment", x => x.issue_id);
                    table.ForeignKey(
                        name: "FK_cycle_assignment_cycle_cycle_id",
                        column: x => x.cycle_id,
                        principalTable: "cycle",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_cycle_assignment_issue_issue_id",
                        column: x => x.issue_id,
                        principalTable: "issue",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cycle_snapshot",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cycle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    issue_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cycle_snapshot", x => x.id);
                    table.ForeignKey(
                        name: "FK_cycle_snapshot_cycle_cycle_id",
                        column: x => x.cycle_id,
                        principalTable: "cycle",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_cycle_snapshot_issue_issue_id",
                        column: x => x.issue_id,
                        principalTable: "issue",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cycle_project_id_start_date",
                table: "cycle",
                columns: new[] { "project_id", "start_date" });

            migrationBuilder.CreateIndex(
                name: "cycle_active",
                table: "cycle",
                column: "project_id",
                unique: true,
                filter: "started_at is not null and finished_at is null");

            migrationBuilder.CreateIndex(
                name: "IX_cycle_assignment_cycle_id",
                table: "cycle_assignment",
                column: "cycle_id");

            migrationBuilder.CreateIndex(
                name: "IX_cycle_snapshot_cycle_id",
                table: "cycle_snapshot",
                column: "cycle_id");

            migrationBuilder.CreateIndex(
                name: "IX_cycle_snapshot_issue_id",
                table: "cycle_snapshot",
                column: "issue_id");

            migrationBuilder.CreateIndex(
                name: "inbox_recipient",
                table: "inbox_entry",
                columns: new[] { "recipient_id", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cycle_assignment");

            migrationBuilder.DropTable(
                name: "cycle_snapshot");

            migrationBuilder.DropTable(
                name: "inbox_entry");

            migrationBuilder.DropTable(
                name: "cycle");
        }
    }
}
