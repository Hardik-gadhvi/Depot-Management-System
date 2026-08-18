using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Core.Common;
using Core.Entities;
using Core.Exceptions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    public class ProfileService : IProfileService
    {
        /// <summary>
        /// Largest photo accepted. Big enough for anything a phone camera produces
        /// after the client downscales it, small enough that a row stays sane.
        /// </summary>
        public const int MaxPhotoBytes = 2 * 1024 * 1024;

        /// <summary>
        /// Shown whether or not the password was right, for the same reason sign-in
        /// has one message: a distinct "wrong password" here tells someone sitting
        /// at an unlocked screen which half of the guess to keep.
        /// </summary>
        private const string PasswordRejected = "That password is not correct.";

        private readonly DataContext _context;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ICurrentUserService _currentUser;
        private readonly ILogger<ProfileService> _logger;

        public ProfileService(
            DataContext context,
            IPasswordHasher passwordHasher,
            ICurrentUserService currentUser,
            ILogger<ProfileService> logger)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _currentUser = currentUser;
            _logger = logger;
        }

        public async Task<ProfileDto> GetAsync(CancellationToken cancellationToken = default)
        {
            var userId = _currentUser.GetRequiredUserId();

            var profile = await _context.Users
                .AsNoTracking()
                .Where(x => x.Id == userId)
                .Select(x => new ProfileDto
                {
                    Id = x.Id,
                    UserName = x.UserName,
                    Email = x.Email,
                    PhoneNumber = x.PhoneNumber,
                    CreatedAt = x.CreatedAt,
                    HasPhoto = x.Photo != null,
                    // The timestamp, not the bytes — this projection must never
                    // pull an image into a request that only draws a header.
                    PhotoVersion = x.Photo != null
                        ? x.Photo.UpdatedAt.Ticks.ToString()
                        : null
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (profile is null)
                throw new NotFoundException("User", userId);

            // From the token rather than a second query: the caller's roles are
            // already established by the time any of this runs.
            profile.Roles = _currentUser.Roles;

            return profile;
        }

        public async Task UpdateAsync(
            UpdateProfileDto dto,
            CancellationToken cancellationToken = default)
        {
            var user = await LoadAsync(cancellationToken);

            user.UserName = dto.UserName.Trim();

            // Empty and absent mean the same thing for an optional field; storing
            // "" would make "has a phone number" true for someone who has none.
            var phone = dto.PhoneNumber?.Trim();
            user.PhoneNumber = string.IsNullOrEmpty(phone) ? null : phone;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("User {UserId} updated their profile", user.Id);
        }

        public async Task ChangeEmailAsync(
            ChangeEmailDto dto,
            CancellationToken cancellationToken = default)
        {
            var user = await LoadAsync(cancellationToken);

            EnsurePasswordMatches(user, dto.CurrentPassword);

            var email = dto.NewEmail.Trim();

            if (string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (await _context.Users.AnyAsync(
                    x => x.Email == email && x.Id != user.Id, cancellationToken))
            {
                throw new ConflictException($"'{email}' is already registered to another account.");
            }

            var previous = user.Email;
            user.Email = email;

            await _context.SaveChangesAsync(cancellationToken);

            // Worth logging both sides: this is the one change that alters who the
            // account *is*, and an audit trail that only records the new value
            // cannot answer "what was it before".
            _logger.LogInformation(
                "User {UserId} changed their email from {Previous} to {Current}",
                user.Id, previous, email);
        }

        public async Task ChangePasswordAsync(
            ChangePasswordDto dto,
            CancellationToken cancellationToken = default)
        {
            var user = await LoadAsync(cancellationToken);

            EnsurePasswordMatches(user, dto.CurrentPassword);

            if (dto.CurrentPassword == dto.NewPassword)
            {
                throw new BusinessRuleException(
                    "The new password is the same as the current one.");
            }

            user.PasswordHash = _passwordHasher.HashPassword(dto.NewPassword);

            // Every session ends, this one included. Keeping the current session
            // alive would need it identified by its refresh cookie, and the cost of
            // getting that subtly wrong — leaving a stolen session running after
            // the victim changed their password — is worse than signing in again.
            await _context.RevokeRefreshTokensAsync(user.Id, DateTime.UtcNow, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("User {UserId} changed their own password", user.Id);
        }

        public async Task<PreferencesDto> GetPreferencesAsync(
            CancellationToken cancellationToken = default)
        {
            var userId = _currentUser.GetRequiredUserId();

            var preferences = await _context.UserPreferences
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

            // Absent means "never set", which is the same as the defaults. Writing
            // a row on first read would turn a GET into a write for no gain.
            return preferences is null
                ? new PreferencesDto()
                : ToDto(preferences);
        }

        public async Task<PreferencesDto> UpdatePreferencesAsync(
            PreferencesDto dto,
            CancellationToken cancellationToken = default)
        {
            var userId = _currentUser.GetRequiredUserId();

            var preferences = await _context.UserPreferences
                .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

            if (preferences is null)
            {
                preferences = new UserPreferences { UserId = userId };
                await _context.UserPreferences.AddAsync(preferences, cancellationToken);
            }

            if (dto.DefaultDepotId.HasValue)
            {
                // Checked against the caller's own scope, not merely for existence:
                // a default pointing at a depot they cannot see would pre-select a
                // filter that returns nothing and looks like a broken screen.
                await _context.EnsureDepotIsInScopeAsync(
                    _currentUser.Scope, dto.DefaultDepotId.Value, cancellationToken);
            }

            preferences.Theme = NormalizeTheme(dto.Theme);
            preferences.DefaultDepotId = dto.DefaultDepotId;
            preferences.DefaultPageSize = ClampPageSize(dto.DefaultPageSize);

            await _context.SaveChangesAsync(cancellationToken);

            return ToDto(preferences);
        }

        public async Task SetPhotoAsync(
            byte[] content,
            CancellationToken cancellationToken = default)
        {
            if (content.Length == 0)
                throw new BadRequestException("The uploaded file is empty.");

            if (content.Length > MaxPhotoBytes)
            {
                throw new BusinessRuleException(
                    "That image is too large.",
                    new[] { $"Photos must be {MaxPhotoBytes / (1024 * 1024)} MB or smaller." });
            }

            // From the bytes, never from the upload's own Content-Type. The value
            // stored here is echoed back on download, so taking the caller's word
            // would let them decide what the browser does with the response.
            var contentType = ImageFormat.Detect(content);

            if (contentType is null)
            {
                throw new BusinessRuleException(
                    "That file is not an image this system accepts.",
                    new[] { "Upload a JPEG, PNG or WebP." });
            }

            var userId = _currentUser.GetRequiredUserId();

            var photo = await _context.UserPhotos
                .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

            if (photo is null)
            {
                photo = new UserPhoto { UserId = userId };
                await _context.UserPhotos.AddAsync(photo, cancellationToken);
            }

            photo.Content = content;
            photo.ContentType = contentType;
            photo.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "User {UserId} set a profile photo ({Bytes} bytes, {ContentType})",
                userId, content.Length, contentType);
        }

        public async Task RemovePhotoAsync(CancellationToken cancellationToken = default)
        {
            var userId = _currentUser.GetRequiredUserId();

            var photo = await _context.UserPhotos
                .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

            // Removing a photo that is not there is not an error — the caller's
            // intent is satisfied either way.
            if (photo is null)
            {
                return;
            }

            _context.UserPhotos.Remove(photo);

            await _context.SaveChangesAsync(cancellationToken);
        }

        public async Task<UserPhotoDto?> GetPhotoAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            // Any signed-in user may see a colleague's photo — they appear beside
            // names on shared screens. It is not scoped by depot for that reason.
            var photo = await _context.UserPhotos
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

            return photo is null
                ? null
                : new UserPhotoDto(photo.Content, photo.ContentType, photo.UpdatedAt);
        }

        private async Task<User> LoadAsync(CancellationToken cancellationToken)
        {
            var userId = _currentUser.GetRequiredUserId();

            return await _context.Users.FirstOrDefaultAsync(x => x.Id == userId, cancellationToken)
                   ?? throw new NotFoundException("User", userId);
        }

        private void EnsurePasswordMatches(User user, string password)
        {
            if (!_passwordHasher.VerifyPassword(password, user.PasswordHash))
            {
                _logger.LogWarning(
                    "User {UserId} failed the password check on a profile change", user.Id);

                throw new UnauthorizedException(PasswordRejected);
            }
        }

        private static PreferencesDto ToDto(UserPreferences preferences) => new()
        {
            Theme = preferences.Theme,
            DefaultDepotId = preferences.DefaultDepotId,
            DefaultPageSize = preferences.DefaultPageSize
        };

        /// <summary>An unrecognised theme falls back rather than being stored and later rendering nothing.</summary>
        private static string NormalizeTheme(string? theme) => theme switch
        {
            "light" or "dark" or "system" => theme,
            _ => "system"
        };

        /// <summary>The same bounds a request is clamped to, so a preference cannot ask for more.</summary>
        private static int ClampPageSize(int pageSize) => pageSize switch
        {
            < 1 => PageRequest.DefaultPageSize,
            > PageRequest.MaxPageSize => PageRequest.MaxPageSize,
            _ => pageSize
        };
    }
}
