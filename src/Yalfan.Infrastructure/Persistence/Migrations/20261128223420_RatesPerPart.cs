using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The piece rates move from model × stage to one of a model's outside parts (task 2.0c,
    /// ADR 0033). The rates entered per stage were test data on the developer's machine only, and
    /// are dropped, not converted (proposed 1405/09/08, left unanswered and so taken as written,
    /// then accepted with the plan of 2.0c, which named it): converting them would make parts named
    /// after stages, and parts and rates are never deleted.
    /// </summary>
    public partial class RatesPerPart : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The only time the append-only table is emptied: its truncate trigger is switched off
            // for this statement alone, inside the migration's transaction, and on again at once.
            // Their audit entries stay (audit_entries is append-only too); no row is left to read
            // them by.
            EmptyRates(migrationBuilder);

            migrationBuilder.DropForeignKey(
                name: "fk_piece_rates_products_product_id",
                table: "piece_rates");

            migrationBuilder.DropForeignKey(
                name: "fk_piece_rates_stages_stage_id",
                table: "piece_rates");

            migrationBuilder.DropIndex(
                name: "ix_piece_rates_product_id_stage_id_starts_on",
                table: "piece_rates");

            migrationBuilder.DropIndex(
                name: "ix_piece_rates_stage_id",
                table: "piece_rates");

            // Dropped and added, not renamed as the tool proposed: a stage's id is not a part's.
            migrationBuilder.DropColumn(
                name: "product_id",
                table: "piece_rates");

            migrationBuilder.DropColumn(
                name: "stage_id",
                table: "piece_rates");

            migrationBuilder.AddColumn<Guid>(
                name: "part_id",
                table: "piece_rates",
                type: "uuid",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "ix_piece_rates_part_id_starts_on",
                table: "piece_rates",
                columns: new[] { "part_id", "starts_on" });

            migrationBuilder.AddForeignKey(
                name: "fk_piece_rates_product_parts_part_id",
                table: "piece_rates",
                column: "part_id",
                principalTable: "product_parts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <summary>
        /// Refused: going back would have to empty the append-only rate table again, because a
        /// part's rate cannot become a stage's, and by then the rates per part are real money that
        /// a routine rollback must never erase (found in the review of 2.0c). A database that must
        /// go back is restored from its backup instead.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException(
                "RatesPerPart cannot be undone: a part's rate is not a stage's, and undoing it would erase the append-only rates.");

        private static void EmptyRates(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""
                ALTER TABLE piece_rates DISABLE TRIGGER piece_rates_no_truncate;
                TRUNCATE piece_rates;
                ALTER TABLE piece_rates ENABLE TRIGGER piece_rates_no_truncate;
                """);
    }
}
