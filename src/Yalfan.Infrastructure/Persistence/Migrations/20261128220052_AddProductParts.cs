using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Each model's own parts (ADR 0033). Every model already entered gets the three inside parts
    /// a new model starts with, so old and new models read the same (decided 1405/09/08).
    /// </summary>
    public partial class AddProductParts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "product_parts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    place = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    stage_id = table.Column<Guid>(type: "uuid", nullable: true),
                    position = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_parts", x => x.id);
                    table.CheckConstraint("ck_product_parts_stage_on_outside_only", "(place = 'Outside') = (stage_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_product_parts_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_parts_stages_stage_id",
                        column: x => x.stage_id,
                        principalTable: "stages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_product_parts_product_id_name",
                table: "product_parts",
                columns: new[] { "product_id", "name" },
                unique: true,
                filter: "is_active");

            migrationBuilder.CreateIndex(
                name: "ix_product_parts_stage_id",
                table: "product_parts",
                column: "stage_id");

            // The names and order of ProductPart.WorkshopPartNames, written out because a
            // migration must keep doing what it did when it was written. Version 7 ids, as the
            // application makes them (PostgreSQL 18). Written by the migration, so these rows
            // have no audit entry, like the stages the first migration inserted (ADR 0018).
            migrationBuilder.Sql("""
                INSERT INTO product_parts (id, product_id, name, place, stage_id, position, is_active)
                SELECT uuidv7(), products.id, workshop.name, 'Inside', NULL, workshop.position, TRUE
                FROM products
                CROSS JOIN (VALUES ('اتوکاری', 1), ('یراق‌آلات و نصب', 2), ('بسته‌بندی', 3)) AS workshop (name, position);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "product_parts");
        }
    }
}
