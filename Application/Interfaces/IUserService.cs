using Application.Common;
using Application.DTOs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    /// <summary>
    /// User administration: who exists, what they may do, and whether they may
    /// sign in at all.
    ///
    /// Account creation lives here rather than on <see cref="IAuthService"/>
    /// because it is an administrative act on the organisation, not part of the
    /// sign-in exchange. Authentication only reads the mappings this service
    /// writes.
    ///
    /// Every method that narrows someone's access takes the acting user's id.
    /// That is not for auditing — it is how the service refuses to let an
    /// administrator lock themselves, or the last administrator, out.
    /// </summary>
    public interface IUserService
    {
        Task<PagedResponse<UserListItemDto>> SearchAsync(
            UserQuery query,
            CancellationToken cancellationToken = default);

        Task<UserDetailDto> GetByIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default);

        /// <summary>Creates an account and its first role grant in one transaction.</summary>
        Task<Guid> CreateAsync(
            CreateUserDto dto,
            Guid actingUserId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Grants a role, optionally scoped to a division or depot. Re-granting a
        /// previously removed assignment revives it rather than inserting a duplicate.
        /// </summary>
        Task<Guid> AssignRoleAsync(
            Guid userId,
            AssignRoleDto dto,
            Guid actingUserId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Withdraws a grant. Refused if it is the user's last one — an account
        /// with no role cannot sign in, and deactivating the user says that
        /// plainly instead.
        /// </summary>
        Task RemoveAssignmentAsync(
            Guid userId,
            Guid assignmentId,
            Guid actingUserId,
            CancellationToken cancellationToken = default);

        /// <summary>Enables or disables sign-in. Disabling also ends every live session.</summary>
        Task SetActiveAsync(
            Guid userId,
            bool isActive,
            Guid actingUserId,
            CancellationToken cancellationToken = default);

        /// <summary>Sets a new password on someone else's account and ends their sessions.</summary>
        Task ResetPasswordAsync(
            Guid userId,
            ResetPasswordDto dto,
            Guid actingUserId,
            CancellationToken cancellationToken = default);
    }
}
