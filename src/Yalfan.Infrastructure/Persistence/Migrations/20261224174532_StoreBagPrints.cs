using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StoreBagPrints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "prints",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prints", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "print_translations",
                columns: table => new
                {
                    locale = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    print_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_print_translations", x => new { x.print_id, x.locale });
                    table.ForeignKey(
                        name: "fk_print_translations_prints_print_id",
                        column: x => x.print_id,
                        principalTable: "prints",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "product_pattern_prints",
                columns: table => new
                {
                    print_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pattern_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_pattern_prints", x => new { x.pattern_id, x.print_id });
                    table.ForeignKey(
                        name: "fk_product_pattern_prints_prints_print_id",
                        column: x => x.print_id,
                        principalTable: "prints",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_pattern_prints_product_patterns_pattern_id",
                        column: x => x.pattern_id,
                        principalTable: "product_patterns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_print_translations_locale_name",
                table: "print_translations",
                columns: new[] { "locale", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_product_pattern_prints_print_id",
                table: "product_pattern_prints",
                column: "print_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "print_translations");

            migrationBuilder.DropTable(
                name: "product_pattern_prints");

            migrationBuilder.DropTable(
                name: "prints");
        }
    }
}
