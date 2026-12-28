using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkOrders.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDailySummariesAndShifts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_production_records_recorded_at",
                table: "production_records");

            migrationBuilder.AddColumn<DateOnly>(
                name: "day",
                table: "production_records",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<short>(
                name: "shift",
                table: "production_records",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.CreateTable(
                name: "factory_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    time_zone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    working_days = table.Column<int[]>(type: "integer[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_factory_settings", x => x.id);
                    table.CheckConstraint("ck_factory_settings_single", "id = 1");
                });

            migrationBuilder.CreateTable(
                name: "machine_time_daily",
                columns: table => new
                {
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    shift = table.Column<short>(type: "smallint", nullable: false),
                    machine_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    seconds = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_machine_time_daily", x => new { x.day, x.shift, x.machine_id, x.kind });
                });

            migrationBuilder.CreateTable(
                name: "production_daily",
                columns: table => new
                {
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    shift = table.Column<short>(type: "smallint", nullable: false),
                    machine_id = table.Column<int>(type: "integer", nullable: false),
                    product_id = table.Column<int>(type: "integer", nullable: false),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    quantity = table.Column<long>(type: "bigint", nullable: false),
                    scrap_quantity = table.Column<long>(type: "bigint", nullable: false),
                    ideal_seconds = table.Column<decimal>(type: "numeric(20,2)", precision: 20, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_production_daily", x => new { x.day, x.shift, x.machine_id, x.product_id, x.user_id });
                });

            migrationBuilder.CreateTable(
                name: "scrap_daily",
                columns: table => new
                {
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    shift = table.Column<short>(type: "smallint", nullable: false),
                    machine_id = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    quantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scrap_daily", x => new { x.day, x.shift, x.machine_id, x.reason });
                });

            migrationBuilder.CreateTable(
                name: "shifts",
                columns: table => new
                {
                    no = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shifts", x => x.no);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_created_at",
                table: "work_orders",
                column: "created_at");
            // Vardiya tanımının tek yeri: giriş, rapor, geçiş ve veri üretici bu fonksiyonları kullanır.
            migrationBuilder.Sql("""
                INSERT INTO factory_settings (id, time_zone, working_days) VALUES (1, 'Europe/Istanbul', '{1,2,3,4,5,6}');
                INSERT INTO shifts (no, name, start_time, end_time)
                VALUES (1, 'Gündüz', '08:00', '16:00'), (2, 'Akşam', '16:00', '00:00'), (3, 'Gece', '00:00', '08:00');

                -- Verilen günlerde başlayan vardiyaların gerçek başlangıç ve bitiş anları.
                CREATE FUNCTION shift_windows(p_from date, p_to date)
                RETURNS TABLE (day date, shift smallint, starts_at timestamptz, ends_at timestamptz)
                LANGUAGE sql STABLE ROWS 100 AS $$
                    SELECT d::date, s.no, (d + s.start_time) AT TIME ZONE f.time_zone,
                           (d + s.end_time + CASE WHEN s.end_time <= s.start_time THEN interval '1 day' ELSE interval '0' END) AT TIME ZONE f.time_zone
                    FROM factory_settings f
                    CROSS JOIN generate_series(p_from::timestamp, p_to::timestamp, interval '1 day') d
                    CROSS JOIN shifts s
                    WHERE extract(isodow FROM d)::int = ANY (f.working_days)
                $$;

                -- Bir anın günü ve vardiyası; vardiya saatleri dışındaysa takvim günü ve 0.
                CREATE FUNCTION shift_at(p_at timestamptz) RETURNS TABLE (day date, shift smallint)
                LANGUAGE sql STABLE ROWS 1 AS $$
                    SELECT coalesce(w.day, l.day), coalesce(w.shift, 0::smallint)
                    FROM (SELECT (p_at AT TIME ZONE time_zone)::date AS day FROM factory_settings) l
                    LEFT JOIN LATERAL (
                        SELECT x.day, x.shift FROM shift_windows(l.day - 1, l.day) x WHERE p_at >= x.starts_at AND p_at < x.ends_at LIMIT 1) w ON true
                $$;

                -- Bir aralığın her vardiyaya düşen süresi; vardiya dışı süre sayılmaz.
                CREATE FUNCTION shift_seconds(p_start timestamptz, p_end timestamptz) RETURNS TABLE (day date, shift smallint, seconds float8)
                LANGUAGE sql STABLE ROWS 3 AS $$
                    SELECT w.day, w.shift, extract(epoch FROM least(w.ends_at, p_end) - greatest(w.starts_at, p_start))::float8
                    FROM factory_settings f
                    CROSS JOIN LATERAL shift_windows((p_start AT TIME ZONE f.time_zone)::date - 1, (p_end AT TIME ZONE f.time_zone)::date) w
                    WHERE w.starts_at < p_end AND w.ends_at > p_start
                $$;

                -- Özetleri ham kayıtlardan baştan kurar. Normal kullanımda gerekmez.
                CREATE FUNCTION rebuild_summaries() RETURNS void LANGUAGE sql AS $$
                    TRUNCATE production_daily, scrap_daily, machine_time_daily;

                    INSERT INTO production_daily (day, shift, machine_id, product_id, user_id, quantity, scrap_quantity, ideal_seconds)
                    SELECT r.day, r.shift, w.machine_id, w.product_id, coalesce(r.recorded_by_id, 0), sum(r.quantity), sum(r.scrap_quantity),
                           sum((r.quantity::bigint + r.scrap_quantity) * w.unit_production_seconds)
                    FROM production_records r JOIN work_orders w ON w.id = r.work_order_id
                    WHERE r.voided_at IS NULL GROUP BY 1, 2, 3, 4, 5;

                    INSERT INTO scrap_daily (day, shift, machine_id, reason, quantity)
                    SELECT r.day, r.shift, w.machine_id, r.scrap_reason, sum(r.scrap_quantity)
                    FROM production_records r JOIN work_orders w ON w.id = r.work_order_id
                    WHERE r.voided_at IS NULL AND r.scrap_reason IS NOT NULL GROUP BY 1, 2, 3, 4;

                    INSERT INTO machine_time_daily (day, shift, machine_id, kind, seconds)
                    SELECT s.day, s.shift, t.machine_id, t.kind, sum(s.seconds)
                    FROM (SELECT machine_id, 'Run' AS kind, started_at, ended_at FROM work_order_runs WHERE ended_at IS NOT NULL
                          UNION ALL
                          SELECT machine_id, category, started_at, ended_at FROM machine_status_changes
                          WHERE ended_at IS NOT NULL AND category IS NOT NULL) t
                    CROSS JOIN LATERAL shift_seconds(t.started_at, t.ended_at) s
                    GROUP BY 1, 2, 3, 4;
                $$;

                -- Eski kayıtların vardiyası girildikleri saatten bulunur.
                UPDATE production_records r SET day = s.day, shift = s.shift
                FROM production_records x CROSS JOIN LATERAL shift_at(x.recorded_at) s WHERE x.id = r.id;
                ALTER TABLE production_records ALTER COLUMN day DROP DEFAULT, ALTER COLUMN shift DROP DEFAULT;

                SELECT rebuild_summaries();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION rebuild_summaries, shift_seconds, shift_at, shift_windows;");

            migrationBuilder.DropTable(
                name: "factory_settings");

            migrationBuilder.DropTable(
                name: "machine_time_daily");

            migrationBuilder.DropTable(
                name: "production_daily");

            migrationBuilder.DropTable(
                name: "scrap_daily");

            migrationBuilder.DropTable(
                name: "shifts");

            migrationBuilder.DropIndex(
                name: "ix_work_orders_created_at",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "day",
                table: "production_records");

            migrationBuilder.DropColumn(
                name: "shift",
                table: "production_records");

            migrationBuilder.CreateIndex(
                name: "ix_production_records_recorded_at",
                table: "production_records",
                column: "recorded_at",
                filter: "voided_at IS NULL")
                .Annotation("Npgsql:IndexInclude", new[] { "quantity", "scrap_quantity", "scrap_reason" });
        }
    }
}
