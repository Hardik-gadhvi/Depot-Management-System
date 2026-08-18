using Application.DTOs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    /// <summary>
    /// What a user may do to their own account.
    ///
    /// Deliberately separate from <see cref="IUserService"/>, which is the
    /// administrator's view. The two look similar and are not: an administrator
    /// resets somebody's password without knowing it, a user changes their own by
    /// proving they know it. Sharing one method would mean one of those rules
    /// being weakened to fit the other.
    ///
    /// Every method acts on the caller, so none of them takes a user id from the
    /// outside — there is no argument here that could name somebody else.
    /// </summary>
    public interface IProfileService
    {
        Task<ProfileDto> GetAsync(CancellationToken cancellationToken = default);

        Task UpdateAsync(UpdateProfileDto dto, CancellationToken cancellationToken = default);

        /// <summary>Changes the sign-in identifier. Requires the current password.</summary>
        Task ChangeEmailAsync(ChangeEmailDto dto, CancellationToken cancellationToken = default);

        /// <summary>
        /// Changes the password and ends every session, this one included — the
        /// caller signs in again with the new password.
        /// </summary>
        Task ChangePasswordAsync(ChangePasswordDto dto, CancellationToken cancellationToken = default);

        Task<PreferencesDto> GetPreferencesAsync(CancellationToken cancellationToken = default);

        Task<PreferencesDto> UpdatePreferencesAsync(
            PreferencesDto dto, CancellationToken cancellationToken = default);

        /// <summary>Stores a photo. The content type is taken from the bytes, not the caller.</summary>
        Task SetPhotoAsync(byte[] content, CancellationToken cancellationToken = default);

        Task RemovePhotoAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Any user's photo, for showing colleagues in lists. Null when they have
        /// none.
        /// </summary>
        Task<UserPhotoDto?> GetPhotoAsync(Guid userId, CancellationToken cancellationToken = default);
    }

    public record UserPhotoDto(byte[] Content, string ContentType, DateTime UpdatedAt);
}
