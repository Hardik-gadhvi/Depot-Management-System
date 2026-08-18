using Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IRoleService
    {
        Task<Guid> CreateAsync(CreateRoleDto dto, Guid userId, CancellationToken cancellationToken = default);
        Task<List<RoleResponseDto>> GetAllAsync(CancellationToken cancellationToken = default);
    }

}
