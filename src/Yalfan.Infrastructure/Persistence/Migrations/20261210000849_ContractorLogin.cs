using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A contractor's login account (ADR 0046): <c>users.contractor_id</c>, one account per
    /// contractor, and an account for every contractor already in the database; and the number each
    /// session was opened with, which every renewal checks (point 9).
    /// </summary>
    public partial class ContractorLogin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "contractor_id",
                table: "users",
                type: "uuid",
                nullable: true);

            // A session opened before this has no number to check, so every one ends here and its
            // user logs in again with a code, once. Sessions are not audited: nothing is lost.
            migrationBuilder.Sql("DELETE FROM refresh_tokens;");

            migrationBuilder.AddColumn<string>(
                name: "mobile_number",
                table: "refresh_tokens",
                type: "character varying(11)",
                maxLength: 11,
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "ix_users_contractor_id",
                table: "users",
                column: "contractor_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_contractor_account",
                table: "users",
                sql: "(role = 'Contractor') = (contractor_id IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_users_contractors_contractor_id",
                table: "users",
                column: "contractor_id",
                principalTable: "contractors",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Every contractor made before this task gets the account the panel now makes with
            // him, with his name, his active flag and the time he was added. In SQL, so it writes
            // no audit entry, as the login numbers' migration did (ADR 0026): each contractor is in
            // the audit already, and the account is derived from him.
            migrationBuilder.Sql("""
                INSERT INTO users (id, full_name, role, is_active, created_at, contractor_id)
                SELECT uuidv7(), full_name, 'Contractor', is_active, created_at, id FROM contractors;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The older code knows no contractor role: the accounts go, with their codes and
            // sessions, which point at them.
            migrationBuilder.Sql("""
                DELETE FROM otp_codes
                WHERE user_id IN (SELECT id FROM users WHERE contractor_id IS NOT NULL);
                DELETE FROM refresh_tokens
                WHERE user_id IN (SELECT id FROM users WHERE contractor_id IS NOT NULL);
                DELETE FROM users WHERE contractor_id IS NOT NULL;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_users_contractors_contractor_id",
                table: "users");

            migrationBuilder.DropIndex(
                name: "ix_users_contractor_id",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "ck_users_contractor_account",
                table: "users");

            migrationBuilder.DropColumn(
                name: "contractor_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "mobile_number",
                table: "refresh_tokens");
        }
    }
}
