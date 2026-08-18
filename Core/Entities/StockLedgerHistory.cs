using System;

namespace Core.Entities
{
    public class StockLedgerHistory : HistoryBaseEntity
    {
        public Guid DepotId { get; set; }
        public Depot Depot { get; set; } = null!;

        public Guid PartId { get; set; }
        public Part Part { get; set; } = null!;

        /// <summary>Signed: positive for receipts, negative for issues.</summary>
        public decimal QuantityChanged { get; set; }

        /// <summary>
        /// The resulting balance immediately after this movement.
        ///
        /// Denormalised on purpose: it makes the ledger self-verifying. Replaying
        /// the history for a part must land on the StockLedger balance, so a
        /// missed or duplicated posting is detectable rather than invisible.
        /// </summary>
        public decimal BalanceAfter { get; set; }

        /// <summary>
        /// One of <see cref="Core.Enums.TransactionType"/>, stored by name.
        /// Previously the issue reason was concatenated into this column
        /// ("ISSUE - Workshop"), which made it impossible to filter by movement type.
        /// </summary>
        public string TransactionType { get; set; } = null!;

        /// <summary>Free-text context for the movement. Null for system-generated rows.</summary>
        public string? Reason { get; set; }

        /// <summary>
        /// The document that caused this movement — a GRN or a stock issue.
        /// Lets a balance be traced back to its source without guessing by timestamp.
        /// </summary>
        public Guid? SourceDocumentId { get; set; }
    }
}
