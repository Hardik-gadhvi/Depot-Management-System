using Application.DTOs;
using Application.Interfaces;
using Core.Common;
using Core.Enums;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    /// <summary>
    /// The attention list behind the bell.
    ///
    /// Every figure is a COUNT the database does, scoped to the caller, and every
    /// item is dropped when it is zero — a bell listing five things that all say
    /// "0" has told the user nothing and trained them to stop looking.
    /// </summary>
    public class NotificationService : INotificationService
    {
        private readonly DataContext _context;
        private readonly ICurrentUserService _currentUser;

        public NotificationService(DataContext context, ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        public async Task<NotificationsDto> GetAsync(CancellationToken cancellationToken = default)
        {
            var scope = _currentUser.Scope;
            var userId = _currentUser.GetRequiredUserId();
            var items = new List<NotificationDto>();

            var canApprove = _currentUser.IsInRole(DmsRoles.Admin) ||
                             _currentUser.IsInRole(DmsRoles.DivisionManager);

            if (canApprove)
            {
                var requests = _context.PurchaseRequests
                    .AsNoTracking()
                    .Where(x => x.IsActive)
                    .WithinScope(scope);

                // Both request figures in one pass. The separation-of-duties rule
                // shows up here too: a request you raised is not awaiting *your*
                // approval, so counting it would send you to a queue where the only
                // button is disabled.
                var counts = await requests
                    .GroupBy(_ => 1)
                    .Select(g => new RequestCounts(
                        g.Count(x => x.Status == PurchaseRequestStatus.Submitted &&
                                     x.RequestedByUserId != userId),
                        // Approved but never ordered — the buyer's actual queue, and
                        // the step most easily forgotten because approval feels like
                        // the end.
                        g.Count(x => x.Status == PurchaseRequestStatus.Approved &&
                                     !_context.PurchaseOrders.Any(
                                         po => po.PurchaseRequestId == x.Id && po.IsActive))))
                    .FirstOrDefaultAsync(cancellationToken) ?? RequestCounts.Empty;

                var awaiting = counts.Awaiting;

                Add(items, NotificationKind.AwaitingYourApproval, NotificationSeverity.Warning,
                    "Awaiting your approval",
                    "Purchase requests submitted by someone else and not yet decided.",
                    awaiting);

                var readyToOrder = counts.ReadyToOrder;

                Add(items, NotificationKind.ReadyToOrder, NotificationSeverity.Info,
                    "Approved, not yet ordered",
                    "Approved requests with no purchase order raised against them.",
                    readyToOrder);
            }

            var stock = _context.StockLedgers
                .AsNoTracking()
                .Where(x => x.IsActive)
                .WithinScope(scope);

            // The same definition the low-stock report uses, including the
            // out-of-stock band: a buyer does not care which side of zero a part is
            // on, only that it needs reordering.
            var stockCounts = await stock
                .GroupBy(_ => 1)
                .Select(g => new StockAttentionCounts(
                    g.Count(x => x.Part.ReorderLevel > 0 &&
                                 x.AvailableQuantity <= x.Part.ReorderLevel),
                    g.Count(x => x.AvailableQuantity < 0)))
                .FirstOrDefaultAsync(cancellationToken) ?? StockAttentionCounts.Empty;

            var lowStock = stockCounts.LowStock;

            Add(items, NotificationKind.LowStock, NotificationSeverity.Warning,
                "Parts at or below reorder level",
                "Stock lines that need replenishing.",
                lowStock);

            var negative = stockCounts.Negative;

            // Alert rather than warning: a negative balance is not a business
            // situation to manage, it is evidence that something posted twice or
            // out of order.
            Add(items, NotificationKind.NegativeStock, NotificationSeverity.Alert,
                "Negative stock balances",
                "A balance below zero means a posting error worth investigating.",
                negative);

            var expiredTyres = await _context.Tyres
                .AsNoTracking()
                .Where(x => x.IsActive && x.Status == TyreStatus.Fitted)
                .WithinScope(scope)
                .CountAsync(x => x.WarrantyTill < DateTime.UtcNow, cancellationToken);

            // Only fitted tyres. One sitting in stock past its warranty is worth
            // knowing at the moment somebody fits it, not every time they open the
            // application.
            Add(items, NotificationKind.TyreWarrantyExpired, NotificationSeverity.Info,
                "Tyres on the road out of warranty",
                "Still perfectly usable — there is simply no claim behind them.",
                expiredTyres);

            return new NotificationsDto
            {
                Items = items,
                Total = items.Sum(item => item.Count)
            };
        }

        private sealed record RequestCounts(int Awaiting, int ReadyToOrder)
        {
            public static readonly RequestCounts Empty = new(0, 0);
        }

        private sealed record StockAttentionCounts(int LowStock, int Negative)
        {
            public static readonly StockAttentionCounts Empty = new(0, 0);
        }

        private static void Add(
            List<NotificationDto> items,
            NotificationKind kind,
            NotificationSeverity severity,
            string title,
            string detail,
            int count)
        {
            if (count == 0)
            {
                return;
            }

            items.Add(new NotificationDto
            {
                Kind = kind,
                Severity = severity,
                Title = title,
                Detail = detail,
                Count = count
            });
        }
    }
}
