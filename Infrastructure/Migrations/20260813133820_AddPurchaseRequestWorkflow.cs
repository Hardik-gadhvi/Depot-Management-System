using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPurchaseRequestWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---------------------------------------------------------------
            // PurchaseRequestStatus gained Draft and Submitted, and was
            // renumbered so the values read in lifecycle order. EF cannot
            // scaffold this: the column is an int before and after, so nothing
            // in the model tells it the meaning of each value changed.
            //
            //   old 1 Pending    -> new 2 Submitted   (same meaning, clearer name)
            //   old 2 Approved   -> new 3 Approved
            //   old 3 Rejected   -> new 4 Rejected
            //   old 4 Cancelled  -> new 5 Cancelled
            //                       new 1 Draft is newly introduced
            //
            // A single UPDATE with CASE is safe: PostgreSQL evaluates the
            // expression against each row's pre-update value, so the shifts
            // cannot collide with one another.
            // ---------------------------------------------------------------
            migrationBuilder.Sql(@"
                UPDATE ""PurchaseRequests""
                SET ""Status"" = CASE ""Status""
                    WHEN 4 THEN 5
                    WHEN 3 THEN 4
                    WHEN 2 THEN 3
                    WHEN 1 THEN 2
                    ELSE ""Status""
                END;");

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAt",
                table: "PurchaseRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "PurchaseRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledByUserId",
                table: "PurchaseRequests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RejectedAt",
                table: "PurchaseRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RejectedByUserId",
                table: "PurchaseRequests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "PurchaseRequests",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "PurchaseRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubmittedByUserId",
                table: "PurchaseRequests",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Reverse the renumbering. Draft (new 1) has no equivalent in the old
            // scheme, so those rows collapse to Pending — the closest prior state.
            migrationBuilder.Sql(@"
                UPDATE ""PurchaseRequests""
                SET ""Status"" = CASE ""Status""
                    WHEN 1 THEN 1
                    WHEN 2 THEN 1
                    WHEN 3 THEN 2
                    WHEN 4 THEN 3
                    WHEN 5 THEN 4
                    ELSE ""Status""
                END;");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "CancelledByUserId",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "RejectedAt",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "RejectedByUserId",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "SubmittedByUserId",
                table: "PurchaseRequests");
        }
    }
}
