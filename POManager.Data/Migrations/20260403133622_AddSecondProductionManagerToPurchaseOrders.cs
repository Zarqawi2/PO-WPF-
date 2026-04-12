using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace POManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSecondProductionManagerToPurchaseOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "second_production_manager",
                table: "purchase_orders",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "second_production_manager",
                table: "purchase_orders");
        }
    }
}
