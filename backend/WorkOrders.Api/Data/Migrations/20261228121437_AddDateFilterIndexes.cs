using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkOrders.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDateFilterIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_work_orders_due_date_all",
                table: "work_orders",
                column: "due_date");

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_at",
                table: "audit_entries",
                column: "at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_work_orders_due_date_all",
                table: "work_orders");

            migrationBuilder.DropIndex(
                name: "ix_audit_entries_at",
                table: "audit_entries");
        }
    }
}
