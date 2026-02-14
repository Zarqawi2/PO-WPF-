using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace POManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "companies_settings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    address1 = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    address2 = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    address3 = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    postal_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    logo_path = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    units_csv = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    managers_csv = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    default_form_creator = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    default_production_manager = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    default_manager = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    admin_pin_hash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_companies_settings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "purchase_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    form_no = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    po_date = table.Column<DateOnly>(type: "date", nullable: false),
                    to_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    company_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    address1 = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    address2 = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    address3 = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    postal_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    form_creator = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    production_manager = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    manager = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_orders", x => x.id);
                    table.CheckConstraint("ck_purchase_orders_form_no_not_empty", "length(trim(form_no)) > 0");
                    table.CheckConstraint("ck_purchase_orders_to_name_not_empty", "length(trim(to_name)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "purchase_order_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    po_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_no = table.Column<int>(type: "integer", nullable: false),
                    model_no = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    item_name = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    qty = table.Column<int>(type: "integer", nullable: false),
                    unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    plan_number = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_order_items", x => x.id);
                    table.CheckConstraint("ck_purchase_order_items_item_name_not_empty", "length(trim(item_name)) > 0");
                    table.CheckConstraint("ck_purchase_order_items_qty_positive", "qty >= 1");
                    table.CheckConstraint("ck_purchase_order_items_unit_not_empty", "length(trim(unit)) > 0");
                    table.ForeignKey(
                        name: "FK_purchase_order_items_purchase_orders_po_id",
                        column: x => x.po_id,
                        principalTable: "purchase_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_purchase_order_items_po_id",
                table: "purchase_order_items",
                column: "po_id");

            migrationBuilder.CreateIndex(
                name: "ux_purchase_order_items_po_line_no",
                table: "purchase_order_items",
                columns: new[] { "po_id", "line_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_purchase_orders_form_no",
                table: "purchase_orders",
                column: "form_no",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "companies_settings");

            migrationBuilder.DropTable(
                name: "purchase_order_items");

            migrationBuilder.DropTable(
                name: "purchase_orders");
        }
    }
}
