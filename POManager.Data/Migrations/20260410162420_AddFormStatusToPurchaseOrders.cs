using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace POManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFormStatusToPurchaseOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "form_status",
                table: "purchase_orders",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "In Progress");

            migrationBuilder.AddCheckConstraint(
                name: "ck_purchase_orders_form_status_valid",
                table: "purchase_orders",
                sql: "form_status in ('In Progress', 'Completed')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_purchase_orders_form_status_valid",
                table: "purchase_orders");

            migrationBuilder.DropColumn(
                name: "form_status",
                table: "purchase_orders");
        }
    }
}
