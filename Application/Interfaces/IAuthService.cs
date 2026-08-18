using Application.DTOs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IAuthService
    {
        Task<AuthResult> LoginAsync(
            LoginRequestDto request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Validates a refresh token, rotates it, and issues a new access token.
        /// Presenting an already-rotated token is treated as a leak and revokes
        /// every active token for that user.
        /// </summary>
        Task<AuthResult> RefreshAsync(
            string refreshToken,
            CancellationToken cancellationToken = default);

        /// <summary>Revokes the presented refresh token. Safe to call with a stale value.</summary>
        Task LogoutAsync(
            string? refreshToken,
            CancellationToken cancellationToken = default);
    }
}
