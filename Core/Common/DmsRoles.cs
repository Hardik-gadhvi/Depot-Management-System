namespace Core.Common
{
    /// <summary>
    /// Role names as they appear in the JWT role claim and in the Roles table.
    /// Referenced by every authorization attribute so a rename is a compile error
    /// rather than a silently unenforced policy.
    /// </summary>
    public static class DmsRoles
    {
        public const string Admin = "Admin";
        public const string DivisionManager = "DivisionManager";
        public const string DepotManager = "DepotManager";

        /// <summary>Anyone who can raise procurement documents.</summary>
        public const string AdminOrDepotManager = $"{Admin},{DepotManager}";

        /// <summary>Anyone who can approve or act above a single depot.</summary>
        public const string AdminOrDivisionManager = $"{Admin},{DivisionManager}";

        public const string AllRoles = $"{Admin},{DivisionManager},{DepotManager}";

        public static readonly string[] All = { Admin, DivisionManager, DepotManager };
    }
}
