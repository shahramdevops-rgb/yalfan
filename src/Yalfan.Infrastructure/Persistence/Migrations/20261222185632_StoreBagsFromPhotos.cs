using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The store's bags come from their photos (task 11.4i): a photo belongs to a bag of its own,
    /// <c>product_patterns</c>, no longer to a fabric and colour of the model, and keeps the colours guessed
    /// from it. The photos already stored are test data only (docs/ROADMAP.md, 11.4i): each fabric and colour
    /// that has some becomes one bag with that fabric, numbered in the order its first photo came, and keeps
    /// its photos and their order. They are not guessed again: their colours stay empty, since a guess made
    /// again would be code for data that is thrown away.
    /// </summary>
    public partial class StoreBagsFromPhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "product_patterns",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    fabric_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_patterns", x => x.id);
                    table.CheckConstraint("ck_product_patterns_number_positive", "number > 0");
                    table.ForeignKey(
                        name: "fk_product_patterns_fabrics_fabric_id",
                        column: x => x.fabric_id,
                        principalTable: "fabrics",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_patterns_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_product_patterns_fabric_id",
                table: "product_patterns",
                column: "fabric_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_patterns_product_id_number",
                table: "product_patterns",
                columns: new[] { "product_id", "number" },
                unique: true);

            // Added, not renamed from fabric_id as the tool proposed: a fabric's id is not a bag's.
            migrationBuilder.AddColumn<Guid>(
                name: "pattern_id",
                table: "product_photos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "colours",
                table: "product_photos",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            // One bag per fabric and colour that has photos, those taken off included, so their rows
            // still name a bag for the history. uuidv7(), time-ordered as the API makes ids (PostgreSQL 18).
            migrationBuilder.Sql("""
                CREATE TEMPORARY TABLE photo_bags ON COMMIT DROP AS
                SELECT uuidv7() AS id, product_id, fabric_id, colour_id,
                       ROW_NUMBER() OVER (PARTITION BY product_id ORDER BY MIN(added_at), fabric_id, colour_id) AS number,
                       MIN(added_at) AS created_at
                FROM product_photos
                GROUP BY product_id, fabric_id, colour_id;

                INSERT INTO product_patterns (id, product_id, number, fabric_id, created_at)
                SELECT id, product_id, number, fabric_id, created_at FROM photo_bags;

                UPDATE product_photos AS photo
                SET pattern_id = bag.id
                FROM photo_bags AS bag
                WHERE photo.product_id = bag.product_id
                  AND photo.fabric_id = bag.fabric_id
                  AND photo.colour_id = bag.colour_id;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "pattern_id",
                table: "product_photos",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.DropForeignKey(
                name: "fk_product_photos_colours_colour_id",
                table: "product_photos");

            migrationBuilder.DropForeignKey(
                name: "fk_product_photos_fabrics_fabric_id",
                table: "product_photos");

            migrationBuilder.DropIndex(
                name: "ix_product_photos_colour_id",
                table: "product_photos");

            migrationBuilder.DropIndex(
                name: "ix_product_photos_fabric_id",
                table: "product_photos");

            migrationBuilder.DropIndex(
                name: "ix_product_photos_product_id_fabric_id_colour_id",
                table: "product_photos");

            migrationBuilder.DropColumn(
                name: "colour_id",
                table: "product_photos");

            migrationBuilder.DropColumn(
                name: "fabric_id",
                table: "product_photos");

            migrationBuilder.CreateIndex(
                name: "ix_product_photos_product_id",
                table: "product_photos",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_photos_pattern_id",
                table: "product_photos",
                column: "pattern_id");

            migrationBuilder.AddForeignKey(
                name: "fk_product_photos_product_patterns_pattern_id",
                table: "product_photos",
                column: "pattern_id",
                principalTable: "product_patterns",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <summary>
        /// Refused while there is a photo: a bag made from its photos has no colour of production's list to go
        /// back to, and one would be made up for each of them. A database that must go back with its photos
        /// is restored from its backup instead. With none, as in a test that rolls back over it, the old
        /// columns come back.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM product_photos) THEN
                        RAISE EXCEPTION 'StoreBagsFromPhotos cannot be rolled back: product_photos holds photos, whose bags have no colour to go back to';
                    END IF;
                END;
                $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_product_photos_product_patterns_pattern_id",
                table: "product_photos");

            migrationBuilder.DropIndex(
                name: "ix_product_photos_pattern_id",
                table: "product_photos");

            migrationBuilder.DropIndex(
                name: "ix_product_photos_product_id",
                table: "product_photos");

            migrationBuilder.DropColumn(
                name: "colours",
                table: "product_photos");

            migrationBuilder.DropColumn(
                name: "pattern_id",
                table: "product_photos");

            migrationBuilder.DropTable(
                name: "product_patterns");

            migrationBuilder.AddColumn<Guid>(
                name: "fabric_id",
                table: "product_photos",
                type: "uuid",
                nullable: false);

            migrationBuilder.AddColumn<Guid>(
                name: "colour_id",
                table: "product_photos",
                type: "uuid",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "ix_product_photos_colour_id",
                table: "product_photos",
                column: "colour_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_photos_fabric_id",
                table: "product_photos",
                column: "fabric_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_photos_product_id_fabric_id_colour_id",
                table: "product_photos",
                columns: new[] { "product_id", "fabric_id", "colour_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_product_photos_colours_colour_id",
                table: "product_photos",
                column: "colour_id",
                principalTable: "colours",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_product_photos_fabrics_fabric_id",
                table: "product_photos",
                column: "fabric_id",
                principalTable: "fabrics",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
