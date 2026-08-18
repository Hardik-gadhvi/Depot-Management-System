using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class HardenStockLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceiptItems_Parts_PartId",
                table: "GoodsReceiptItems");

            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceiptNotes_PurchaseOrders_PurchaseOrderId",
                table: "GoodsReceiptNotes");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrderItems_Parts_PartId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrders_PurchaseRequests_PurchaseRequestId",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrderItems_PurchaseOrderId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptItems_GoodsReceiptNoteId",
                table: "GoodsReceiptItems");

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "StockLedgers",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<decimal>(
                name: "BalanceAfter",
                table: "StockLedgerHistories",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceDocumentId",
                table: "StockLedgerHistories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "OrderNumber",
                table: "PurchaseOrders",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "GrnNumber",
                table: "GoodsReceiptNotes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<Guid>(
                name: "DepotId",
                table: "GoodsReceiptNotes",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "GoodsReceiptNotes",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            // ---------------------------------------------------------------
            // BACKFILL 1 — GoodsReceiptNotes.DepotId
            //
            // The column is scaffolded NOT NULL defaulting to an all-zero GUID,
            // and a foreign key to Depots is added further down. Left as-is the
            // FK would fail, because no depot has that id. The receiving depot is
            // recoverable from the order's originating request.
            // ---------------------------------------------------------------
            migrationBuilder.Sql(@"
                UPDATE ""GoodsReceiptNotes"" g
                SET ""DepotId"" = pr.""DepotId""
                FROM ""PurchaseOrders"" po
                JOIN ""PurchaseRequests"" pr ON pr.""Id"" = po.""PurchaseRequestId""
                WHERE po.""Id"" = g.""PurchaseOrderId""
                  AND g.""DepotId"" = '00000000-0000-0000-0000-000000000000';");

            // Any receipt whose depot still cannot be derived would break the FK.
            // Fail loudly here rather than leaving a dangling reference.
            migrationBuilder.Sql(@"
                DO $$
                DECLARE orphaned int;
                BEGIN
                    SELECT COUNT(*) INTO orphaned FROM ""GoodsReceiptNotes""
                    WHERE ""DepotId"" = '00000000-0000-0000-0000-000000000000';

                    IF orphaned > 0 THEN
                        RAISE EXCEPTION
                            'Cannot derive DepotId for % goods receipt note(s). Resolve before migrating.',
                            orphaned;
                    END IF;
                END $$;");

            // ---------------------------------------------------------------
            // BACKFILL 2 — correct the legacy goods-receipt lines
            //
            // The existing receipt records 0.00 on every line even though stock
            // was posted, because ReceivedQuantity was not validated at the time.
            // Left at zero, the new over-receipt guard would think nothing had
            // been received and happily allow the full ordered quantity again,
            // on top of stock that already exists.
            //
            // Each line is set to what is actually held, capped at what was
            // ordered — a receipt may never exceed its order, and one part
            // (ENG-OIL-15W40) holds more than was ordered on this PO. The
            // residual is not attributable to this order and is picked up by the
            // reconciliation below instead.
            // ---------------------------------------------------------------
            migrationBuilder.Sql(@"
                UPDATE ""GoodsReceiptItems"" gri
                SET ""ReceivedQuantity"" = corrected.""Quantity""
                FROM (
                    SELECT line.""Id"",
                           LEAST(COALESCE(sl.""AvailableQuantity"", 0), poi.""Quantity"") AS ""Quantity""
                    FROM ""GoodsReceiptItems"" line
                    JOIN ""GoodsReceiptNotes"" g ON g.""Id"" = line.""GoodsReceiptNoteId""
                    JOIN ""PurchaseOrderItems"" poi
                      ON poi.""PurchaseOrderId"" = g.""PurchaseOrderId""
                     AND poi.""PartId"" = line.""PartId""
                    LEFT JOIN ""StockLedgers"" sl
                      ON sl.""DepotId"" = g.""DepotId"" AND sl.""PartId"" = line.""PartId""
                    WHERE line.""ReceivedQuantity"" = 0
                ) corrected
                WHERE corrected.""Id"" = gri.""Id"" AND corrected.""Quantity"" > 0;");

            // ---------------------------------------------------------------
            // BACKFILL 3 — reconcile history to the ledger
            //
            // The ledger balances are treated as the truth; the history does not
            // currently sum to them. Rather than rewrite the existing movements —
            // which would destroy the audit trail this work exists to protect —
            // a single ADJUSTMENT entry per part records the difference, exactly
            // as an opening-balance correction would be posted in practice.
            //
            // Attributed to the system user (all-zero GUID), the same convention
            // the seeder uses.
            // ---------------------------------------------------------------
            migrationBuilder.Sql(@"
                INSERT INTO ""StockLedgerHistories""
                    (""Id"", ""DepotId"", ""PartId"", ""QuantityChanged"", ""BalanceAfter"",
                     ""TransactionType"", ""Reason"", ""SourceDocumentId"",
                     ""ActionDate"", ""ActionByUserId"", ""CreatedAt"", ""CreatedBy"", ""IsActive"")
                SELECT gen_random_uuid(),
                       sl.""DepotId"",
                       sl.""PartId"",
                       sl.""AvailableQuantity"" - COALESCE(prior.""Total"", 0),
                       sl.""AvailableQuantity"",
                       'ADJUSTMENT',
                       'Opening balance reconciliation',
                       NULL,
                       now(),
                       '00000000-0000-0000-0000-000000000000',
                       now(),
                       '00000000-0000-0000-0000-000000000000',
                       true
                FROM ""StockLedgers"" sl
                LEFT JOIN (
                    SELECT ""DepotId"", ""PartId"", SUM(""QuantityChanged"") AS ""Total""
                    FROM ""StockLedgerHistories""
                    GROUP BY ""DepotId"", ""PartId""
                ) prior ON prior.""DepotId"" = sl.""DepotId"" AND prior.""PartId"" = sl.""PartId""
                WHERE sl.""AvailableQuantity"" - COALESCE(prior.""Total"", 0) <> 0;");

            // ---------------------------------------------------------------
            // BACKFILL 4 — StockLedgerHistories.BalanceAfter
            //
            // The running total of QuantityChanged per depot/part in movement
            // order. With the reconciliation above in place, the final value for
            // each part now lands exactly on its ledger balance, so the history
            // is verifiable by replay from here on.
            // ---------------------------------------------------------------
            migrationBuilder.Sql(@"
                WITH running AS (
                    SELECT ""Id"",
                           SUM(""QuantityChanged"") OVER (
                               PARTITION BY ""DepotId"", ""PartId""
                               ORDER BY ""ActionDate"", ""Id""
                               ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW
                           ) AS ""Balance""
                    FROM ""StockLedgerHistories""
                )
                UPDATE ""StockLedgerHistories"" h
                SET ""BalanceAfter"" = running.""Balance""
                FROM running
                WHERE running.""Id"" = h.""Id"";");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockLedgers_AvailableQuantity_NonNegative",
                table: "StockLedgers",
                sql: "\"AvailableQuantity\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_StockLedgerHistories_SourceDocumentId",
                table: "StockLedgerHistories",
                column: "SourceDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_OrderNumber",
                table: "PurchaseOrders",
                column: "OrderNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderItems_PurchaseOrderId_PartId",
                table: "PurchaseOrderItems",
                columns: new[] { "PurchaseOrderId", "PartId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptNotes_DepotId",
                table: "GoodsReceiptNotes",
                column: "DepotId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptNotes_GrnNumber",
                table: "GoodsReceiptNotes",
                column: "GrnNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptNotes_IdempotencyKey",
                table: "GoodsReceiptNotes",
                column: "IdempotencyKey",
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptItems_GoodsReceiptNoteId_PartId",
                table: "GoodsReceiptItems",
                columns: new[] { "GoodsReceiptNoteId", "PartId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceiptItems_Parts_PartId",
                table: "GoodsReceiptItems",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceiptNotes_Depots_DepotId",
                table: "GoodsReceiptNotes",
                column: "DepotId",
                principalTable: "Depots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceiptNotes_PurchaseOrders_PurchaseOrderId",
                table: "GoodsReceiptNotes",
                column: "PurchaseOrderId",
                principalTable: "PurchaseOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrderItems_Parts_PartId",
                table: "PurchaseOrderItems",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrders_PurchaseRequests_PurchaseRequestId",
                table: "PurchaseOrders",
                column: "PurchaseRequestId",
                principalTable: "PurchaseRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceiptItems_Parts_PartId",
                table: "GoodsReceiptItems");

            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceiptNotes_Depots_DepotId",
                table: "GoodsReceiptNotes");

            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceiptNotes_PurchaseOrders_PurchaseOrderId",
                table: "GoodsReceiptNotes");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrderItems_Parts_PartId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrders_PurchaseRequests_PurchaseRequestId",
                table: "PurchaseOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockLedgers_AvailableQuantity_NonNegative",
                table: "StockLedgers");

            migrationBuilder.DropIndex(
                name: "IX_StockLedgerHistories_SourceDocumentId",
                table: "StockLedgerHistories");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_OrderNumber",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrderItems_PurchaseOrderId_PartId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptNotes_DepotId",
                table: "GoodsReceiptNotes");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptNotes_GrnNumber",
                table: "GoodsReceiptNotes");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptNotes_IdempotencyKey",
                table: "GoodsReceiptNotes");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptItems_GoodsReceiptNoteId_PartId",
                table: "GoodsReceiptItems");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "StockLedgers");

            migrationBuilder.DropColumn(
                name: "BalanceAfter",
                table: "StockLedgerHistories");

            migrationBuilder.DropColumn(
                name: "SourceDocumentId",
                table: "StockLedgerHistories");

            migrationBuilder.DropColumn(
                name: "DepotId",
                table: "GoodsReceiptNotes");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "GoodsReceiptNotes");

            migrationBuilder.AlterColumn<string>(
                name: "OrderNumber",
                table: "PurchaseOrders",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "GrnNumber",
                table: "GoodsReceiptNotes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderItems_PurchaseOrderId",
                table: "PurchaseOrderItems",
                column: "PurchaseOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptItems_GoodsReceiptNoteId",
                table: "GoodsReceiptItems",
                column: "GoodsReceiptNoteId");

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceiptItems_Parts_PartId",
                table: "GoodsReceiptItems",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceiptNotes_PurchaseOrders_PurchaseOrderId",
                table: "GoodsReceiptNotes",
                column: "PurchaseOrderId",
                principalTable: "PurchaseOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrderItems_Parts_PartId",
                table: "PurchaseOrderItems",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrders_PurchaseRequests_PurchaseRequestId",
                table: "PurchaseOrders",
                column: "PurchaseRequestId",
                principalTable: "PurchaseRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
