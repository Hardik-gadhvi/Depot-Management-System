using Application.DTOs;
using Application.Common;
using Application.Interfaces;
using Application.Specifications;
using Core.Entities;
using Core.Enums;
using Core.Exceptions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    public class GoodsReceiptService : IGoodsReceiptService
    {
        private readonly DataContext _context;
        private readonly IUnitOfWork _unitOfWork;
        private readonly StockPoster _stockPoster;
        private readonly ICurrentUserService _currentUser;
        private readonly IRepository<GoodsReceiptNote> _receipts;
        private readonly IDocumentNumberGenerator _numbers;
        private readonly ILogger<GoodsReceiptService> _logger;

        public GoodsReceiptService(
            DataContext context,
            IUnitOfWork unitOfWork,
            IRepository<GoodsReceiptNote> receipts,
            ICurrentUserService currentUser,
            IDocumentNumberGenerator numbers,
            ILogger<GoodsReceiptService> logger)
        {
            _currentUser = currentUser;
            _context = context;
            _unitOfWork = unitOfWork;
            _receipts = receipts;
            _stockPoster = new StockPoster(context);
            _numbers = numbers;
            _logger = logger;
        }

        public async Task<Guid> CreateAsync(
            CreateGRNDto dto,
            Guid receivedByUserId,
            CancellationToken cancellationToken = default)
        {
            // Idempotency is checked before the transaction opens: a retry of a
            // receipt that already succeeded should be a cheap read, not a
            // transaction that discovers the conflict at commit time.
            var key = string.IsNullOrWhiteSpace(dto.IdempotencyKey)
                ? null
                : dto.IdempotencyKey.Trim();

            if (key is not null)
            {
                var existing = await _context.GoodsReceiptNotes
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

                if (existing is not null)
                {
                    _logger.LogInformation(
                        "GRN request replayed with key {Key}; returning existing {GrnNumber}",
                        key, existing.GrnNumber);

                    return existing.Id;
                }
            }

            await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

            var po = await _context.PurchaseOrders
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.Id == dto.PurchaseOrderId, cancellationToken)
                ?? throw new NotFoundException("Purchase order", dto.PurchaseOrderId);

            await _context.EnsureDepotIsInScopeAsync(_currentUser.Scope, dto.DepotId, cancellationToken);
            await _context.EnsurePartsExistAsync(dto.Items.Select(i => i.PartId), cancellationToken);

            EnsureAllPartsWereOrdered(po, dto);
            await EnsureDoesNotExceedOrderedAsync(po, dto, cancellationToken);

            var now = DateTime.UtcNow;

            var grn = new GoodsReceiptNote
            {
                Id = Guid.NewGuid(),
                GrnNumber = await _numbers.NextAsync(DocumentKind.GoodsReceipt, cancellationToken),
                PurchaseOrderId = po.Id,
                DepotId = dto.DepotId,
                ReceivedDate = now,
                IdempotencyKey = key,
                CreatedAt = now,
                CreatedBy = receivedByUserId,
                IsActive = true,
                Items = dto.Items.Select(item => new GoodsReceiptItem
                {
                    Id = Guid.NewGuid(),
                    PartId = item.PartId,
                    ReceivedQuantity = item.ReceivedQuantity,
                    CreatedAt = now,
                    CreatedBy = receivedByUserId,
                    IsActive = true
                }).ToList()
            };

            await _context.GoodsReceiptNotes.AddAsync(grn, cancellationToken);

            foreach (var item in dto.Items)
            {
                await _stockPoster.PostAsync(
                    dto.DepotId,
                    item.PartId,
                    item.ReceivedQuantity,
                    TransactionType.GRN,
                    receivedByUserId,
                    now,
                    grn.Id,
                    reason: null,
                    cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "GRN {GrnNumber} posted for order {OrderNumber} at depot {DepotId} by {UserId}, {LineCount} lines",
                grn.GrnNumber, po.OrderNumber, dto.DepotId, receivedByUserId, grn.Items.Count);

            return grn.Id;
        }

        public Task<PagedResponse<GoodsReceiptSummaryDto>> SearchAsync(
            GoodsReceiptQuery query,
            CancellationToken cancellationToken = default)
        {
            return _receipts.PagedListAsync(
                new GoodsReceiptsWithFilterSpecification(query, _currentUser.Scope),
                query.PageNumber,
                query.PageSize,
                cancellationToken);
        }

        public async Task<GoodsReceiptDetailDto> GetDetailAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            var grn = await _receipts.FirstOrDefaultAsync(
                          new GoodsReceiptByIdSpecification(id, _currentUser.Scope), cancellationToken)
                      ?? throw new NotFoundException("Goods receipt", id);

            // CreatedBy is a plain Guid, not a navigation property, so the name is
            // resolved separately rather than by an Include.
            var receivedBy = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == grn.CreatedBy)
                .Select(u => u.UserName)
                .FirstOrDefaultAsync(cancellationToken);

            return new GoodsReceiptDetailDto
            {
                Id = grn.Id,
                GrnNumber = grn.GrnNumber,
                ReceivedDate = grn.ReceivedDate,
                PurchaseOrderId = grn.PurchaseOrderId,
                PurchaseOrderNumber = grn.PurchaseOrder?.OrderNumber ?? string.Empty,
                DepotId = grn.DepotId,
                DepotName = grn.Depot?.Name ?? string.Empty,
                ReceivedByUserName = receivedBy ?? string.Empty,
                Items = grn.Items
                    .Select(i => new GoodsReceiptLineDto
                    {
                        Id = i.Id,
                        PartId = i.PartId,
                        PartCode = i.Part?.PartCode ?? string.Empty,
                        PartName = i.Part?.PartName ?? string.Empty,
                        Unit = i.Part?.Unit ?? string.Empty,
                        ReceivedQuantity = i.ReceivedQuantity
                    })
                    .OrderBy(i => i.PartCode)
                    .ToList()
            };
        }

        private static void EnsureAllPartsWereOrdered(PurchaseOrder po, CreateGRNDto dto)
        {
            var orderedParts = po.Items.Select(i => i.PartId).ToHashSet();

            var unordered = dto.Items
                .Where(i => !orderedParts.Contains(i.PartId))
                .Select(i => i.PartId)
                .ToList();

            if (unordered.Count > 0)
            {
                throw new BusinessRuleException(
                    "The receipt includes parts that are not on this purchase order.",
                    unordered.Select(id => $"Part '{id}' is not on order {po.OrderNumber}.").ToList());
            }
        }

        /// <summary>
        /// Rejects a receipt that would take the cumulative received quantity past
        /// what was ordered.
        ///
        /// This is what actually stops a duplicate posting: submitting the same
        /// receipt twice sends the running total over the ordered quantity, so the
        /// second attempt is refused. The idempotency key handles the narrower
        /// case of an identical retry; this handles double submission generally.
        ///
        /// Cumulative quantity is computed from the receipts rather than kept as a
        /// counter on the order line, so there is one source of truth and nothing
        /// to drift.
        /// </summary>
        private async Task EnsureDoesNotExceedOrderedAsync(
            PurchaseOrder po,
            CreateGRNDto dto,
            CancellationToken cancellationToken)
        {
            // Summed in memory rather than by the database. The row set is every
            // receipt line for a single purchase order — bounded by the size of
            // that order, so a handful of rows — and keeping the aggregation here
            // avoids depending on decimal SUM support, which not every provider has.
            var receiptLines = await _context.GoodsReceiptItems
                .AsNoTracking()
                .Where(gri => gri.GoodsReceiptNote.PurchaseOrderId == po.Id && gri.IsActive)
                .Select(gri => new { gri.PartId, gri.ReceivedQuantity })
                .ToListAsync(cancellationToken);

            var alreadyReceived = receiptLines
                .GroupBy(x => x.PartId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.ReceivedQuantity));

            var ordered = po.Items.ToDictionary(i => i.PartId, i => i.Quantity);

            var breaches = new List<string>();

            foreach (var item in dto.Items)
            {
                var orderedQty = ordered.GetValueOrDefault(item.PartId);
                var receivedQty = alreadyReceived.GetValueOrDefault(item.PartId);
                var wouldBe = receivedQty + item.ReceivedQuantity;

                if (wouldBe > orderedQty)
                {
                    breaches.Add(
                        $"Part '{item.PartId}': ordered {orderedQty}, already received " +
                        $"{receivedQty}, this receipt adds {item.ReceivedQuantity}.");
                }
            }

            if (breaches.Count > 0)
            {
                throw new BusinessRuleException(
                    $"This receipt would exceed the quantity ordered on {po.OrderNumber}.",
                    breaches);
            }
        }
    }
}
