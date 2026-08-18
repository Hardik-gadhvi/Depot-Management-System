using Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IDivisionService
    {
        Task<Guid> CreateAsync(CreateDivisionDto dto, Guid userId, CancellationToken cancellationToken = default);
        Task<List<DivisionResponseDto>> GetAllAsync(CancellationToken cancellationToken = default);
    }

}
