using Core.Common;
using Core.Exceptions;

namespace Core.Authorization
{
    /// <summary>The breadth of authority a role carries, and therefore what it must be scoped to.</summary>
    public enum RoleScope
    {
        /// <summary>Authority over the whole organisation. Scoping it would be a lie.</summary>
        Global = 0,

        /// <summary>Authority over one division.</summary>
        Division = 1,

        /// <summary>Authority over one depot.</summary>
        Depot = 2
    }

    /// <summary>
    /// Which organisational scope each built-in role requires.
    ///
    /// Lives in the domain for the same reason the purchase-request state machine
    /// does: it is a business rule, not persistence or transport. It is the single
    /// authority on whether a mapping row makes sense, so a role can never be
    /// granted at a level it cannot act at.
    ///
    ///     Admin            no division, no depot   — authority is organisation-wide
    ///     DivisionManager  a division, no depot    — approves for one division
    ///     DepotManager     a depot                 — raises and issues at one depot
    ///
    /// Roles are data, so an installation may add its own. The system has no
    /// opinion about those, and <see cref="ScopeOf"/> returns null for them —
    /// they may be granted at any scope.
    /// </summary>
    public static class RoleScopeRules
    {
        public static RoleScope? ScopeOf(string roleName) => roleName switch
        {
            DmsRoles.Admin => RoleScope.Global,
            DmsRoles.DivisionManager => RoleScope.Division,
            DmsRoles.DepotManager => RoleScope.Depot,
            _ => null
        };

        /// <summary>
        /// Checks the shape of an assignment — which ids must be present and which
        /// must be absent. Whether those ids exist, and whether the depot really
        /// belongs to the division, is a database question and is checked by the
        /// service.
        /// </summary>
        public static void EnsureAssignmentIsValid(string roleName, Guid? divisionId, Guid? depotId)
        {
            switch (ScopeOf(roleName))
            {
                case RoleScope.Global when divisionId.HasValue || depotId.HasValue:
                    throw new BusinessRuleException(
                        $"The {roleName} role cannot be limited to a division or depot.",
                        new[] { $"{roleName} carries organisation-wide authority; leave both empty." });

                case RoleScope.Division when !divisionId.HasValue:
                    throw new BusinessRuleException(
                        $"The {roleName} role must be granted for a division.",
                        new[] { "Choose the division this user manages." });

                case RoleScope.Division when depotId.HasValue:
                    throw new BusinessRuleException(
                        $"The {roleName} role cannot be limited to a single depot.",
                        new[] { "A division manager acts across every depot in the division." });

                case RoleScope.Depot when !depotId.HasValue:
                    throw new BusinessRuleException(
                        $"The {roleName} role must be granted for a depot.",
                        new[] { "Choose the depot this user works at." });
            }
        }
    }
}
