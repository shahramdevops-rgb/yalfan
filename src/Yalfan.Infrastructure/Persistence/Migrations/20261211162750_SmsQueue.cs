using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SmsQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_sent_sms_mobile_number_sent_at",
                table: "sent_sms");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sent_sms_outcome",
                table: "sent_sms");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "sent_at",
                table: "sent_sms",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AlterColumn<string>(
                name: "provider",
                table: "sent_sms",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<int>(
                name: "attempts",
                table: "sent_sms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "delivery",
                table: "sent_sms",
                type: "character varying(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "delivery_checked_at",
                table: "sent_sms",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delivery_code",
                table: "sent_sms",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "local_id",
                table: "sent_sms",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "next_attempt_at",
                table: "sent_sms",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "queued_at",
                table: "sent_sms",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "values",
                table: "sent_sms",
                type: "jsonb",
                nullable: true);

            // The rows so far are login codes, recorded once sent and tried once (ADR 0054).
            migrationBuilder.Sql("UPDATE sent_sms SET queued_at = sent_at, attempts = 1;");

            migrationBuilder.CreateIndex(
                name: "ix_sent_sms_local_id",
                table: "sent_sms",
                column: "local_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sent_sms_mobile_number_queued_at",
                table: "sent_sms",
                columns: new[] { "mobile_number", "queued_at" });

            migrationBuilder.CreateIndex(
                name: "ix_sent_sms_next_attempt_at",
                table: "sent_sms",
                column: "next_attempt_at",
                filter: "outcome = 'Queued'");

            migrationBuilder.CreateIndex(
                name: "ix_sent_sms_sent_at",
                table: "sent_sms",
                column: "sent_at",
                filter: "outcome = 'Accepted' AND (delivery IS NULL OR delivery = 'Pending')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sent_sms_outcome",
                table: "sent_sms",
                sql: "(outcome = 'Queued' AND sent_at IS NULL AND provider_message_id IS NULL AND next_attempt_at IS NOT NULL AND delivery IS NULL) OR (outcome = 'Accepted' AND sent_at IS NOT NULL AND provider IS NOT NULL AND failure IS NULL AND next_attempt_at IS NULL) OR (outcome = 'Failed' AND sent_at IS NOT NULL AND failure IS NOT NULL AND provider_message_id IS NULL AND next_attempt_at IS NULL AND delivery IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sent_sms_values",
                table: "sent_sms",
                sql: "(local_id IS NULL) = (\"values\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_sent_sms_local_id",
                table: "sent_sms");

            migrationBuilder.DropIndex(
                name: "ix_sent_sms_mobile_number_queued_at",
                table: "sent_sms");

            migrationBuilder.DropIndex(
                name: "ix_sent_sms_next_attempt_at",
                table: "sent_sms");

            migrationBuilder.DropIndex(
                name: "ix_sent_sms_sent_at",
                table: "sent_sms");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sent_sms_outcome",
                table: "sent_sms");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sent_sms_values",
                table: "sent_sms");

            migrationBuilder.DropColumn(
                name: "attempts",
                table: "sent_sms");

            migrationBuilder.DropColumn(
                name: "delivery",
                table: "sent_sms");

            migrationBuilder.DropColumn(
                name: "delivery_checked_at",
                table: "sent_sms");

            migrationBuilder.DropColumn(
                name: "delivery_code",
                table: "sent_sms");

            migrationBuilder.DropColumn(
                name: "local_id",
                table: "sent_sms");

            migrationBuilder.DropColumn(
                name: "next_attempt_at",
                table: "sent_sms");

            migrationBuilder.DropColumn(
                name: "queued_at",
                table: "sent_sms");

            migrationBuilder.DropColumn(
                name: "values",
                table: "sent_sms");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "sent_at",
                table: "sent_sms",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "provider",
                table: "sent_sms",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_sent_sms_mobile_number_sent_at",
                table: "sent_sms",
                columns: new[] { "mobile_number", "sent_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sent_sms_outcome",
                table: "sent_sms",
                sql: "(outcome = 'Accepted' AND failure IS NULL) OR (outcome = 'Failed' AND failure IS NOT NULL AND provider_message_id IS NULL)");
        }
    }
}
