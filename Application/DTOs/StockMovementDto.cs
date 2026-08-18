using System;

namespace Application.DTOs
{
    /// <summary>
    /// One row of the stock ledger history.
    ///
    /// This is the audit trail: every movement, signed, with the balance it
    /// produced and the document that caused it. Replaying the movements for a
    /// depot/part must land on the current <c>StockLedger</c> figure — which is
    /// what makes a missed or duplicated posting detectable rather than invisible.
    /// </summary>
    public class StockMovementDto
    {
        public Guid Id { get; set; }

        public Guid DepotId { get; set; }
        public string DepotName { get; set; } = null!;

        public Guid PartId { get; set; }
        public string PartCode { get; set; } = null!;
        public string PartName { get; set; } = null!;
        public string Unit { get; set; } = null!;

        /// <summary>Signed: positive for receipts, negative for issues.</summary>
        public decimal QuantityChanged { get; set; }

        /// <summary>The balance immediately after this movement.</summary>
        public decimal BalanceAfter { get; set; }

        /// <summary>GRN, ISSUE or ADJUSTMENT.</summary>
        public string TransactionType { get; set; } = null!;

        public string? Reason { get; set; }

        public DateTime ActionDate { get; set; }
        public Guid ActionByUserId { get; set; }
        public string? ActionByUserName { get; set; }

        /// <summary>The GRN or issue that caused this movement, when there was one.</summary>
        public Guid? SourceDocumentId { get; set; }

        /// <summary>Resolved separately — SourceDocumentId is polymorphic, so it has no foreign key.</summary>
        public string? SourceDocumentNumber { get; set; }
    }
}
