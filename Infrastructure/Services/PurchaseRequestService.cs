using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Application.Specifications;
using Core.Common;
using Core.Entities;
using Core.Enums;
using Core.Exceptions;
using Core.Workflow;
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
    public class PurchaseRequestService : IPurchaseRequestService
    {
        private readonly DataContext _context;
        private readonly IRepository<PurchaseRequest> _requests;
        private readonly ICurrentUserService _currentUser;
        private readonly IDocumentNumberGenerator _numbers;
        private readonly ILogger<PurchaseRequestService> _logger;

        public PurchaseRequestService(
            DataContext context,
            IRepository<PurchaseRequest> requests,
            ICurrentUserService currentUser,
            IDocumentNumberGenerator numbers,
            ILogger<PurchaseRequestService> logger)
        {
            _context = context;
            _requests = requests;
            _currentUser = currentUser;
            _numbers = numbers;
            _logger = logger;
        }

        public async Task<Guid> CreateAsync(
            CreatePurchaseRequestDto dto,
            Guid requestedByUserId,
            CancellationToken cancellationToken = default)
        {
            await _context.EnsureDepotIsInScopeAsync(_currentUser.Scope, dto.DepotId, cancellationToken);
            await _context.EnsurePartsExistAsync(dto.Items.Select(i => i.PartId), cancellationToken);

            var now = DateTime.UtcNow;

            var purchaseRequest = new PurchaseRequest
            {
                Id = Guid.NewGuid(),
                RequestNumber = await _numbers.NextAsync(DocumentKind.PurchaseRequest, cancellationToken),
                DepotId = dto.DepotId,
                RequestedByUserId = requestedByUserId,
                CreatedBy = requestedByUserId,
                Status = dto.SubmitImmediately
                    ? PurchaseRequestStatus.Submitted
                    : PurchaseRequestStatus.Draft,
                SubmittedAt = dto.SubmitImmediately ? now : null,
                SubmittedByUserId = dto.SubmitImmediately ? requestedByUserId : null,
                CreatedAt = now,
                IsActive = true,
                Items = dto.Items.Select(item => new PurchaseRequestItem
                {
                    Id = Guid.NewGuid(),
                    PartId = item.PartId,
                    Quantity = item.Quantity,
                    CreatedBy = requestedByUserId,
                    CreatedAt = now,
                    IsActive = true
                }).ToList()
            };

            await _requests.AddAsync(purchaseRequest, cancellationToken);
            await _requests.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Purchase request {RequestNumber} created as {Status} for depot {DepotId} by {UserId} with {LineCount} lines",
                purchaseRequest.RequestNumber,
                purchaseRequest.Status,
                dto.DepotId,
                requestedByUserId,
                purchaseRequest.Items.Count);

            return purchaseRequest.Id;
        }

        public Task<PagedResponse<PurchaseRequestResponseDto>> SearchAsync(
            PurchaseRequestQuery query,
            CancellationToken cancellationToken = default)
        {
            return _requests.PagedListAsync(
                new PurchaseRequestsWithFilterSpecification(query, _currentUser.Scope),
                query.PageNumber,
                query.PageSize,
                cancellationToken);
        }

        public async Task<PurchaseRequestDetailDto> GetDetailAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            // Through the specification rather than a hand-rolled query. The
            // duplicate that used to live here was the reason the detail view went
            // unscoped while the list was filtered — the specification was written,
            // and then quietly not used.
            var pr = await _requests.FirstOrDefaultAsync(
                         new PurchaseRequestByIdSpecification(id, _currentUser.Scope),
                         cancellationToken)
                     ?? throw new NotFoundException("Purchase request", id);

            return await MapDetailAsync(pr, cancellationToken);
        }

        // --- Transitions ----------------------------------------------------

        public async Task SubmitAsync(
            Guid id,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var pr = await LoadForUpdateAsync(id, cancellationToken);

            EnsureIsOwnRequest(pr, userId);
            PurchaseRequestWorkflow.EnsureCanTransition(
                pr.Status, PurchaseRequestStatus.Submitted, pr.RequestNumber);

            if (pr.Items.Count == 0)
                throw new BusinessRuleException("A request cannot be submitted with no lines.");

            pr.Status = PurchaseRequestStatus.Submitted;
            pr.SubmittedAt = DateTime.UtcNow;
            pr.SubmittedByUserId = userId;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Purchase request {RequestNumber} submitted by {UserId}", pr.RequestNumber, userId);
        }

        public async Task ApproveAsync(
            Guid id,
            Guid approverUserId,
            CancellationToken cancellationToken = default)
        {
            var pr = await LoadForUpdateAsync(id, cancellationToken);

            EnsureApproverIsNotRequester(pr, approverUserId);
            PurchaseRequestWorkflow.EnsureCanTransition(
                pr.Status, PurchaseRequestStatus.Approved, pr.RequestNumber);

            pr.Status = PurchaseRequestStatus.Approved;
            pr.ApprovedAt = DateTime.UtcNow;
            pr.ApprovedByUserId = approverUserId;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Purchase request {RequestNumber} approved by {UserId}", pr.RequestNumber, approverUserId);
        }

        public async Task RejectAsync(
            Guid id,
            Guid approverUserId,
            string reason,
            CancellationToken cancellationToken = default)
        {
            var pr = await LoadForUpdateAsync(id, cancellationToken);

            EnsureApproverIsNotRequester(pr, approverUserId);
            PurchaseRequestWorkflow.EnsureCanTransition(
                pr.Status, PurchaseRequestStatus.Rejected, pr.RequestNumber);

            pr.Status = PurchaseRequestStatus.Rejected;
            pr.RejectedAt = DateTime.UtcNow;
            pr.RejectedByUserId = approverUserId;
            pr.RejectionReason = reason.Trim();

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Purchase request {RequestNumber} rejected by {UserId}", pr.RequestNumber, approverUserId);
        }

        public async Task CancelAsync(
            Guid id,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var pr = await LoadForUpdateAsync(id, cancellationToken);

            EnsureIsOwnRequest(pr, userId);
            PurchaseRequestWorkflow.EnsureCanTransition(
                pr.Status, PurchaseRequestStatus.Cancelled, pr.RequestNumber);

            pr.Status = PurchaseRequestStatus.Cancelled;
            pr.CancelledAt = DateTime.UtcNow;
            pr.CancelledByUserId = userId;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Purchase request {RequestNumber} cancelled by {UserId}", pr.RequestNumber, userId);
        }

        // --- Helpers --------------------------------------------------------

        /// <summary>
        /// Loads a request for a workflow transition, scoped like every read.
        ///
        /// Approving is a write, so filtering the list it was found in is not
        /// enough — without this an out-of-scope request could still be approved
        /// by id. It reports NotFound rather than Forbidden on purpose: a caller
        /// who cannot see a request should not learn that it exists.
        /// </summary>
        private async Task<PurchaseRequest> LoadForUpdateAsync(Guid id, CancellationToken ct)
        {
            var scope = _currentUser.Scope;

            var requests = _context.PurchaseRequests.Include(x => x.Items).AsQueryable();

            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                requests = requests.Where(x =>
                    depots.Contains(x.DepotId) ||
                    divisions.Contains(x.Depot.DivisionId));
            }

            return await requests.FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Purchase request", id);
        }

        /// <summary>
        /// Submitting and cancelling belong to the depot that raised the request.
        /// An admin may act on any request; nobody else may touch another depot's.
        /// </summary>
        private void EnsureIsOwnRequest(PurchaseRequest pr, Guid userId)
        {
            if (pr.RequestedByUserId == userId || _currentUser.IsInRole(DmsRoles.Admin))
            {
                return;
            }

            throw new ForbiddenException(
                "You can only act on purchase requests raised by you.");
        }

        /// <summary>
        /// Separation of duties: the person who raised a request must not be the
        /// one who approves it. An admin is not exempt — this is the control that
        /// makes the approval meaningful.
        /// </summary>
        private static void EnsureApproverIsNotRequester(PurchaseRequest pr, Guid approverUserId)
        {
            if (pr.RequestedByUserId == approverUserId)
            {
                throw new ForbiddenException(
                    "A purchase request cannot be approved or rejected by the person who raised it.");
            }
        }

        private async Task<PurchaseRequestDetailDto> MapDetailAsync(
            PurchaseRequest pr,
            CancellationToken ct)
        {
            // Resolve the names for whoever acted, in one query rather than a
            // navigation property per column.
            var actorIds = new[]
                {
                    pr.SubmittedByUserId, pr.ApprovedByUserId,
                    pr.RejectedByUserId, pr.CancelledByUserId
                }
                .Where(x => x.HasValue)
                .Select(x => x!.Value)
                .Distinct()
                .ToList();

            var actors = actorIds.Count == 0
                ? new Dictionary<Guid, string>()
                : await _context.Users
                    .AsNoTracking()
                    .Where(u => actorIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => u.UserName, ct);

            string? Name(Guid? userId) =>
                userId.HasValue && actors.TryGetValue(userId.Value, out var name) ? name : null;

            var timeline = new List<WorkflowEventDto>
            {
                new()
                {
                    Label = "Created",
                    OccurredAt = pr.CreatedAt,
                    ByUserName = pr.RequestedByUser?.UserName
                }
            };

            if (pr.SubmittedAt.HasValue)
                timeline.Add(new WorkflowEventDto
                {
                    Label = "Submitted",
                    OccurredAt = pr.SubmittedAt.Value,
                    ByUserName = Name(pr.SubmittedByUserId)
                });

            if (pr.ApprovedAt.HasValue)
                timeline.Add(new WorkflowEventDto
                {
                    Label = "Approved",
                    OccurredAt = pr.ApprovedAt.Value,
                    ByUserName = Name(pr.ApprovedByUserId)
                });

            if (pr.RejectedAt.HasValue)
                timeline.Add(new WorkflowEventDto
                {
                    Label = "Rejected",
                    OccurredAt = pr.RejectedAt.Value,
                    ByUserName = Name(pr.RejectedByUserId),
                    Note = pr.RejectionReason
                });

            if (pr.CancelledAt.HasValue)
                timeline.Add(new WorkflowEventDto
                {
                    Label = "Cancelled",
                    OccurredAt = pr.CancelledAt.Value,
                    ByUserName = Name(pr.CancelledByUserId)
                });

            return new PurchaseRequestDetailDto
            {
                Id = pr.Id,
                RequestNumber = pr.RequestNumber,
                StatusId = (int)pr.Status,
                StatusName = pr.Status.ToString(),
                DepotId = pr.DepotId,
                DepotName = pr.Depot?.Name ?? string.Empty,
                RequestedByUserId = pr.RequestedByUserId,
                RequestedByUserName = pr.RequestedByUser?.UserName ?? string.Empty,
                RejectionReason = pr.RejectionReason,
                Timeline = timeline.OrderBy(e => e.OccurredAt).ToList(),
                AllowedTransitions = PurchaseRequestWorkflow
                    .AllowedFrom(pr.Status)
                    .Select(s => s.ToString())
                    .ToList(),
                Items = pr.Items.Select(i => new PurchaseRequestItemDto
                {
                    Id = i.Id,
                    PartId = i.PartId,
                    PartCode = i.Part?.PartCode ?? string.Empty,
                    PartName = i.Part?.PartName ?? string.Empty,
                    Unit = i.Part?.Unit ?? string.Empty,
                    Quantity = i.Quantity
                }).OrderBy(i => i.PartCode).ToList()
            };
        }
    }
}
