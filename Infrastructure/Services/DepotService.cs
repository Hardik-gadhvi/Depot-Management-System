using Application.DTOs;
using Core.Authorization;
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
    public class DepotService : IDepotService
    {
        private readonly DataContext _context;
        private readonly ICacheService _cache;
        private readonly ICurrentUserService _currentUser;

        public DepotService(
            DataContext context, ICacheService cache, ICurrentUserService currentUser)
        {
            _context = context;
            _cache = cache;
            _currentUser = currentUser;
        }

        public async Task<Guid> CreateAsync(
            CreateDepotDto dto,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            await _context.EnsureDivisionExistsAsync(dto.DivisionId, cancellationToken);

            var code = dto.Code.Trim().ToUpperInvariant();

            // The unique index is on (DivisionId, Code) — the same depot code may
            // legitimately exist under a different division.
            var duplicate = await _context.Depots.AnyAsync(
                x => x.DivisionId == dto.DivisionId && x.Code == code, cancellationToken);

            if (duplicate)
                throw new ConflictException(
                    $"A depot with the code '{code}' already exists in this division.");

            var depot = new Depot
            {
                Id = Guid.NewGuid(),
                Code = code,
                Name = dto.Name.Trim(),
                DivisionId = dto.DivisionId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                IsActive = true
            };

            await _context.Depots.AddAsync(depot, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            // Evict rather than update: the list is rebuilt from the database on the
            // next read, so the cache can never hold a shape the query would not produce.
            await _cache.RemoveAsync(CacheKeys.Depots, cancellationToken);

            return depot.Id;
        }

        /// <summary>
        /// The depots this caller may act at.
        ///
        /// The cache stays global and the filter is applied afterwards, in memory.
        /// Keying the cache per caller would multiply the entries by the number of
        /// distinct scopes; keying it globally while caching a filtered list would
        /// serve one user's depots to another — the worse of the two failures, and
        /// the easy one to write by accident. The list is small enough that
        /// filtering it per request costs nothing, which is why it is cached in the
        /// first place.
        ///
        /// This matters beyond tidiness: without it the depot dropdowns would offer
        /// choices the server now refuses with a 403.
        /// </summary>
        public async Task<List<DepotResponseDto>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            var all = await _cache.GetOrCreateAsync(
                CacheKeys.Depots,
                ct => LoadAllAsync(ct),
                CacheKeys.ReferenceDataExpiry,
                cancellationToken);

            var scope = _currentUser.Scope;

            return scope.IsUnrestricted
                ? all
                : all.Where(depot => scope.Allows(depot.Id, depot.DivisionId)).ToList();
        }

        private async Task<List<DepotResponseDto>> LoadAllAsync(CancellationToken cancellationToken)
        {
            return await _context.Depots
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new DepotResponseDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name,
                    DivisionId = x.DivisionId
                })
                .ToListAsync(cancellationToken);
        }
    }
}
