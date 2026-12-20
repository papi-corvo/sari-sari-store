using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SariSariStore.Migrations
{
    /// <inheritdoc />
    public partial class RemoveBarcodeAndReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Remove the old receipt-only settings before SQLite rebuilds the Products table.
            migrationBuilder.Sql(
                "DELETE FROM Settings WHERE Key IN ('StoreAddress', 'ReceiptFooter');");

            migrationBuilder.DropIndex(
                name: "IX_Products_Barcode",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Barcode",
                table: "Products");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "INSERT OR IGNORE INTO Settings (Key, Value) VALUES ('StoreAddress', 'Island hometown');");
            migrationBuilder.Sql(
                "INSERT OR IGNORE INTO Settings (Key, Value) VALUES ('ReceiptFooter', 'Salamat po! Come again.');");

            migrationBuilder.AddColumn<string>(
                name: "Barcode",
                table: "Products",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_Barcode",
                table: "Products",
                column: "Barcode",
                unique: true);
        }
    }
}
