using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkOrders.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUsersWorkflowAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_work_orders_completed_at_target",
                table: "work_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_orders_lifecycle",
                table: "work_orders");

            migrationBuilder.AddColumn<int>(
                name: "assigned_to_id",
                table: "work_orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "created_by_id",
                table: "work_orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "short_close_reason",
                table: "work_orders",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "recorded_by_id",
                table: "production_records",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "machine_status_changes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "audit_entries",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    user_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    action = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    subject = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    subject_id = table.Column<long>(type: "bigint", nullable: false),
                    subject_label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    changes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_entries", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "data_protection_keys",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    friendly_name = table.Column<string>(type: "text", nullable: true),
                    xml = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_data_protection_keys", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    concurrency_stamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    full_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    must_change_password = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    search_text = table.Column<string>(type: "text", nullable: false, computedColumnSql: "lower(translate(user_name || ' ' || full_name, 'İIı', 'iii'))", stored: true),
                    user_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    normalized_user_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: true),
                    security_stamp = table.Column<string>(type: "text", nullable: true),
                    concurrency_stamp = table.Column<string>(type: "text", nullable: true),
                    phone_number = table.Column<string>(type: "text", nullable: true),
                    phone_number_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lockout_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    access_failed_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                    table.CheckConstraint("ck_users_not_blank", "btrim(user_name) <> '' AND btrim(full_name) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "work_order_runs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    work_order_id = table.Column<long>(type: "bigint", nullable: false),
                    machine_id = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    end_reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_order_runs", x => x.id);
                    table.CheckConstraint("ck_work_order_runs_end_reason", "(ended_at IS NULL) = (end_reason IS NULL)\nAND end_reason IN ('Paused', 'Fault', 'MachineStopped', 'Completed', 'ShortClosed', 'Cancelled')");
                    table.CheckConstraint("ck_work_order_runs_period", "ended_at >= started_at");
                    table.ForeignKey(
                        name: "fk_work_order_runs_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_order_runs_work_orders_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "role_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role_id = table.Column<int>(type: "integer", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role_claims", x => x.id);
                    table.ForeignKey(
                        name: "fk_role_claims_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_claims", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_claims_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_logins",
                columns: table => new
                {
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    provider_key = table.Column<string>(type: "text", nullable: false),
                    provider_display_name = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_logins", x => new { x.login_provider, x.provider_key });
                    table.ForeignKey(
                        name: "fk_user_logins_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_roles",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    role_id = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_roles", x => new { x.user_id, x.role_id });
                    table.ForeignKey(
                        name: "fk_user_roles_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_roles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_tokens",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_tokens", x => new { x.user_id, x.login_provider, x.name });
                    table.ForeignKey(
                        name: "fk_user_tokens_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "roles",
                columns: new[] { "id", "concurrency_stamp", "name", "normalized_name" },
                values: new object[,]
                {
                    { 1, "Operator", "Operator", "OPERATOR" },
                    { 2, "ShiftLead", "ShiftLead", "SHIFTLEAD" },
                    { 3, "Planner", "Planner", "PLANNER" },
                    { 4, "Maintenance", "Maintenance", "MAINTENANCE" },
                    { 5, "Management", "Management", "MANAGEMENT" },
                    { 6, "Admin", "Admin", "ADMIN" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_assigned_to_id_id",
                table: "work_orders",
                columns: new[] { "assigned_to_id", "id" },
                descending: new[] { false, true },
                filter: "assigned_to_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_created_by_id_id",
                table: "work_orders",
                columns: new[] { "created_by_id", "id" },
                descending: new[] { false, true },
                filter: "created_by_id IS NOT NULL");

            // Eski duruşların türü bilinmiyor: pasif makine kullanım dışı, bakımdakiler "diğer" sayılır.
            migrationBuilder.Sql("""
                UPDATE machine_status_changes SET category = CASE status WHEN 'Passive' THEN 'OutOfUse' ELSE 'Other' END
                WHERE status <> 'Active';
                """);

            // Başlamış işlere tarihlerinden birer çalışma aralığı oluşturulur.
            migrationBuilder.Sql("""
                INSERT INTO work_order_runs (work_order_id, machine_id, started_at, ended_at, end_reason)
                SELECT id, machine_id, started_at, CASE WHEN status IN ('Completed', 'Cancelled') THEN greatest(started_at, completed_at, cancelled_at) END,
                       CASE status WHEN 'Completed' THEN 'Completed' WHEN 'Cancelled' THEN 'Cancelled' END
                FROM work_orders WHERE started_at IS NOT NULL ORDER BY id;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_orders_completed_at_target",
                table: "work_orders",
                sql: "(status = 'Completed') = (produced_quantity = target_quantity OR short_close_reason IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_orders_lifecycle",
                table: "work_orders",
                sql: "(status NOT IN ('InProgress', 'Completed') OR started_at IS NOT NULL)\nAND (produced_quantity = 0 OR started_at IS NOT NULL)\nAND (status = 'Completed') = (completed_at IS NOT NULL)\nAND (status = 'Cancelled') = (cancelled_at IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_orders_short_close",
                table: "work_orders",
                sql: "short_close_reason IS NULL OR (btrim(short_close_reason) <> '' AND produced_quantity > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_machine_status_changes_category",
                table: "machine_status_changes",
                sql: "(status = 'Active') = (category IS NULL)\nAND category IN ('Breakdown', 'PlannedMaintenance', 'Setup', 'Material', 'NoStaff', 'OutOfUse', 'Other')");

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_subject_id",
                table: "audit_entries",
                columns: new[] { "subject", "id" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_user_id_id",
                table: "audit_entries",
                columns: new[] { "user_id", "id" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_role_claims_role_id",
                table: "role_claims",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "roles",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_claims_user_id",
                table: "user_claims",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_logins_user_id",
                table: "user_logins",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_roles_role_id",
                table: "user_roles",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "users",
                column: "normalized_email");

            migrationBuilder.CreateIndex(
                name: "ix_users_normalized_user_name",
                table: "users",
                column: "normalized_user_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_work_order_runs_machine_id_started_at",
                table: "work_order_runs",
                columns: new[] { "machine_id", "started_at" });

            migrationBuilder.CreateIndex(
                name: "ix_work_order_runs_work_order_id_id",
                table: "work_order_runs",
                columns: new[] { "work_order_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ux_work_order_runs_open",
                table: "work_order_runs",
                column: "machine_id",
                unique: true,
                filter: "ended_at IS NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_work_orders_users_assigned_to_id",
                table: "work_orders",
                column: "assigned_to_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_work_orders_users_created_by_id",
                table: "work_orders",
                column: "created_by_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_work_orders_users_assigned_to_id",
                table: "work_orders");

            migrationBuilder.DropForeignKey(
                name: "fk_work_orders_users_created_by_id",
                table: "work_orders");

            migrationBuilder.DropTable(
                name: "audit_entries");

            migrationBuilder.DropTable(
                name: "data_protection_keys");

            migrationBuilder.DropTable(
                name: "role_claims");

            migrationBuilder.DropTable(
                name: "user_claims");

            migrationBuilder.DropTable(
                name: "user_logins");

            migrationBuilder.DropTable(
                name: "user_roles");

            migrationBuilder.DropTable(
                name: "user_tokens");

            migrationBuilder.DropTable(
                name: "work_order_runs");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropIndex(
                name: "ix_work_orders_assigned_to_id_id",
                table: "work_orders");

            migrationBuilder.DropIndex(
                name: "ix_work_orders_created_by_id_id",
                table: "work_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_orders_completed_at_target",
                table: "work_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_orders_lifecycle",
                table: "work_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_orders_short_close",
                table: "work_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_machine_status_changes_category",
                table: "machine_status_changes");

            migrationBuilder.DropColumn(
                name: "assigned_to_id",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "created_by_id",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "short_close_reason",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "recorded_by_id",
                table: "production_records");

            migrationBuilder.DropColumn(
                name: "category",
                table: "machine_status_changes");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_orders_completed_at_target",
                table: "work_orders",
                sql: "(status = 'Completed') = (produced_quantity = target_quantity)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_orders_lifecycle",
                table: "work_orders",
                sql: "(status <> 'Pending' OR (started_at IS NULL AND produced_quantity = 0))\nAND (status NOT IN ('InProgress', 'Completed') OR started_at IS NOT NULL)\nAND (produced_quantity = 0 OR started_at IS NOT NULL)\nAND (status = 'Completed') = (completed_at IS NOT NULL)\nAND (status = 'Cancelled') = (cancelled_at IS NOT NULL)");
        }
    }
}
