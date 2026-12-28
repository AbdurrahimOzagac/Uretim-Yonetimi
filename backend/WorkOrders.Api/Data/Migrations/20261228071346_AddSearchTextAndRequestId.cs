using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkOrders.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchTextAndRequestId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "request_id",
                table: "production_records",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "search_text",
                table: "products",
                type: "text",
                nullable: false,
                computedColumnSql: "lower(translate(stock_code || ' ' || name, 'İIı', 'iii'))",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "search_text",
                table: "machines",
                type: "text",
                nullable: false,
                computedColumnSql: "lower(translate(code || ' ' || name, 'İIı', 'iii'))",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "ix_production_records_request_id",
                table: "production_records",
                column: "request_id",
                unique: true,
                filter: "request_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_production_records_request_id",
                table: "production_records");

            migrationBuilder.DropColumn(
                name: "search_text",
                table: "products");

            migrationBuilder.DropColumn(
                name: "search_text",
                table: "machines");

            migrationBuilder.DropColumn(
                name: "request_id",
                table: "production_records");
        }
    }
}
