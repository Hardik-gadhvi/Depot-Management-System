using Application.DTOs;
using Core.Entities;
using Core.Exceptions;
using Application.Interfaces;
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
    public class AuthService : IAuthService
    {
        /// <summary>
        /// Every authentication failure returns this, whatever the underlying cause.
        /// Distinct messages for "no such user" / "wrong password" / "no role" let
        /// an attacker enumerate accounts.
        /// </summary>
        private const string InvalidCredentialsMessage = "Invalid email or password.";

        private const string SessionExpiredMessage =
            "Your session has expired. Please sign in again.";

        private readonly DataContext _context;
        private readonly IJwtTokenService _jwtService;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ILogger<AuthService> _logger;

        public AuthService(
            DataContext context,
            IJwtTokenService jwtService,
            IPasswordHasher passwordHasher,
            ILogger<AuthService> logger)
        {
            _context = context;
            _jwtService = jwtService;
            _passwordHasher = passwordHasher;
            _logger = logger;
        }

        public async Task<AuthResult> LoginAsync(
            LoginRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var email = NormalizeEmail(request.Email);

            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Email == email && x.IsActive, cancellationToken);

            if (user is null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
            {
                _logger.LogWarning("Failed login attempt for {Email}", email);
                throw new UnauthorizedException(InvalidCredentialsMessage);
            }

            var grants = await GetGrantsAsync(user.Id, cancellationToken);

            if (grants.Roles.Count == 0)
            {
                _logger.LogWarning(
                    "User {UserId} authenticated but has no active role mapping", user.Id);
                throw new UnauthorizedException(InvalidCredentialsMessage);
            }

            _logger.LogInformation(
                "User {UserId} signed in with roles {Roles}", user.Id, grants.Roles);

            return await IssueAsync(user, grants, cancellationToken);
        }

        public async Task<AuthResult> RefreshAsync(
            string refreshToken,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                throw new UnauthorizedException(SessionExpiredMessage);

            var hash = _jwtService.HashRefreshToken(refreshToken);
            var now = DateTime.UtcNow;

            var stored = await _context.RefreshTokens
                .FirstOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);

            if (stored is null)
                throw new UnauthorizedException(SessionExpiredMessage);

            // A token that was already rotated should never be presented again.
            // The only ways this happens are a stolen cookie being replayed or a
            // client bug, and we cannot tell them apart — so assume compromise and
            // end every session for the user.
            if (stored.IsRevoked)
            {
                _logger.LogWarning(
                    "Refresh token reuse detected for user {UserId}; revoking all active tokens",
                    stored.UserId);

                await _context.RevokeRefreshTokensAsync(stored.UserId, now, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);

                throw new UnauthorizedException(SessionExpiredMessage);
            }

            if (stored.IsExpired(now))
                throw new UnauthorizedException(SessionExpiredMessage);

            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == stored.UserId && x.IsActive, cancellationToken);

            if (user is null)
            {
                // Deactivated between refreshes.
                await _context.RevokeRefreshTokensAsync(stored.UserId, now, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
                throw new UnauthorizedException(SessionExpiredMessage);
            }

            var grants = await GetGrantsAsync(user.Id, cancellationToken);

            if (grants.Roles.Count == 0)
            {
                await _context.RevokeRefreshTokensAsync(user.Id, now, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
                throw new UnauthorizedException(SessionExpiredMessage);
            }

            var issued = await IssueAsync(user, grants, cancellationToken, rotatedFrom: stored);

            _logger.LogInformation("Refresh token rotated for user {UserId}", user.Id);

            return issued;
        }

        public async Task LogoutAsync(
            string? refreshToken,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return;

            var hash = _jwtService.HashRefreshToken(refreshToken);

            var stored = await _context.RefreshTokens
                .FirstOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);

            // Signing out with an unknown or already-revoked token is not an error;
            // the caller's intent is satisfied either way.
            if (stored is null || stored.IsRevoked)
                return;

            stored.IsRevoked = true;
            stored.RevokedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("User {UserId} signed out", stored.UserId);
        }

        /// <summary>
        /// Issues an access token plus a fresh refresh token, optionally marking the
        /// token it replaces. Both writes go in one SaveChanges so a rotation can
        /// never leave the old token revoked without a replacement existing.
        /// </summary>
        private async Task<AuthResult> IssueAsync(
            User user,
            UserGrants grants,
            CancellationToken cancellationToken,
            RefreshToken? rotatedFrom = null)
        {
            var accessToken = _jwtService.GenerateAccessToken(user, grants);
            var refresh = _jwtService.GenerateRefreshToken(user.Id);

            await _context.RefreshTokens.AddAsync(refresh.Entity, cancellationToken);

            if (rotatedFrom is not null)
            {
                rotatedFrom.IsRevoked = true;
                rotatedFrom.RevokedAt = DateTime.UtcNow;
                rotatedFrom.ReplacedByTokenId = refresh.Entity.Id;
            }

            await _context.SaveChangesAsync(cancellationToken);

            return new AuthResult
            {
                RefreshToken = refresh.RawToken,
                RefreshTokenExpiresAt = refresh.Entity.ExpiryDate,
                Response = new AuthResponseDto
                {
                    AccessToken = accessToken.Value,
                    AccessTokenExpiresAt = accessToken.ExpiresAtUtc,
                    User = new UserSummaryDto
                    {
                        Id = user.Id,
                        UserName = user.UserName,
                        Email = user.Email,
                        Roles = grants.Roles
                    }
                }
            };
        }

        /// <summary>
        /// The caller's active mappings, flattened into what the token needs.
        ///
        /// One query rather than three: the same rows carry the role names and the
        /// scope, and reading them separately would leave a window in which a grant
        /// withdrawn between the two reads produced a token with a role but no
        /// scope — which reads as "sees nothing" and looks like a bug to whoever
        /// hits it.
        /// </summary>
        private async Task<UserGrants> GetGrantsAsync(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var mappings = await _context.UserOrganizationMappings
                .AsNoTracking()
                .Where(x => x.UserId == userId && x.IsActive)
                .Select(x => new { RoleName = x.Role.Name, x.DivisionId, x.DepotId })
                .ToListAsync(cancellationToken);

            return new UserGrants(
                mappings.Select(x => x.RoleName).Distinct().ToList(),

                // Only mappings without a depot count as division authority. A
                // depot grant also stores the depot's division — derived, so the
                // row cannot contradict itself — and reading that as division-wide
                // access would silently promote every depot manager to running
                // their whole division.
                mappings.Where(x => x.DivisionId.HasValue && !x.DepotId.HasValue)
                    .Select(x => x.DivisionId!.Value).Distinct().ToList(),

                mappings.Where(x => x.DepotId.HasValue)
                    .Select(x => x.DepotId!.Value).Distinct().ToList());
        }

        // Trim only. Case-folding emails would change how existing rows match and
        // belongs with the schema change that makes the Email index case-insensitive.
        private static string NormalizeEmail(string email) => email.Trim();
    }
}
