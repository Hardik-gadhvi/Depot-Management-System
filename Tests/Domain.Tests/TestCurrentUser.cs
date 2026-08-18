using Application.Interfaces;
using Core.Authorization;
using Core.Common;

namespace Domain.Tests;

/// <summary>
/// A caller, for tests.
///
/// Row-level scoping is read from <see cref="ICurrentUserService"/> by the
/// services themselves rather than passed in from a controller, which is what
/// stops a new endpoint forgetting to apply it — and which means a test has to
/// say who is asking. Existing tests use <see cref="Unrestricted"/> and behave
/// exactly as they did before scoping existed.
/// </summary>
internal sealed class TestCurrentUser : ICurrentUserService
{
    private TestCurrentUser(Guid userId, AccessScope scope, IReadOnlyList<string> roles)
    {
        UserId = userId;
        Scope = scope;
        Roles = roles;
    }

    public Guid? UserId { get; }
    public string? Email => "tester@dms.local";
    public IReadOnlyList<string> Roles { get; }
    public bool IsAuthenticated => true;
    public AccessScope Scope { get; }

    public Guid GetRequiredUserId() => UserId!.Value;

    public bool IsInRole(string role) => Roles.Contains(role);

    /// <summary>An administrator: sees everything, which is the pre-scoping behaviour.</summary>
    public static TestCurrentUser Unrestricted(Guid userId) =>
        new(userId, AccessScope.Unrestricted, new[] { DmsRoles.Admin });

    public static TestCurrentUser AtDepot(Guid userId, Guid depotId) =>
        new(
            userId,
            AccessScope.From(new[] { DmsRoles.DepotManager }, Array.Empty<Guid>(), new[] { depotId }),
            new[] { DmsRoles.DepotManager });

    public static TestCurrentUser OverDivision(Guid userId, Guid divisionId) =>
        new(
            userId,
            AccessScope.From(new[] { DmsRoles.DivisionManager }, new[] { divisionId }, Array.Empty<Guid>()),
            new[] { DmsRoles.DivisionManager });

    /// <summary>Signed in, but granted nothing. Should see no rows at all.</summary>
    public static TestCurrentUser WithNoGrants(Guid userId) =>
        new(userId, AccessScope.Nothing, Array.Empty<string>());
}
