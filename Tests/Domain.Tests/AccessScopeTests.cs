using Core.Authorization;
using Core.Common;
using FluentAssertions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// What a set of grants amounts to.
///
/// Small enough to look obvious, which is exactly why it is pinned: every one of
/// these is a rule that decides whether somebody sees another depot's data.
/// </summary>
public class AccessScopeTests
{
    private static readonly Guid Division = Guid.NewGuid();
    private static readonly Guid Depot = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();

    [Fact]
    public void An_administrator_is_unrestricted_whatever_else_they_hold()
    {
        var scope = AccessScope.From(
            new[] { DmsRoles.DepotManager, DmsRoles.Admin }, new[] { Division }, new[] { Depot });

        scope.IsUnrestricted.Should().BeTrue();
        scope.Allows(Elsewhere, Elsewhere).Should().BeTrue();
    }

    [Fact]
    public void A_depot_grant_allows_that_depot_and_no_other()
    {
        var scope = AccessScope.From(
            new[] { DmsRoles.DepotManager }, Array.Empty<Guid>(), new[] { Depot });

        scope.Allows(Depot, Division).Should().BeTrue();
        scope.Allows(Elsewhere, Division).Should().BeFalse();
    }

    [Fact]
    public void A_division_grant_allows_every_depot_inside_it()
    {
        var scope = AccessScope.From(
            new[] { DmsRoles.DivisionManager }, new[] { Division }, Array.Empty<Guid>());

        scope.Allows(Depot, Division).Should().BeTrue();
        scope.Allows(Elsewhere, Division).Should().BeTrue();
        scope.Allows(Depot, Elsewhere).Should().BeFalse();
    }

    [Fact]
    public void No_grants_means_no_access_rather_than_all_access()
    {
        // The direction of this failure is the whole point. A scope that ended up
        // empty by accident must hide rows, not expose them.
        var scope = AccessScope.From(Array.Empty<string>(), Array.Empty<Guid>(), Array.Empty<Guid>());

        scope.IsUnrestricted.Should().BeFalse();
        scope.Allows(Depot, Division).Should().BeFalse();
    }

    [Fact]
    public void Repeated_grants_collapse()
    {
        var scope = AccessScope.From(
            new[] { DmsRoles.DepotManager }, Array.Empty<Guid>(), new[] { Depot, Depot });

        scope.DepotIds.Should().ContainSingle();
    }
}
