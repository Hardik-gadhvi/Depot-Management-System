using Application.DTOs;
using Application.Interfaces;
using Core.Authorization;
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
    public class RoleService : IRoleService
    {
        private readonly DataContext _context;
        private readonly ICacheService _cache;

        public RoleService(DataContext context, ICacheService cache)
        {
            _context = context;
            _cache = cache;
        }

        public async Task<Guid> CreateAsync(
            CreateRoleDto dto,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var name = dto.Name.Trim();

            if (await _context.Roles.AnyAsync(x => x.Name == name, cancellationToken))
                throw new ConflictException($"A role named '{name}' already exists.");

            var role = new Role
            {
                Id = Guid.NewGuid(),
                Name = name,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                IsActive = true
            };

            await _context.Roles.AddAsync(role, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            // Evict rather than update: the list is rebuilt from the database on the
            // next read, so the cache can never hold a shape the query would not produce.
            await _cache.RemoveAsync(CacheKeys.Roles, cancellationToken);

            return role.Id;
        }

        public async Task<List<RoleResponseDto>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            var roles = await _cache.GetOrCreateAsync(
                CacheKeys.Roles,
                ct => LoadAllAsync(ct),
                CacheKeys.ReferenceDataExpiry,
                cancellationToken);

            // Derived from the name, so it is applied after the cache rather than
            // stored in it — a cached copy written before the rule changed would
            // otherwise keep serving the old answer until it expired.
            foreach (var role in roles)
            {
                role.Scope = RoleScopeRules.ScopeOf(role.Name);
            }

            return roles;
        }

        private async Task<List<RoleResponseDto>> LoadAllAsync(CancellationToken cancellationToken)
        {
            return await _context.Roles
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new RoleResponseDto
                {
                    Id = x.Id,
                    Name = x.Name
                })
                .ToListAsync(cancellationToken);
        }
    }
}
