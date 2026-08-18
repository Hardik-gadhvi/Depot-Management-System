using Application.DTOs;
using Application.Interfaces;
using Core.Entities;
using Core.Exceptions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    public class PartCategoryService : IPartCategoryService
    {
        private readonly DataContext _context;

        public PartCategoryService(DataContext context)
        {
            _context = context;
        }

        public async Task<Guid> CreateAsync(
            CreatePartCategoryDto dto,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            if (dto.ParentCategoryId.HasValue)
            {
                await _context.EnsureCategoryExistsAsync(dto.ParentCategoryId.Value, cancellationToken);
            }

            var name = dto.Name.Trim();

            // Uniqueness is scoped to the parent, matching the (ParentCategoryId, Name)
            // index — "Filters" may exist under both Engine and Hydraulics.
            var duplicate = await _context.PartCategories.AnyAsync(
                x => x.ParentCategoryId == dto.ParentCategoryId && x.Name == name,
                cancellationToken);

            if (duplicate)
                throw new ConflictException(
                    dto.ParentCategoryId.HasValue
                        ? $"A category named '{name}' already exists under that parent."
                        : $"A top-level category named '{name}' already exists.");

            var category = new PartCategory
            {
                Id = Guid.NewGuid(),
                Name = name,
                ParentCategoryId = dto.ParentCategoryId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                IsActive = true
            };

            await _context.PartCategories.AddAsync(category, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            return category.Id;
        }

        public async Task<List<PartCategoryTreeDto>> GetTreeAsync(
            CancellationToken cancellationToken = default)
        {
            // One query, tree assembled in memory: the hierarchy is small reference
            // data, and a recursive CTE per level would be far more expensive.
            var categories = await _context.PartCategories
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .ToListAsync(cancellationToken);

            // A lookup rather than a dictionary: root categories group under a
            // null parent, and Dictionary's TKey is constrained to notnull so a
            // Guid? key is not allowed. ILookup has no such constraint and also
            // returns an empty sequence for a missing key, which removes the
            // TryGetValue dance below.
            var byParent = categories.ToLookup(x => x.ParentCategoryId);

            // One grouped count for the whole tree rather than a count per node.
            // A category with no parts is absent from this and reads as zero, which
            // is what GetValueOrDefault gives without a special case.
            var partCounts = await _context.Parts
                .AsNoTracking()
                .Where(x => x.IsActive)
                .GroupBy(x => x.CategoryId)
                .Select(g => new { CategoryId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Count, cancellationToken);

            return BuildTree(null, byParent, partCounts);
        }

        private static List<PartCategoryTreeDto> BuildTree(
            Guid? parentId,
            ILookup<Guid?, PartCategory> byParent,
            IReadOnlyDictionary<Guid, int> partCounts)
        {
            return byParent[parentId]
                .Select(x => new PartCategoryTreeDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    PartCount = partCounts.GetValueOrDefault(x.Id),
                    Children = BuildTree(x.Id, byParent, partCounts)
                })
                .ToList();
        }
    }
}
