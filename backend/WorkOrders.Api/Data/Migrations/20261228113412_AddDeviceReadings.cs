using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkOrders.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceReadings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "device_id",
                table: "machines",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "device_readings",
                columns: table => new
                {
                    machine_id = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    device_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    state = table.Column<short>(type: "smallint", nullable: false),
                    counter = table.Column<long>(type: "bigint", nullable: false),
                    fault_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    temperature = table.Column<float>(type: "real", nullable: false),
                    current = table.Column<float>(type: "real", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_device_readings", x => new { x.machine_id, x.at });
                    table.CheckConstraint("ck_device_readings_counter", "counter >= 0");
                    table.CheckConstraint("ck_device_readings_state", "state IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "fk_device_readings_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "machine_live",
                columns: table => new
                {
                    machine_id = table.Column<int>(type: "integer", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    clock_error = table.Column<bool>(type: "boolean", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    state = table.Column<short>(type: "smallint", nullable: true),
                    state_since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    counter = table.Column<long>(type: "bigint", nullable: true),
                    fault_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    temperature = table.Column<float>(type: "real", nullable: true),
                    current = table.Column<float>(type: "real", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_machine_live", x => x.machine_id);
                    table.ForeignKey(
                        name: "fk_machine_live_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_machines_device_id",
                table: "machines",
                column: "device_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_device_readings_at",
                table: "device_readings",
                column: "at")
                .Annotation("Npgsql:IndexMethod", "brin");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "device_readings");

            migrationBuilder.DropTable(
                name: "machine_live");

            migrationBuilder.DropIndex(
                name: "ix_machines_device_id",
                table: "machines");

            migrationBuilder.DropColumn(
                name: "device_id",
                table: "machines");
        }
    }
}
