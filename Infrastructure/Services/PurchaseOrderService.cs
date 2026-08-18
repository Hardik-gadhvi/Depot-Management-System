using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Application.Specifications;
using Core.Entities;
using Core.Enums;
using Core.Exceptions;
using Core.Workflow;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    public class PurchaseOrderService : IPurchaseOrderService
    {
        private readonly DataContext _context;
        private readonly IRepository<PurchaseOrder> _orders;
        private readonly IDocumentNumberGenerator _numbers;
        private readonly ILogger<PurchaseOrderService> _logger;

        private readonly ICurrentUserService _currentUser;

        public PurchaseOrderService(
            DataContext context,
            IRepository<PurchaseOrder> orders,
            ICurrentUserService currentUser,
            IDocumentNumberGenerator numbers,
            ILogger<PurchaseOrderService> logger)
        {
            _currentUser = currentUser;
            _context = context;
            _orders = orders;
            _numbers = numbers;
            _logger = logger;
        }

        public async Task<Guid> CreateAsync(
            CreatePurchaseOrderDto dto,
            Guid approverUserId,
            CancellationToken cancellationToken = default)
        {
            var pr = await _context.PurchaseRequests
                .FirstOrDefaultAsync(x => x.Id == dto.PurchaseRequestId, cancellationToken);

            if (pr is null)
                throw new NotFoundException("Purchase request", dto.PurchaseRequestId);

            await _context.EnsurePartsExistAsync(
                dto.Items.Select(i => i.PartId), cancellationToken);

            // Approval is now a precondition, not a side effect. Previously this
            // method set the request to Approved itself, which meant raising an
            // order *was* the approval — there was no separate decision to make.
            if (!PurchaseRequestWorkflow.CanRaisePurchaseOrder(pr.Status))
                throw new BusinessRuleException(
                    $"Purchase request {pr.RequestNumber} is {pr.Status}. " +
                    "Only an approved request can be turned into a purchase order.");

            // One order per request: a second would duplicate the same demand.
            var alreadyOrdered = await _context.PurchaseOrders
                .AnyAsync(x => x.PurchaseRequestId == pr.Id && x.IsActive, cancellationToken);

            if (alreadyOrdered)
                throw new ConflictException(
                    $"A purchase order has already been raised against {pr.RequestNumber}.");

            var now = DateTime.UtcNow;

            decimal subTotal = 0;
            decimal gstTotal = 0;

            foreach (var item in dto.Items)
            {
                var lineTotal = item.Quantity * item.UnitPrice;
                subTotal += lineTotal;
                gstTotal += lineTotal * item.GstPercent / 100m;
            }

            var purchaseOrder = new PurchaseOrder
            {
                Id = Guid.NewGuid(),
                OrderNumber = await _numbers.NextAsync(DocumentKind.PurchaseOrder, cancellationToken),
                PurchaseRequestId = pr.Id,
                SubTotal = subTotal,
                GstAmount = gstTotal,
                TotalAmount = subTotal + gstTotal,
                CreatedAt = now,
                CreatedBy = approverUserId,
                IsActive = true,
                Items = dto.Items.Select(item => new PurchaseOrderItem
                {
                    Id = Guid.NewGuid(),
                    PartId = item.PartId,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    GstPercent = item.GstPercent,
                    CreatedBy = approverUserId,
                    CreatedAt = now,
                    IsActive = true
                }).ToList()
            };

            await _orders.AddAsync(purchaseOrder, cancellationToken);
            await _orders.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Purchase order {OrderNumber} raised against {RequestNumber} by {UserId} for {Total}",
                purchaseOrder.OrderNumber,
                pr.RequestNumber,
                approverUserId,
                purchaseOrder.TotalAmount);

            return purchaseOrder.Id;
        }

        public Task<PagedResponse<PurchaseOrderResponseDto>> SearchAsync(
            PurchaseOrderQuery query,
            CancellationToken cancellationToken = default)
        {
            return _orders.PagedListAsync(
                new PurchaseOrdersWithFilterSpecification(query, _currentUser.Scope),
                query.PageNumber,
                query.PageSize,
                cancellationToken);
        }

        public async Task<PurchaseOrderDetailDto> GetDetailAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            var po = await _context.PurchaseOrders
                .AsNoTracking()
                .Include(x => x.PurchaseRequest).ThenInclude(pr => pr.Depot)
                .Include(x => x.Items).ThenInclude(i => i.Part)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new NotFoundException("Purchase order", id);

            // Receipts against this order, with their totals, in one query.
            var receipts = await _context.GoodsReceiptNotes
                .AsNoTracking()
                .Where(g => g.PurchaseOrderId == id && g.IsActive)
                .OrderByDescending(g => g.ReceivedDate)
                .Select(g => new GoodsReceiptSummaryDto
                {
                    Id = g.Id,
                    GrnNumber = g.GrnNumber,
                    ReceivedDate = g.ReceivedDate,
                    PurchaseOrderId = g.PurchaseOrderId,
                    PurchaseOrderNumber = po.OrderNumber,
                    DepotId = g.DepotId,
                    DepotName = g.Depot.Name,
                    LineCount = g.Items.Count,
                    TotalQuantity = g.Items.Sum(i => i.ReceivedQuantity)
                })
                .ToListAsync(cancellationToken);

            // Cumulative received per part. Aggregated in memory for the same
            // reason as the over-receipt check: the row set is bounded by one
            // order, and it keeps the query provider-neutral.
            var receiptLines = await _context.GoodsReceiptItems
                .AsNoTracking()
                .Where(gri => gri.GoodsReceiptNote.PurchaseOrderId == id && gri.IsActive)
                .Select(gri => new { gri.PartId, gri.ReceivedQuantity })
                .ToListAsync(cancellationToken);

            var receivedByPart = receiptLines
                .GroupBy(x => x.PartId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.ReceivedQuantity));

            var lines = po.Items
                .Select(item =>
                {
                    var received = receivedByPart.GetValueOrDefault(item.PartId);

                    return new PurchaseOrderLineDto
                    {
                        Id = item.Id,
                        PartId = item.PartId,
                        PartCode = item.Part?.PartCode ?? string.Empty,
                        PartName = item.Part?.PartName ?? string.Empty,
                        Unit = item.Part?.Unit ?? string.Empty,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        GstPercent = item.GstPercent,
                        LineTotal = item.Quantity * item.UnitPrice,
                        ReceivedQuantity = received,
                        // Clamped: an over-receipt should never render as a
                        // negative amount still to come.
                        OutstandingQuantity = Math.Max(0, item.Quantity - received)
                    };
                })
                .OrderBy(x => x.PartCode)
                .ToList();

            return new PurchaseOrderDetailDto
            {
                Id = po.Id,
                OrderNumber = po.OrderNumber,
                CreatedAt = po.CreatedAt,
                PurchaseRequestId = po.PurchaseRequestId,
                PurchaseRequestNumber = po.PurchaseRequest?.RequestNumber ?? string.Empty,
                DepotId = po.PurchaseRequest?.DepotId ?? Guid.Empty,
                DepotName = po.PurchaseRequest?.Depot?.Name ?? string.Empty,
                SubTotal = po.SubTotal,
                GstAmount = po.GstAmount,
                TotalAmount = po.TotalAmount,
                IsFullyReceived = lines.All(l => l.OutstandingQuantity == 0),
                Items = lines,
                Receipts = receipts
            };
        }
    }
}
