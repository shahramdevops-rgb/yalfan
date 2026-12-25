using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StockMovements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "stock_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    material_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    unit = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    occurred_on = table.Column<DateOnly>(type: "date", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reverses_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_movements", x => x.id);
                    table.CheckConstraint("ck_stock_movements_amount", "amount >= 0 AND amount <= 1000000 AND (amount > 0 OR kind = 'Count')");
                    table.CheckConstraint("ck_stock_movements_kind", "kind IN ('Purchase', 'Count')");
                    table.CheckConstraint("ck_stock_movements_not_self", "reverses_id IS NULL OR reverses_id <> id");
                    table.CheckConstraint("ck_stock_movements_number", "number > 0");
                    table.CheckConstraint("ck_stock_movements_reason", "(reason IS NOT NULL) = (reverses_id IS NOT NULL)");
                    table.CheckConstraint("ck_stock_movements_reason_not_blank", "reason ~ '[^[:space:]]'");
                    table.ForeignKey(
                        name: "fk_stock_movements_materials_material_id",
                        column: x => x.material_id,
                        principalTable: "materials",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_movements_stock_movements_reverses_id",
                        column: x => x.reverses_id,
                        principalTable: "stock_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_material_id_number",
                table: "stock_movements",
                columns: new[] { "material_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_reverses_id",
                table: "stock_movements",
                column: "reverses_id",
                unique: true,
                filter: "reverses_id IS NOT NULL");

            // Append-only (ADR 0004): a row is never changed or deleted, takes the next number of its material, and is
            // in the unit the material has now. One that takes another back repeats it: the same material, kind, amount,
            // unit and day, of a row that takes none back itself. That a row is taken back once is the unique index's.
            // The material is locked against a change of its unit until the row is committed, so the two cannot cross.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_stock_movement() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    material_unit materials.unit%TYPE;
                    taken_back stock_movements%ROWTYPE;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'stock_movements are never changed or deleted: % is not allowed', TG_OP;
                    END IF;

                    SELECT unit INTO material_unit FROM materials WHERE id = NEW.material_id FOR SHARE;
                    IF material_unit IS DISTINCT FROM NEW.unit THEN
                        RAISE EXCEPTION 'stock_movements: a row is in its material''s unit';
                    END IF;

                    IF NEW.number <> COALESCE(
                           (SELECT max(number) FROM stock_movements WHERE material_id = NEW.material_id), 0) + 1 THEN
                        RAISE EXCEPTION 'stock_movements: a row takes the next number of its material';
                    END IF;

                    IF NEW.reverses_id IS NOT NULL THEN
                        SELECT * INTO taken_back FROM stock_movements WHERE id = NEW.reverses_id;
                        IF NOT FOUND
                           OR taken_back.material_id <> NEW.material_id
                           OR taken_back.kind <> NEW.kind
                           OR taken_back.amount <> NEW.amount
                           OR taken_back.unit <> NEW.unit
                           OR taken_back.occurred_on <> NEW.occurred_on
                           OR taken_back.reverses_id IS NOT NULL
                           OR NEW.recorded_at < taken_back.recorded_at THEN
                            RAISE EXCEPTION 'stock_movements: a row that takes another back repeats it, of the same material, and takes back none that does so itself';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER stock_movements_append_only
                    BEFORE INSERT OR UPDATE OR DELETE ON stock_movements
                    FOR EACH ROW EXECUTE FUNCTION guard_stock_movement();

                CREATE TRIGGER stock_movements_no_truncate
                    BEFORE TRUNCATE ON stock_movements
                    FOR EACH STATEMENT EXECUTE FUNCTION guard_stock_movement();

                CREATE FUNCTION guard_material_unit() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM stock_movements m
                         WHERE m.material_id = NEW.id
                           AND m.reverses_id IS NULL
                           AND NOT EXISTS (SELECT 1 FROM stock_movements r WHERE r.reverses_id = m.id)) THEN
                        RAISE EXCEPTION 'materials: the unit is kept while a purchase or a count stands in it';
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER materials_unit_kept
                    BEFORE UPDATE ON materials
                    FOR EACH ROW WHEN (OLD.unit IS DISTINCT FROM NEW.unit) EXECUTE FUNCTION guard_material_unit();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // What was counted cannot be counted again: rolling back must never drop it in silence.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM stock_movements) THEN
                        RAISE EXCEPTION 'StockMovements cannot be rolled back: stock_movements holds rows';
                    END IF;
                END;
                $$;

                DROP TRIGGER materials_unit_kept ON materials;
                DROP FUNCTION guard_material_unit();
                DROP TRIGGER stock_movements_no_truncate ON stock_movements;
                DROP TRIGGER stock_movements_append_only ON stock_movements;
                DROP FUNCTION guard_stock_movement();
                """);

            migrationBuilder.DropTable(
                name: "stock_movements");
        }
    }
}
