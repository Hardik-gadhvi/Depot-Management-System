using Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IDepotService
    {
        Task<Guid> CreateAsync(CreateDepotDto dto, Guid userId, CancellationToken cancellationToken = default);
        Task<List<DepotResponseDto>> GetAllAsync(CancellationToken cancellationToken = default);
    }

}
