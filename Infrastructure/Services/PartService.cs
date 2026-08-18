using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Application.Specifications;
using Core.Entities;
using Core.Exceptions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    public class PartService : IPartService
    {
        private readonly DataContext _context;
        private readonly IRepository<Part> _parts;

        public PartService(DataContext context, IRepository<Part> parts)
        {
            _context = context;
            _parts = parts;
        }

        public async Task<Guid> CreateAsync(
            CreatePartDto dto,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            await _context.EnsureCategoryExistsAsync(dto.CategoryId, cancellationToken);

            var partCode = dto.PartCode.Trim().ToUpperInvariant();

            if (await _context.Parts.AnyAsync(x => x.PartCode == partCode, cancellationToken))
                throw new ConflictException($"A part with the code '{partCode}' already exists.");

            var part = new Part
            {
                Id = Guid.NewGuid(),
                PartCode = partCode,
                PartName = dto.PartName.Trim(),
                Unit = dto.Unit.Trim(),
                ReorderLevel = dto.ReorderLevel,
                CategoryId = dto.CategoryId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                IsActive = true
            };

            await _parts.AddAsync(part, cancellationToken);
            await _parts.SaveChangesAsync(cancellationToken);

            return part.Id;
        }

        public Task<PagedResponse<PartResponseDto>> SearchAsync(
            PartQuery query,
            CancellationToken cancellationToken = default)
        {
            // Filter, sort whitelist and projection all come from the
            // specification, so the count and the page can never drift apart.
            return _parts.PagedListAsync(
                new PartsWithFilterSpecification(query),
                query.PageNumber,
                query.PageSize,
                cancellationToken);
        }
    }
}
