using Core.Entities;
using Core.Enums;
using Core.Exceptions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services
{
    /// <summary>
    /// The single path by which stock changes.
    ///
    /// Receipts and issues previously each maintained the ledger and its history
    /// in their own loop, which is how they drifted — one wrote a history row per
    /// movement and computed nothing, the other concatenated its reason into the
    /// transaction type. Funnelling both through here means the balance, the audit
    /// row and the running total are produced by one piece of code.
    ///
    /// Callers are responsible for the transaction; this only stages the changes.
    /// </summary>
    internal sealed class StockPoster
    {
        private readonly DataContext _context;

        public StockPoster(DataContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Applies a signed movement to a depot/part balance and writes the audit
        /// row, returning the resulting balance.
        /// </summary>
        /// <param name="quantityChanged">Positive to receive, negative to issue.</param>
        public async Task<decimal> PostAsync(
            Guid depotId,
            Guid partId,
            decimal quantityChanged,
            TransactionType transactionType,
            Guid actionByUserId,
            DateTime occurredAt,
            Guid? sourceDocumentId,
            string? reason,
            CancellationToken cancellationToken)
        {
            if (quantityChanged == 0)
                throw new BusinessRuleException("A stock movement cannot be zero.");

            // Tracked deliberately: the balance is read, adjusted and written, and
            // the xmin concurrency token has to be loaded for the update to be
            // checked against a concurrent one.
            var ledger = await _context.StockLedgers
                .FirstOrDefaultAsync(
                    x => x.DepotId == depotId && x.PartId == partId,
                    cancellationToken);

            if (ledger is null)
            {
                if (quantityChanged < 0)
                {
                    throw new BusinessRuleException(
                        "The selected part is not stocked at this depot.");
                }

                ledger = new StockLedger
                {
                    Id = Guid.NewGuid(),
                    DepotId = depotId,
                    PartId = partId,
                    AvailableQuantity = 0,
                    CreatedAt = occurredAt,
                    CreatedBy = actionByUserId,
                    IsActive = true
                };

                await _context.StockLedgers.AddAsync(ledger, cancellationToken);
            }

            var newBalance = ledger.AvailableQuantity + quantityChanged;

            // Checked here as well as by the database CHECK constraint. The
            // constraint is the guarantee; this is what turns a violation into a
            // message naming the shortfall instead of a driver error.
            if (newBalance < 0)
            {
                throw new BusinessRuleException(
                    $"Insufficient stock: {ledger.AvailableQuantity} available, " +
                    $"{Math.Abs(quantityChanged)} requested.");
            }

            ledger.AvailableQuantity = newBalance;

            await _context.StockLedgerHistories.AddAsync(new StockLedgerHistory
            {
                Id = Guid.NewGuid(),
                DepotId = depotId,
                PartId = partId,
                QuantityChanged = quantityChanged,
                BalanceAfter = newBalance,
                TransactionType = transactionType.ToString(),
                Reason = reason,
                SourceDocumentId = sourceDocumentId,
                ActionDate = occurredAt,
                ActionByUserId = actionByUserId,
                CreatedAt = occurredAt,
                CreatedBy = actionByUserId,
                IsActive = true
            }, cancellationToken);

            return newBalance;
        }
    }
}
