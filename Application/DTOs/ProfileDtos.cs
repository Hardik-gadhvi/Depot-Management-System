using System;

namespace Application.DTOs
{
    /// <summary>The signed-in user's own account, as the profile screen shows it.</summary>
    public class ProfileDto
    {
        public Guid Id { get; set; }
        public string UserName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string? PhoneNumber { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>False when there is nothing to fetch, so the client can skip the request.</summary>
        public bool HasPhoto { get; set; }

        /// <summary>
        /// Changes whenever the photo does. The client appends it to the fetch so a
        /// replaced photo is not served from a stale cache entry.
        /// </summary>
        public string? PhotoVersion { get; set; }

        public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    }

    /// <summary>
    /// The fields a user may change about themselves without proving anything.
    ///
    /// Email is not among them: it is the sign-in identifier, so it has its own
    /// endpoint that asks for the current password.
    /// </summary>
    public class UpdateProfileDto
    {
        public string UserName { get; set; } = null!;
        public string? PhoneNumber { get; set; }
    }

    public class ChangeEmailDto
    {
        public string NewEmail { get; set; } = null!;

        /// <summary>
        /// Required. Changing the sign-in identifier from an unattended session is
        /// an account takeover, so it costs a password.
        /// </summary>
        public string CurrentPassword { get; set; } = null!;
    }

    public class ChangePasswordDto
    {
        public string CurrentPassword { get; set; } = null!;
        public string NewPassword { get; set; } = null!;
    }

    public class PreferencesDto
    {
        /// <summary>"light", "dark" or "system".</summary>
        public string Theme { get; set; } = "system";

        public Guid? DefaultDepotId { get; set; }
        public int DefaultPageSize { get; set; } = 20;
    }
}
