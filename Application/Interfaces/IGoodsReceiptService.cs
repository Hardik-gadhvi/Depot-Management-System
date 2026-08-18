using Application.Common;
using Application.DTOs;

namespace Application.Interfaces
{
    public interface IGoodsReceiptService
    {
        /// <summary>
        /// The receiving user is passed in from the authenticated principal, never
        /// read from the request body — this action posts stock.
        /// </summary>
        Task<Guid> CreateAsync(
            CreateGRNDto dto,
            Guid receivedByUserId,
            CancellationToken cancellationToken = default);

        Task<PagedResponse<GoodsReceiptSummaryDto>> SearchAsync(
            GoodsReceiptQuery query,
            CancellationToken cancellationToken = default);

        Task<GoodsReceiptDetailDto> GetDetailAsync(
            Guid id,
            CancellationToken cancellationToken = default);
    }
}
