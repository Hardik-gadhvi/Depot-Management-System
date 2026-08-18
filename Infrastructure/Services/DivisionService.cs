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
    public class DivisionService : IDivisionService
    {
        private readonly DataContext _context;
        private readonly ICacheService _cache;
        private readonly ICurrentUserService _currentUser;

        public DivisionService(
            DataContext context, ICacheService cache, ICurrentUserService currentUser)
        {
            _context = context;
            _cache = cache;
            _currentUser = currentUser;
        }

        public async Task<Guid> CreateAsync(
            CreateDivisionDto dto,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var code = dto.Code.Trim().ToUpperInvariant();

            // Checked explicitly so the caller gets "that code is taken" rather
            // than a unique-index violation.
            if (await _context.Divisions.AnyAsync(x => x.Code == code, cancellationToken))
                throw new ConflictException($"A division with the code '{code}' already exists.");

            var division = new Division
            {
                Id = Guid.NewGuid(),
                Code = code,
                Name = dto.Name.Trim(),
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                IsActive = true
            };

            await _context.Divisions.AddAsync(division, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            // Evict rather than update: the list is rebuilt from the database on the
            // next read, so the cache can never hold a shape the query would not produce.
            await _cache.RemoveAsync(CacheKeys.Divisions, cancellationToken);

            return division.Id;
        }

        /// <summary>
        /// The divisions this caller has any reach into.
        ///
        /// Filtered after the cache, never inside it — exactly as the depot list
        /// is. Caching a per-caller answer under a global key would serve one
        /// user's organisation chart to another, which is the easy mistake here and
        /// the worse of the two failures.
        ///
        /// The reach itself is wider than the grant: a depot manager sees the
        /// division their depot sits in, because a depot with no division reads as
        /// an orphan on every screen that names both.
        /// </summary>
        public async Task<List<DivisionResponseDto>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            var all = await _cache.GetOrCreateAsync(
                CacheKeys.Divisions,
                ct => LoadAllAsync(ct),
                CacheKeys.ReferenceDataExpiry,
                cancellationToken);

            var scope = _currentUser.Scope;

            if (scope.IsUnrestricted)
            {
                return all;
            }

            // The depots are cached too, so resolving "which division holds my
            // depot" costs a lookup rather than a query.
            var reachable = await _context.Depots
                .AsNoTracking()
                .Where(depot => scope.DepotIds.Contains(depot.Id))
                .Select(depot => depot.DivisionId)
                .Distinct()
                .ToListAsync(cancellationToken);

            return all
                .Where(division =>
                    scope.DivisionIds.Contains(division.Id) || reachable.Contains(division.Id))
                .ToList();
        }

        private async Task<List<DivisionResponseDto>> LoadAllAsync(CancellationToken cancellationToken)
        {
            return await _context.Divisions
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new DivisionResponseDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name
                })
                .ToListAsync(cancellationToken);
        }
    }
}
