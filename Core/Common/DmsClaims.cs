namespace Core.Common
{
    /// <summary>
    /// Claim types this system issues beyond the standard ones.
    ///
    /// Named in one place because the token is written in Infrastructure and read
    /// in API — a typo in either would not fail to compile, it would silently
    /// produce a caller whose scope is empty, which reads as "sees nothing"
    /// rather than as a bug.
    /// </summary>
    public static class DmsClaims
    {
        /// <summary>A division the caller manages. Repeated once per division.</summary>
        public const string Division = "dms:division";

        /// <summary>A depot the caller works at. Repeated once per depot.</summary>
        public const string Depot = "dms:depot";
    }
}
