using Application.Common;
using Application.DTOs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IPartService
    {
        Task<Guid> CreateAsync(
            CreatePartDto dto,
            Guid userId,
            CancellationToken cancellationToken = default);

        Task<PagedResponse<PartResponseDto>> SearchAsync(
            PartQuery query,
            CancellationToken cancellationToken = default);
    }
}
