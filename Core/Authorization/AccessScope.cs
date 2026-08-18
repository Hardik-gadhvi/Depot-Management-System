using Core.Common;

namespace Core.Authorization
{
    /// <summary>
    /// How much of the organisation the caller may see.
    ///
    /// The counterpart to <see cref="RoleScopeRules"/>: that decides what a grant
    /// must be scoped to when it is made, this decides what those grants mean when
    /// a query runs. Until this existed the mappings recorded what a user managed
    /// and nothing consulted them — a division manager saw every depot in the
    /// country.
    ///
    /// Built from the token's claims, so it costs no query. The trade is the one
    /// already accepted for roles: a withdrawn grant takes effect at the next
    /// refresh rather than the next request, which is bounded by the short access
    /// token lifetime and by revoking refresh tokens whenever a grant changes.
    ///
    /// An empty scope matches nothing. That is deliberate — a user with no
    /// mappings cannot sign in at all, so reaching a query with an empty scope
    /// means something is wrong, and showing nothing is the safe reading of it.
    /// </summary>
    public sealed class AccessScope
    {
        /// <summary>Sees everything. Only an administrator gets this.</summary>
        public static readonly AccessScope Unrestricted =
            new(true, Array.Empty<Guid>(), Array.Empty<Guid>());

        /// <summary>Sees nothing.</summary>
        public static readonly AccessScope Nothing =
            new(false, Array.Empty<Guid>(), Array.Empty<Guid>());

        private AccessScope(
            bool isUnrestricted,
            IReadOnlyList<Guid> divisionIds,
            IReadOnlyList<Guid> depotIds)
        {
            IsUnrestricted = isUnrestricted;
            DivisionIds = divisionIds;
            DepotIds = depotIds;
        }

        public bool IsUnrestricted { get; }

        /// <summary>Divisions the caller manages — every depot inside one is in scope.</summary>
        public IReadOnlyList<Guid> DivisionIds { get; }

        /// <summary>Individual depots the caller works at.</summary>
        public IReadOnlyList<Guid> DepotIds { get; }

        /// <summary>
        /// Reads a caller's scope from their roles and grants.
        ///
        /// "An administrator sees everything" is decided here and nowhere else. It
        /// is genuinely a rule about authority rather than a query detail, and a
        /// second copy of it in a specification is how one screen ends up quietly
        /// disagreeing with another.
        /// </summary>
        public static AccessScope From(
            IEnumerable<string> roles,
            IEnumerable<Guid> divisionIds,
            IEnumerable<Guid> depotIds)
        {
            if (roles.Contains(DmsRoles.Admin))
            {
                return Unrestricted;
            }

            var divisions = divisionIds.Distinct().ToArray();
            var depots = depotIds.Distinct().ToArray();

            return divisions.Length == 0 && depots.Length == 0
                ? Nothing
                : new AccessScope(false, divisions, depots);
        }

        /// <summary>
        /// Whether a depot is in scope, given the division it belongs to.
        ///
        /// The division has to be supplied because a scope holds ids, not the
        /// organisation chart — the caller looks the depot up once and asks.
        /// </summary>
        public bool Allows(Guid depotId, Guid divisionId) =>
            IsUnrestricted || DepotIds.Contains(depotId) || DivisionIds.Contains(divisionId);
    }
}
