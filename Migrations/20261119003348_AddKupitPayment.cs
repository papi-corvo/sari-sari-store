using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SariSariStore.Migrations
{
    /// <inheritdoc />
    public partial class AddKupitPayment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "IsCredit",
                table: "Sales",
                newName: "Method");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Method",
                table: "Sales",
                newName: "IsCredit");
        }
    }
}
