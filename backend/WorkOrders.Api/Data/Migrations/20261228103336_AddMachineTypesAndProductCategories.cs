using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WorkOrders.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMachineTypesAndProductCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_machines_type",
                table: "machines");

            migrationBuilder.AddColumn<int>(
                name: "category_id",
                table: "products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "type_id",
                table: "machines",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "machine_types",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name_key = table.Column<string>(type: "text", nullable: false, computedColumnSql: "lower(translate(name, 'İIı', 'iii'))", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_machine_types", x => x.id);
                    table.CheckConstraint("ck_machine_types_not_blank", "btrim(name) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "product_categories",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name_key = table.Column<string>(type: "text", nullable: false, computedColumnSql: "lower(translate(name, 'İIı', 'iii'))", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_categories", x => x.id);
                    table.CheckConstraint("ck_product_categories_not_blank", "btrim(name) <> ''");
                });

            migrationBuilder.CreateIndex(
                name: "ix_products_category_id",
                table: "products",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_machines_type_id",
                table: "machines",
                column: "type_id");

            migrationBuilder.CreateIndex(
                name: "ix_machine_types_name_key",
                table: "machine_types",
                column: "name_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_product_categories_name_key",
                table: "product_categories",
                column: "name_key",
                unique: true);

            // Koddaki sabit tipler düzenlenebilir listeye taşınır; her makine kendi tipine bağlanır.
            migrationBuilder.Sql("""
                INSERT INTO machine_types (name) VALUES ('Pres'), ('CNC'), ('Torna'), ('Freze'), ('Kaynak'), ('Montaj'), ('Diğer');
                UPDATE machines m SET type_id = t.id
                FROM (VALUES ('Press', 'Pres'), ('Cnc', 'CNC'), ('Lathe', 'Torna'), ('Milling', 'Freze'),
                             ('Welding', 'Kaynak'), ('Assembly', 'Montaj'), ('Other', 'Diğer')) v (code, name)
                JOIN machine_types t ON t.name = v.name
                WHERE m.type = v.code;
                """);

            // Elle yazılmış kategoriler listeye taşınır. Yalnızca büyük/küçük harfi farklı olanlar birleşir, en çok kullanılan yazım kalır.
            migrationBuilder.Sql("""
                INSERT INTO product_categories (name)
                SELECT DISTINCT ON (key) category
                FROM (SELECT category, lower(translate(category, 'İIı', 'iii')) AS key, count(*) AS uses
                      FROM products WHERE btrim(category) <> '' GROUP BY category) c
                ORDER BY key, uses DESC, category;
                UPDATE products p SET category_id = c.id
                FROM product_categories c
                WHERE c.name_key = lower(translate(p.category, 'İIı', 'iii'));
                """);

            migrationBuilder.DropColumn(
                name: "category",
                table: "products");

            migrationBuilder.DropColumn(
                name: "type",
                table: "machines");

            migrationBuilder.AddForeignKey(
                name: "fk_machines_machine_types_type_id",
                table: "machines",
                column: "type_id",
                principalTable: "machine_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_products_product_categories_category_id",
                table: "products",
                column: "category_id",
                principalTable: "product_categories",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "products",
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

            // Sonradan eklenen tiplerin eski sürümde karşılığı yoktur; onlar "Diğer" olur.
            migrationBuilder.Sql("""
                UPDATE products p SET category = c.name FROM product_categories c WHERE c.id = p.category_id;
                UPDATE machines m SET type = v.code
                FROM (VALUES ('Press', 'Pres'), ('Cnc', 'CNC'), ('Lathe', 'Torna'), ('Milling', 'Freze'),
                             ('Welding', 'Kaynak'), ('Assembly', 'Montaj')) v (code, name)
                JOIN machine_types t ON t.name = v.name
                WHERE t.id = m.type_id;
                ALTER TABLE machines ALTER COLUMN type DROP DEFAULT;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_machines_machine_types_type_id",
                table: "machines");

            migrationBuilder.DropForeignKey(
                name: "fk_products_product_categories_category_id",
                table: "products");

            migrationBuilder.DropTable(
                name: "machine_types");

            migrationBuilder.DropTable(
                name: "product_categories");

            migrationBuilder.DropIndex(
                name: "ix_products_category_id",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_machines_type_id",
                table: "machines");

            migrationBuilder.DropColumn(
                name: "category_id",
                table: "products");

            migrationBuilder.DropColumn(
                name: "type_id",
                table: "machines");

            migrationBuilder.AddCheckConstraint(
                name: "ck_machines_type",
                table: "machines",
                sql: "type IN ('Press', 'Cnc', 'Lathe', 'Milling', 'Welding', 'Assembly', 'Other')");
        }
    }
}
