using System.ComponentModel.DataAnnotations;

namespace Core.Common
{
    public class JwtSettings
    {
        public const string SectionName = "Jwt";

        /// <summary>HMAC-SHA256 requires a key of at least 256 bits.</summary>
        public const int MinimumKeyLengthBytes = 32;

        [Required]
        public string Issuer { get; set; } = null!;

        [Required]
        public string Audience { get; set; } = null!;

        [Required]
        public string Key { get; set; } = null!;

        [Range(1, 1440)]
        public int AccessTokenExpiryMinutes { get; set; }

        [Range(1, 90)]
        public int RefreshTokenExpiryDays { get; set; }
    }
}
