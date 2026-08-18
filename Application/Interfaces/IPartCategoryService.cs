using Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IPartCategoryService
    {
        Task<Guid> CreateAsync(CreatePartCategoryDto dto, Guid userId, CancellationToken cancellationToken = default);
        Task<List<PartCategoryTreeDto>> GetTreeAsync(CancellationToken cancellationToken = default);
    }

}
