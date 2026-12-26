using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StockPurchaseOnShelf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "on_shelf_at_count",
                table: "stock_movements",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_movements_on_shelf",
                table: "stock_movements",
                sql: "on_shelf_at_count IS NULL OR kind = 'Purchase'");

            // As StockMovements wrote it, and one that takes another back repeats this answer too.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION guard_stock_movement() RETURNS trigger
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
                           OR taken_back.on_shelf_at_count IS DISTINCT FROM NEW.on_shelf_at_count
                           OR taken_back.reverses_id IS NOT NULL
                           OR NEW.recorded_at < taken_back.recorded_at THEN
                            RAISE EXCEPTION 'stock_movements: a row that takes another back repeats it, of the same material, and takes back none that does so itself';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // An answer dropped in silence would put a purchase the count has in it on the stock a second time.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM stock_movements WHERE on_shelf_at_count IS NOT NULL) THEN
                        RAISE EXCEPTION 'StockPurchaseOnShelf cannot be rolled back: a purchase says whether it was on the shelf';
                    END IF;
                END;
                $$;

                CREATE OR REPLACE FUNCTION guard_stock_movement() RETURNS trigger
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
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_movements_on_shelf",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "on_shelf_at_count",
                table: "stock_movements");
        }
    }
}
