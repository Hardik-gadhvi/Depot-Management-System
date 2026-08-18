namespace Core.Common
{
    public class CorsSettings
    {
        public const string SectionName = "Cors";

        /// <summary>
        /// Explicit origin allow-list. Credentials are enabled on the policy, so a
        /// wildcard is neither permitted by the spec nor accepted here.
        /// </summary>
        public string[] AllowedOrigins { get; set; } = Array.Empty<string>();
    }
}
