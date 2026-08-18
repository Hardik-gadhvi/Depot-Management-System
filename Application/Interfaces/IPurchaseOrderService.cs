using Application.Common;
using Application.DTOs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IPurchaseOrderService
    {
        Task<Guid> CreateAsync(
            CreatePurchaseOrderDto dto,
            Guid approverUserId,
            CancellationToken cancellationToken = default);

        Task<PagedResponse<PurchaseOrderResponseDto>> SearchAsync(
            PurchaseOrderQuery query,
            CancellationToken cancellationToken = default);

        Task<PurchaseOrderDetailDto> GetDetailAsync(
            Guid id,
            CancellationToken cancellationToken = default);
    }
}
