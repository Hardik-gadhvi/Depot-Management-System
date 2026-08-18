using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Application.Specifications;
using Core.Authorization;
using Core.Common;
using Core.Entities;
using Core.Exceptions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    /// <summary>
    /// User administration.
    ///
    /// Two invariants drive nearly every rule here:
    ///
    ///   1. An account that cannot sign in should not be reachable by accident.
    ///      Sign-in requires an active role mapping, so a user is created with one
    ///      and can never be stripped of the last one. Withdrawing access is done
    ///      by deactivating the account, which says so honestly.
    ///
    ///   2. The organisation must always have at least one administrator. Every
    ///      path that could remove the last one is refused, including the paths an
    ///      administrator might take against their own account.
    /// </summary>
    public class UserService : IUserService
    {
        private readonly DataContext _context;
        private readonly IRepository<User> _users;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ILogger<UserService> _logger;

        public UserService(
            DataContext context,
            IRepository<User> users,
            IPasswordHasher passwordHasher,
            ILogger<UserService> logger)
        {
            _context = context;
            _users = users;
            _passwordHasher = passwordHasher;
            _logger = logger;
        }

        public async Task<PagedResponse<UserListItemDto>> SearchAsync(
            UserQuery query,
            CancellationToken cancellationToken = default)
        {
            var page = await _users.PagedListAsync(
                new UsersWithFilterSpecification(query),
                query.PageNumber,
                query.PageSize,
                cancellationToken);

            // One row per active mapping comes back from the database, so a user
            // holding DepotManager at two depots would list the role twice. It is
            // collapsed here rather than in the query: a DISTINCT inside a
            // collection projection buys a translation risk for no gain at this
            // page size.
            foreach (var item in page.Items)
            {
                item.Roles = item.Roles.Distinct().OrderBy(name => name).ToList();
            }

            return page;
        }

        public async Task<UserDetailDto> GetByIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var user = await _context.Users
                .AsNoTracking()
                .Where(x => x.Id == userId)
                .Select(x => new UserDetailDto
                {
                    Id = x.Id,
                    UserName = x.UserName,
                    Email = x.Email,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    Assignments = x.OrganizationMappings
                        .Where(mapping => mapping.IsActive)
                        .OrderBy(mapping => mapping.Role.Name)
                        .Select(mapping => new UserAssignmentDto
                        {
                            Id = mapping.Id,
                            RoleId = mapping.RoleId,
                            RoleName = mapping.Role.Name,
                            DivisionId = mapping.DivisionId,
                            DivisionName = mapping.DivisionId == null ? null : mapping.Division.Name,
                            DepotId = mapping.DepotId,
                            DepotName = mapping.DepotId == null ? null : mapping.Depot.Name
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            return user ?? throw new NotFoundException("User", userId);
        }

        public async Task<Guid> CreateAsync(
            CreateUserDto dto,
            Guid actingUserId,
            CancellationToken cancellationToken = default)
        {
            var email = NormalizeEmail(dto.Email);

            // Checked explicitly so the caller gets "that email is taken" rather
            // than a unique-index violation.
            if (await _context.Users.AnyAsync(x => x.Email == email, cancellationToken))
                throw new ConflictException($"A user with the email '{dto.Email}' already exists.");

            var scope = await ResolveScopeAsync(dto.Assignment, cancellationToken);

            var now = DateTime.UtcNow;
            var user = new User
            {
                Id = Guid.NewGuid(),
                UserName = dto.UserName.Trim(),
                Email = email,
                PasswordHash = _passwordHasher.HashPassword(dto.Password),
                CreatedAt = now,
                CreatedBy = actingUserId,
                IsActive = true
            };

            // Both rows go in one SaveChanges, which is already atomic — an
            // explicit transaction would add ceremony without adding a guarantee.
            // What matters is that the account never exists without its grant.
            await _context.Users.AddAsync(user, cancellationToken);
            await _context.UserOrganizationMappings.AddAsync(
                NewMapping(user.Id, scope, actingUserId, now), cancellationToken);

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "User {UserId} created by {ActingUserId} with role {Role}",
                user.Id, actingUserId, scope.Role.Name);

            return user.Id;
        }

        public async Task<Guid> AssignRoleAsync(
            Guid userId,
            AssignRoleDto dto,
            Guid actingUserId,
            CancellationToken cancellationToken = default)
        {
            // Deliberately not filtered on IsActive: granting a role to a suspended
            // account is legitimate preparation for reinstating it.
            if (!await _context.Users.AnyAsync(x => x.Id == userId, cancellationToken))
                throw new NotFoundException("User", userId);

            var scope = await ResolveScopeAsync(dto, cancellationToken);

            // The unique index spans (UserId, RoleId, DivisionId, DepotId) and does
            // not include IsActive, so a grant that was withdrawn still occupies its
            // slot. Re-granting has to revive that row; inserting a second one would
            // fail on the index.
            var existing = await _context.UserOrganizationMappings
                .FirstOrDefaultAsync(
                    x => x.UserId == userId
                         && x.RoleId == scope.Role.Id
                         && x.DivisionId == scope.DivisionId
                         && x.DepotId == scope.DepotId,
                    cancellationToken);

            if (existing is not null && existing.IsActive)
            {
                throw new ConflictException(
                    $"This user already holds the {scope.Role.Name} role for that part of the organisation.");
            }

            Guid assignmentId;

            if (existing is not null)
            {
                existing.IsActive = true;
                assignmentId = existing.Id;
            }
            else
            {
                var mapping = NewMapping(userId, scope, actingUserId, DateTime.UtcNow);
                await _context.UserOrganizationMappings.AddAsync(mapping, cancellationToken);
                assignmentId = mapping.Id;
            }

            await _context.SaveChangesAsync(cancellationToken);

            // No session revocation here. The grant is additive, and the new role
            // reaches the claims on the next token refresh; ending a session to
            // deliver good news would be gratuitous.
            _logger.LogInformation(
                "Role {Role} granted to user {UserId} by {ActingUserId}",
                scope.Role.Name, userId, actingUserId);

            return assignmentId;
        }

        public async Task RemoveAssignmentAsync(
            Guid userId,
            Guid assignmentId,
            Guid actingUserId,
            CancellationToken cancellationToken = default)
        {
            var mapping = await _context.UserOrganizationMappings
                .Include(x => x.Role)
                .FirstOrDefaultAsync(
                    x => x.Id == assignmentId && x.UserId == userId && x.IsActive,
                    cancellationToken);

            if (mapping is null)
                throw new NotFoundException("Role assignment", assignmentId);

            var remaining = await _context.UserOrganizationMappings
                .CountAsync(
                    x => x.UserId == userId && x.IsActive && x.Id != assignmentId,
                    cancellationToken);

            if (remaining == 0)
            {
                throw new BusinessRuleException(
                    "A user must keep at least one role.",
                    new[]
                    {
                        "Removing the last role would leave an account that cannot sign in. " +
                        "Deactivate the user instead, or grant the replacement role first."
                    });
            }

            if (mapping.Role.Name == DmsRoles.Admin)
            {
                if (userId == actingUserId)
                {
                    throw new ForbiddenException(
                        "You cannot withdraw your own administrator role. " +
                        "Ask another administrator to do it.");
                }

                await EnsureAnotherAdministratorRemainsAsync(userId, cancellationToken);
            }

            mapping.IsActive = false;

            // The role claim in any token this user holds is now wrong. Revoking
            // their refresh tokens is what makes the withdrawal take effect — in the
            // same SaveChanges, so the two cannot come apart.
            await _context.RevokeRefreshTokensAsync(userId, DateTime.UtcNow, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Role {Role} withdrawn from user {UserId} by {ActingUserId}",
                mapping.Role.Name, userId, actingUserId);
        }

        public async Task SetActiveAsync(
            Guid userId,
            bool isActive,
            Guid actingUserId,
            CancellationToken cancellationToken = default)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);

            if (user is null)
                throw new NotFoundException("User", userId);

            if (user.IsActive == isActive)
                return;

            if (!isActive)
            {
                if (userId == actingUserId)
                    throw new ForbiddenException("You cannot deactivate your own account.");

                await EnsureAnotherAdministratorRemainsAsync(userId, cancellationToken);

                await _context.RevokeRefreshTokensAsync(userId, DateTime.UtcNow, cancellationToken);
            }

            user.IsActive = isActive;

            await _context.SaveChangesAsync(cancellationToken);

            if (isActive)
            {
                var hasRole = await _context.UserOrganizationMappings
                    .AnyAsync(x => x.UserId == userId && x.IsActive, cancellationToken);

                // Reactivation restores the account, not its access. Surfacing this
                // as a warning rather than an error keeps the two decisions separate.
                if (!hasRole)
                {
                    _logger.LogWarning(
                        "User {UserId} was reactivated but holds no role and still cannot sign in",
                        userId);
                }
            }

            _logger.LogInformation(
                "User {UserId} {State} by {ActingUserId}",
                userId, isActive ? "activated" : "deactivated", actingUserId);
        }

        public async Task ResetPasswordAsync(
            Guid userId,
            ResetPasswordDto dto,
            Guid actingUserId,
            CancellationToken cancellationToken = default)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);

            if (user is null)
                throw new NotFoundException("User", userId);

            user.PasswordHash = _passwordHasher.HashPassword(dto.NewPassword);

            // A password reset is only half a remedy if the sessions opened with the
            // old one survive it.
            await _context.RevokeRefreshTokensAsync(userId, DateTime.UtcNow, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Password for user {UserId} reset by {ActingUserId}", userId, actingUserId);
        }

        /// <summary>
        /// Turns a requested grant into one that is known to make sense: the role
        /// exists, the shape matches the role's scope, and the ids resolve.
        ///
        /// For a depot grant the division is derived from the depot rather than
        /// taken from the caller, so the two can never disagree in the stored row.
        /// A division sent alongside a depot is checked, not ignored.
        /// </summary>
        private async Task<ResolvedScope> ResolveScopeAsync(
            AssignRoleDto dto,
            CancellationToken cancellationToken)
        {
            var role = await _context.Roles
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == dto.RoleId && x.IsActive, cancellationToken);

            if (role is null)
                throw new NotFoundException("Role", dto.RoleId);

            RoleScopeRules.EnsureAssignmentIsValid(role.Name, dto.DivisionId, dto.DepotId);

            if (dto.DepotId.HasValue)
            {
                var depot = await _context.Depots
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x => x.Id == dto.DepotId.Value && x.IsActive, cancellationToken);

                if (depot is null)
                    throw new NotFoundException("Depot", dto.DepotId.Value);

                if (dto.DivisionId.HasValue && dto.DivisionId.Value != depot.DivisionId)
                {
                    throw new BusinessRuleException(
                        "That depot does not belong to the division selected.",
                        new[] { "Choose a depot within the division, or leave the division empty." });
                }

                return new ResolvedScope(role, depot.DivisionId, depot.Id);
            }

            if (dto.DivisionId.HasValue)
            {
                await _context.EnsureDivisionExistsAsync(dto.DivisionId.Value, cancellationToken);
            }

            return new ResolvedScope(role, dto.DivisionId, null);
        }

        /// <summary>
        /// Refuses the change if this user is the only administrator left standing.
        /// Counted across users rather than mappings: an Admin grant is unscoped, so
        /// the unique index already limits a user to one of them.
        /// </summary>
        private async Task EnsureAnotherAdministratorRemainsAsync(
            Guid excludedUserId,
            CancellationToken cancellationToken)
        {
            var isAdministrator = await _context.UserOrganizationMappings
                .AnyAsync(
                    x => x.UserId == excludedUserId
                         && x.IsActive
                         && x.Role.Name == DmsRoles.Admin,
                    cancellationToken);

            if (!isAdministrator)
                return;

            var anotherRemains = await _context.UserOrganizationMappings
                .AnyAsync(
                    x => x.UserId != excludedUserId
                         && x.IsActive
                         && x.User.IsActive
                         && x.Role.Name == DmsRoles.Admin,
                    cancellationToken);

            if (!anotherRemains)
            {
                throw new BusinessRuleException(
                    "This is the only administrator account.",
                    new[]
                    {
                        "Grant the administrator role to someone else first — " +
                        "otherwise nobody can administer the system."
                    });
            }
        }

        private static UserOrganizationMapping NewMapping(
            Guid userId,
            ResolvedScope scope,
            Guid actingUserId,
            DateTime now) =>
            new()
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RoleId = scope.Role.Id,
                DivisionId = scope.DivisionId,
                DepotId = scope.DepotId,
                CreatedAt = now,
                CreatedBy = actingUserId,
                IsActive = true
            };

        // Trim only, matching the sign-in path. Case-folding emails would change how
        // existing rows match and belongs with the schema change that makes the
        // Email index case-insensitive.
        private static string NormalizeEmail(string email) => email.Trim();

        private sealed record ResolvedScope(Role Role, Guid? DivisionId, Guid? DepotId);
    }
}
