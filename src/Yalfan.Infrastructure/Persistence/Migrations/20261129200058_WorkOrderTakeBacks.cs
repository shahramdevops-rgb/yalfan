using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkOrderTakeBacks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_work_order_deliveries_counts_not_negative",
                table: "work_order_deliveries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_order_deliveries_counts_some",
                table: "work_order_deliveries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_order_deliveries_reason_on_reversal",
                table: "work_order_deliveries");

            migrationBuilder.AddColumn<Guid>(
                name: "moved_to_work_order_id",
                table: "work_order_deliveries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "taken_back",
                table: "work_order_deliveries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "ix_work_order_deliveries_moved_to_work_order_id",
                table: "work_order_deliveries",
                column: "moved_to_work_order_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_order_deliveries_counts_not_negative",
                table: "work_order_deliveries",
                sql: "accepted >= 0 AND rework >= 0 AND rejected >= 0 AND taken_back >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_order_deliveries_counts_some",
                table: "work_order_deliveries",
                sql: "accepted + rework + rejected + taken_back > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_order_deliveries_moved_on_take_back",
                table: "work_order_deliveries",
                sql: "moved_to_work_order_id IS NULL OR taken_back > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_order_deliveries_reason",
                table: "work_order_deliveries",
                sql: "(reason IS NOT NULL) = (reverses_id IS NOT NULL OR (taken_back > 0 AND moved_to_work_order_id IS NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_order_deliveries_taken_back_alone",
                table: "work_order_deliveries",
                sql: "taken_back = 0 OR (accepted = 0 AND rework = 0 AND rejected = 0 AND reverses_id IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_work_order_deliveries_work_orders_moved_to_work_order_id",
                table: "work_order_deliveries",
                column: "moved_to_work_order_id",
                principalTable: "work_orders",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // The guard of ADR 0035, with what pieces taken back add (ADR 0036): a take-back is
            // never reversed; a move gives its pieces to one new work order of the same order and
            // part, to another contractor, with exactly the pieces taken back, so no piece is given
            // out twice even by a bug or a hand-written query; and a cancelled work order takes no
            // row at all. As before, no sum of counts: the work order's revision keeps two saves
            // through the API apart.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION guard_work_order_delivery() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    reversed work_order_deliveries%ROWTYPE;
                    taken_from work_orders%ROWTYPE;
                    moved_to work_orders%ROWTYPE;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'work_order_deliveries are never changed or deleted: % is not allowed', TG_OP;
                    END IF;

                    IF EXISTS (SELECT 1 FROM work_order_deliveries
                               WHERE work_order_id = NEW.work_order_id
                                 AND taken_back > 0 AND moved_to_work_order_id IS NULL) THEN
                        RAISE EXCEPTION 'work_order_deliveries: a cancelled work order takes no more rows';
                    END IF;

                    IF NEW.reverses_id IS NOT NULL THEN
                        SELECT * INTO reversed FROM work_order_deliveries WHERE id = NEW.reverses_id;
                        IF NOT FOUND
                           OR reversed.work_order_id <> NEW.work_order_id
                           OR reversed.reverses_id IS NOT NULL
                           OR reversed.taken_back <> 0
                           OR (reversed.accepted, reversed.rework, reversed.rejected)
                              IS DISTINCT FROM (NEW.accepted, NEW.rework, NEW.rejected)
                           OR EXISTS (SELECT 1 FROM work_order_deliveries WHERE reverses_id = NEW.reverses_id) THEN
                            RAISE EXCEPTION 'work_order_deliveries: a reversal takes back one check of its work order, once, with its counts';
                        END IF;
                    END IF;

                    IF NEW.moved_to_work_order_id IS NOT NULL THEN
                        SELECT * INTO taken_from FROM work_orders WHERE id = NEW.work_order_id;
                        SELECT * INTO moved_to FROM work_orders WHERE id = NEW.moved_to_work_order_id;
                        IF NOT FOUND
                           OR moved_to.production_order_id <> taken_from.production_order_id
                           OR moved_to.part_id <> taken_from.part_id
                           OR moved_to.contractor_id = taken_from.contractor_id
                           OR moved_to.quantity <> NEW.taken_back
                           OR EXISTS (SELECT 1 FROM work_order_deliveries
                                      WHERE moved_to_work_order_id = NEW.moved_to_work_order_id) THEN
                            RAISE EXCEPTION 'work_order_deliveries: a move gives the pieces taken back to one new work order of its order and part, to another contractor';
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
            // Rows of pieces taken back have no place in the table as it was: say so plainly
            // instead of failing later on a check constraint.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM work_order_deliveries WHERE taken_back > 0) THEN
                        RAISE EXCEPTION 'WorkOrderTakeBacks cannot be rolled back: work_order_deliveries holds pieces taken back';
                    END IF;
                END;
                $$;
                """);

            // The guard as ADR 0035 wrote it, before take-backs.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION guard_work_order_delivery() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    reversed work_order_deliveries%ROWTYPE;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'work_order_deliveries are never changed or deleted: % is not allowed', TG_OP;
                    END IF;

                    IF NEW.reverses_id IS NOT NULL THEN
                        SELECT * INTO reversed FROM work_order_deliveries WHERE id = NEW.reverses_id;
                        IF NOT FOUND
                           OR reversed.work_order_id <> NEW.work_order_id
                           OR reversed.reverses_id IS NOT NULL
                           OR (reversed.accepted, reversed.rework, reversed.rejected)
                              IS DISTINCT FROM (NEW.accepted, NEW.rework, NEW.rejected)
                           OR EXISTS (SELECT 1 FROM work_order_deliveries WHERE reverses_id = NEW.reverses_id) THEN
                            RAISE EXCEPTION 'work_order_deliveries: a reversal takes back one check of its work order, once, with its counts';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_work_order_deliveries_work_orders_moved_to_work_order_id",
                table: "work_order_deliveries");

            migrationBuilder.DropIndex(
                name: "ix_work_order_deliveries_moved_to_work_order_id",
                table: "work_order_deliveries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_order_deliveries_counts_not_negative",
                table: "work_order_deliveries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_order_deliveries_counts_some",
                table: "work_order_deliveries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_order_deliveries_moved_on_take_back",
                table: "work_order_deliveries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_order_deliveries_reason",
                table: "work_order_deliveries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_order_deliveries_taken_back_alone",
                table: "work_order_deliveries");

            migrationBuilder.DropColumn(
                name: "moved_to_work_order_id",
                table: "work_order_deliveries");

            migrationBuilder.DropColumn(
                name: "taken_back",
                table: "work_order_deliveries");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_order_deliveries_counts_not_negative",
                table: "work_order_deliveries",
                sql: "accepted >= 0 AND rework >= 0 AND rejected >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_order_deliveries_counts_some",
                table: "work_order_deliveries",
                sql: "accepted + rework + rejected > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_order_deliveries_reason_on_reversal",
                table: "work_order_deliveries",
                sql: "(reverses_id IS NULL) = (reason IS NULL)");
        }
    }
}
