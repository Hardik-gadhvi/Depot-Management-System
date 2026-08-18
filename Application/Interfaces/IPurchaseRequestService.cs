using Application.Common;
using Application.DTOs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IPurchaseRequestService
    {
        /// <summary>
        /// Raises a request as Draft, or as Submitted when the caller asks for it.
        /// The requester comes from the authenticated principal, never the body.
        /// </summary>
        Task<Guid> CreateAsync(
            CreatePurchaseRequestDto dto,
            Guid requestedByUserId,
            CancellationToken cancellationToken = default);

        Task<PagedResponse<PurchaseRequestResponseDto>> SearchAsync(
            PurchaseRequestQuery query,
            CancellationToken cancellationToken = default);

        Task<PurchaseRequestDetailDto> GetDetailAsync(
            Guid id,
            CancellationToken cancellationToken = default);

        // --- Workflow transitions -------------------------------------------
        // Each is its own operation rather than a general "set status" endpoint,
        // so authorization and the required data differ per transition and the
        // API cannot be asked to make an arbitrary jump.

        Task SubmitAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);

        Task ApproveAsync(Guid id, Guid approverUserId, CancellationToken cancellationToken = default);

        Task RejectAsync(
            Guid id,
            Guid approverUserId,
            string reason,
            CancellationToken cancellationToken = default);

        Task CancelAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
    }
}
