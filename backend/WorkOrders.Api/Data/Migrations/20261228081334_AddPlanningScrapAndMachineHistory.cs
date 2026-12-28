using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WorkOrders.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanningScrapAndMachineHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_production_records_quantity",
                table: "production_records");

            migrationBuilder.AddColumn<DateOnly>(
                name: "due_date",
                table: "work_orders",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "note",
                table: "work_orders",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "priority",
                table: "work_orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Normal");

            migrationBuilder.AddColumn<long>(
                name: "scrap_quantity",
                table: "work_orders",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<decimal>(
                name: "unit_production_seconds",
                table: "work_orders",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "products",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "products",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "unit",
                table: "products",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Piece");

            migrationBuilder.AddColumn<string>(
                name: "operator_name",
                table: "production_records",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "scrap_quantity",
                table: "production_records",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "scrap_reason",
                table: "production_records",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "voided_at",
                table: "production_records",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "location",
                table: "machines",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "model",
                table: "machines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "next_maintenance_date",
                table: "machines",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "serial_number",
                table: "machines",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "type",
                table: "machines",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Other");

            migrationBuilder.CreateTable(
                name: "machine_status_changes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    machine_id = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_machine_status_changes", x => x.id);
                    table.CheckConstraint("ck_machine_status_changes_period", "ended_at IS NULL OR ended_at >= started_at");
                    table.CheckConstraint("ck_machine_status_changes_status", "status IN ('Active', 'Passive', 'Maintenance')");
                    table.ForeignKey(
                        name: "fk_machine_status_changes_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Mevcut iş emirleri birim süreyi ürünlerinden alır.
            migrationBuilder.Sql(
                """
                UPDATE work_orders w SET unit_production_seconds = p.unit_production_seconds
                FROM products p WHERE p.id = w.product_id;
                """);

            // Mevcut makinelerin geçmişi şu anki durumlarıyla başlar.
            migrationBuilder.Sql(
                """
                INSERT INTO machine_status_changes (machine_id, status, started_at)
                SELECT id, status, created_at FROM machines;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_due_date",
                table: "work_orders",
                column: "due_date",
                filter: "status IN ('Pending', 'InProgress')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_orders_priority",
                table: "work_orders",
                sql: "priority IN ('Low', 'Normal', 'High', 'Urgent')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_orders_scrap_quantity",
                table: "work_orders",
                sql: "scrap_quantity >= 0 AND (scrap_quantity = 0 OR started_at IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_orders_unit_production_seconds",
                table: "work_orders",
                sql: "unit_production_seconds > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_unit",
                table: "products",
                sql: "unit IN ('Piece', 'Set', 'Package', 'Box')");

            migrationBuilder.CreateIndex(
                name: "ix_production_records_recorded_at",
                table: "production_records",
                column: "recorded_at",
                filter: "voided_at IS NULL")
                .Annotation("Npgsql:IndexInclude", new[] { "quantity", "scrap_quantity", "scrap_reason" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_production_records_quantity",
                table: "production_records",
                sql: "quantity >= 0 AND scrap_quantity >= 0 AND (quantity > 0 OR scrap_quantity > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_production_records_scrap_reason",
                table: "production_records",
                sql: "(scrap_quantity = 0) = (scrap_reason IS NULL)\nAND scrap_reason IN ('Material', 'MachineFault', 'Setup', 'OperatorError', 'OutOfTolerance', 'Other')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_machines_type",
                table: "machines",
                sql: "type IN ('Press', 'Cnc', 'Lathe', 'Milling', 'Welding', 'Assembly', 'Other')");

            migrationBuilder.CreateIndex(
                name: "ix_machine_status_changes_machine_id_id",
                table: "machine_status_changes",
                columns: new[] { "machine_id", "id" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_machine_status_changes_current",
                table: "machine_status_changes",
                column: "machine_id",
                unique: true,
                filter: "ended_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "machine_status_changes");

            migrationBuilder.DropIndex(
                name: "ix_work_orders_due_date",
                table: "work_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_orders_priority",
                table: "work_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_orders_scrap_quantity",
                table: "work_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_orders_unit_production_seconds",
                table: "work_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_unit",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_production_records_recorded_at",
                table: "production_records");

            migrationBuilder.DropCheckConstraint(
                name: "ck_production_records_quantity",
                table: "production_records");

            migrationBuilder.DropCheckConstraint(
                name: "ck_production_records_scrap_reason",
                table: "production_records");

            migrationBuilder.DropCheckConstraint(
                name: "ck_machines_type",
                table: "machines");

            migrationBuilder.DropColumn(
                name: "due_date",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "note",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "priority",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "scrap_quantity",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "unit_production_seconds",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "category",
                table: "products");

            migrationBuilder.DropColumn(
                name: "description",
                table: "products");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "products");

            migrationBuilder.DropColumn(
                name: "unit",
                table: "products");

            migrationBuilder.DropColumn(
                name: "operator_name",
                table: "production_records");

            migrationBuilder.DropColumn(
                name: "scrap_quantity",
                table: "production_records");

            migrationBuilder.DropColumn(
                name: "scrap_reason",
                table: "production_records");

            migrationBuilder.DropColumn(
                name: "voided_at",
                table: "production_records");

            migrationBuilder.DropColumn(
                name: "location",
                table: "machines");

            migrationBuilder.DropColumn(
                name: "model",
                table: "machines");

            migrationBuilder.DropColumn(
                name: "next_maintenance_date",
                table: "machines");

            migrationBuilder.DropColumn(
                name: "serial_number",
                table: "machines");

            migrationBuilder.DropColumn(
                name: "type",
                table: "machines");

            migrationBuilder.AddCheckConstraint(
                name: "ck_production_records_quantity",
                table: "production_records",
                sql: "quantity > 0");
        }
    }
}
