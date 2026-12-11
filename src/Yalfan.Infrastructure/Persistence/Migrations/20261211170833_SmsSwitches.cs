using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SmsSwitches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sms_switches",
                columns: table => new
                {
                    group = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    is_on = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sms_switches", x => x.group);
                });

            // One switch per group of messages, every one on (ADR 0055; `docs/design/sms.md`).
            // Inserted here rather than with HasData, as the stages are, so the owner's turns are
            // never compared against seed data. Written by the migration, so they have no audit
            // entry; the owner's first turn is the first. A group added later comes with a
            // migration that inserts its row.
            migrationBuilder.InsertData(
                table: "sms_switches",
                columns: ["group", "is_on"],
                values: new object[,]
                {
                    { "contractor_work", true },
                    { "contractor_money", true },
                    { "late", true },
                });

            migrationBuilder.CreateIndex(
                name: "ix_sent_sms_queued_at",
                table: "sent_sms",
                column: "queued_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sms_switches");

            migrationBuilder.DropIndex(
                name: "ix_sent_sms_queued_at",
                table: "sent_sms");
        }
    }
}
