using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class User : BaseEntity
    {
        public string UserName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string PasswordHash { get; set; } = null!;

        /// <summary>Optional. Nobody is contacted by the system, so nothing depends on it.</summary>
        public string? PhoneNumber { get; set; }

        /// <summary>Kept in its own table so a user query never drags image bytes.</summary>
        public UserPhoto? Photo { get; set; }

        public UserPreferences? Preferences { get; set; }

        public ICollection<UserOrganizationMapping> OrganizationMappings { get; set; } = new List<UserOrganizationMapping>();
        public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    }

}
