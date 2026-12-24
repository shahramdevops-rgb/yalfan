using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A model is made of no fabric and no colour (task 2.12c, ADR 0082): its bags of each fabric, colour and
    /// size go, and the colour list with them. Nothing points at them since an order counts pieces per size
    /// (<c>OrderPiecesPerSize</c>) and the store's bags come from their photos (<c>StoreBagsFromPhotos</c>). The
    /// fabrics stay, which those bags name, and so does what the audit says of the rows dropped.
    /// </summary>
    public partial class ModelsWithoutFabricsAndColours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "colour_translations");

            migrationBuilder.DropTable(
                name: "product_variants");

            migrationBuilder.DropTable(
                name: "colours");
        }

        /// <summary>
        /// The tables come back empty: the rows were dropped with them, and a database that must have them
        /// again is restored from its backup.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "colours",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_colours", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "colour_translations",
                columns: table => new
                {
                    colour_id = table.Column<Guid>(type: "uuid", nullable: false),
                    locale = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_colour_translations", x => new { x.colour_id, x.locale });
                    table.ForeignKey(
                        name: "fk_colour_translations_colours_colour_id",
                        column: x => x.colour_id,
                        principalTable: "colours",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "product_variants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    colour_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fabric_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: true),
                    size_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sku = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_variants", x => x.id);
                    table.ForeignKey(
                        name: "fk_product_variants_colours_colour_id",
                        column: x => x.colour_id,
                        principalTable: "colours",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_variants_fabrics_fabric_id",
                        column: x => x.fabric_id,
                        principalTable: "fabrics",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_variants_product_sizes_size_id",
                        column: x => x.size_id,
                        principalTable: "product_sizes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_variants_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_colour_translations_locale_name",
                table: "colour_translations",
                columns: new[] { "locale", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_product_variants_colour_id",
                table: "product_variants",
                column: "colour_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_variants_fabric_id",
                table: "product_variants",
                column: "fabric_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_variants_product_id_fabric_id_colour_id_size_id",
                table: "product_variants",
                columns: new[] { "product_id", "fabric_id", "colour_id", "size_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_product_variants_product_id_number",
                table: "product_variants",
                columns: new[] { "product_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_product_variants_size_id",
                table: "product_variants",
                column: "size_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_variants_sku",
                table: "product_variants",
                column: "sku",
                unique: true);
        }
    }
}
