using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AuthHardening_RefreshTokenRotation_StockHistoryReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---------------------------------------------------------------
            // Refresh tokens are now stored as a SHA-256 hash rather than in
            // plaintext, so no existing row can be matched against a presented
            // token. They are also about to gain a NOT NULL column under a
            // unique index — leaving them in place would collide on the empty
            // default. Clearing the table is the correct outcome: changing the
            // storage scheme invalidates every session.
            // ---------------------------------------------------------------
            migrationBuilder.Sql(@"DELETE FROM ""RefreshTokens"";");

            migrationBuilder.DropIndex(
                name: "IX_StockLedgerHistories_DepotId",
                table: "StockLedgerHistories");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_Token",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_UserId",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequests_DepotId",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "Token",
                table: "RefreshTokens");

            migrationBuilder.AlterColumn<string>(
                name: "TransactionType",
                table: "StockLedgerHistories",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                table: "StockLedgerHistories",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReplacedByTokenId",
                table: "RefreshTokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RevokedAt",
                table: "RefreshTokens",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TokenHash",
                table: "RefreshTokens",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            // ---------------------------------------------------------------
            // Pre-existing drift, not something this phase introduced.
            //
            // PurchaseRequest.Status became the PurchaseRequestStatus enum some
            // time after the initial migration, but no migration was generated —
            // so the column is still character varying(30) while EF now expects
            // an integer. Any query touching Status fails against the current
            // database.
            //
            // EF scaffolds a bare `ALTER COLUMN ... TYPE integer`, which
            // PostgreSQL rejects outright (no implicit varchar -> integer cast),
            // even on an empty table. The explicit USING maps the historical
            // status names onto their enum values.
            // ---------------------------------------------------------------
            // The column holds a mix of representations: rows written before the
            // enum change hold names ('Approved'), while anything written after it
            // went in through PostgreSQL's assignment cast as a numeric string
            // ('2'). Both are handled, so the conversion is not silently lossy.
            migrationBuilder.Sql(@"
                ALTER TABLE ""PurchaseRequests""
                ALTER COLUMN ""Status"" TYPE integer
                USING (
                    CASE
                        WHEN ""Status"" ~ '^[0-9]+$' THEN ""Status""::integer
                        WHEN ""Status"" = 'Pending'   THEN 1
                        WHEN ""Status"" = 'Approved'  THEN 2
                        WHEN ""Status"" = 'Rejected'  THEN 3
                        WHEN ""Status"" = 'Cancelled' THEN 4
                        ELSE 1
                    END
                );");

            migrationBuilder.CreateIndex(
                name: "IX_StockLedgerHistories_DepotId_PartId_ActionDate",
                table: "StockLedgerHistories",
                columns: new[] { "DepotId", "PartId", "ActionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId_IsRevoked",
                table: "RefreshTokens",
                columns: new[] { "UserId", "IsRevoked" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequests_DepotId_Status",
                table: "PurchaseRequests",
                columns: new[] { "DepotId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockLedgerHistories_DepotId_PartId_ActionDate",
                table: "StockLedgerHistories");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_UserId_IsRevoked",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequests_DepotId_Status",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "Reason",
                table: "StockLedgerHistories");

            migrationBuilder.DropColumn(
                name: "ReplacedByTokenId",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "RevokedAt",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "TokenHash",
                table: "RefreshTokens");

            migrationBuilder.AlterColumn<string>(
                name: "TransactionType",
                table: "StockLedgerHistories",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.AddColumn<string>(
                name: "Token",
                table: "RefreshTokens",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Mirror of the Up conversion. A bare cast would leave "1"/"2" in the
            // column rather than the names the old schema held.
            migrationBuilder.Sql(@"
                ALTER TABLE ""PurchaseRequests""
                ALTER COLUMN ""Status"" TYPE character varying(30)
                USING (
                    CASE ""Status""
                        WHEN 1 THEN 'Pending'
                        WHEN 2 THEN 'Approved'
                        WHEN 3 THEN 'Rejected'
                        WHEN 4 THEN 'Cancelled'
                        ELSE 'Pending'
                    END
                );");

            migrationBuilder.CreateIndex(
                name: "IX_StockLedgerHistories_DepotId",
                table: "StockLedgerHistories",
                column: "DepotId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_Token",
                table: "RefreshTokens",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                table: "RefreshTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequests_DepotId",
                table: "PurchaseRequests",
                column: "DepotId");
        }
    }
}
