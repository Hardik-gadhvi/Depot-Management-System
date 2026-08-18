using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentNumberSequences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "goods_receipt_number_seq");

            migrationBuilder.CreateSequence(
                name: "purchase_order_number_seq");

            migrationBuilder.CreateSequence(
                name: "purchase_request_number_seq");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropSequence(
                name: "goods_receipt_number_seq");

            migrationBuilder.DropSequence(
                name: "purchase_order_number_seq");

            migrationBuilder.DropSequence(
                name: "purchase_request_number_seq");
        }
    }
}
