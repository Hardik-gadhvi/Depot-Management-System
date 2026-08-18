using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequests_CreatedAt",
                table: "PurchaseRequests",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_CreatedAt",
                table: "PurchaseOrders",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Parts_PartName",
                table: "Parts",
                column: "PartName");

            migrationBuilder.CreateIndex(
                name: "IX_Parts_ReorderLevel",
                table: "Parts",
                column: "ReorderLevel");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptNotes_ReceivedDate",
                table: "GoodsReceiptNotes",
                column: "ReceivedDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequests_CreatedAt",
                table: "PurchaseRequests");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_CreatedAt",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_Parts_PartName",
                table: "Parts");

            migrationBuilder.DropIndex(
                name: "IX_Parts_ReorderLevel",
                table: "Parts");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptNotes_ReceivedDate",
                table: "GoodsReceiptNotes");
        }
    }
}
