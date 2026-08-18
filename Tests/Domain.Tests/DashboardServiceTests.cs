using Core.Entities;
using Core.Enums;
using FluentAssertions;
using Infrastructure.Services;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// The dashboard.
///
/// It had no tests at all, which is how it kept eleven separate COUNT queries and
/// no scoping for as long as it did. These exist first to prove the conditional
/// aggregation translates — a GROUP BY that EF cannot turn into SQL fails at
/// runtime, not at build, and the dashboard is the first screen anybody opens —
/// and second to prove the figures belong to the person reading them.
/// </summary>
public class DashboardServiceTests : IDisposable
{
    private readonly OrganizationFixture _fixture = new();
    private readonly Guid _categoryId = Guid.NewGuid();
    private readonly Guid _partId = Guid.NewGuid();

    public DashboardServiceTests()
    {
        var now = DateTime.UtcNow;

        _fixture.Context.PartCategories.Add(new PartCategory
        {
            Id = _categoryId, Name = "Category",
            CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

        _fixture.Context.Parts.Add(new Part
        {
            Id = _partId, PartCode = "PART", PartName = "Part", Unit = "NOS",
            ReorderLevel = 10, CategoryId = _categoryId,
            CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

        _fixture.Context.SaveChanges();
    }

    private DashboardService ServiceFor(TestCurrentUser caller) =>
        new(_fixture.Context, caller);

    private DashboardService Admin =>
        ServiceFor(TestCurrentUser.Unrestricted(_fixture.AdminUserId));

    private void Request(PurchaseRequestStatus status, Guid depotId)
    {
        var id = Guid.NewGuid();

        _fixture.Context.PurchaseRequests.Add(new PurchaseRequest
        {
            Id = id,
            RequestNumber = $"PR-{id.ToString()[..8]}",
            DepotId = depotId,
            RequestedByUserId = _fixture.AdminUserId,
            Status = status,
            CreatedAt = DateTime.UtcNow, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

        _fixture.Context.SaveChanges();
    }

    private void Stock(Guid depotId, decimal available)
    {
        _fixture.Context.StockLedgers.Add(new StockLedger
        {
            Id = Guid.NewGuid(),
            DepotId = depotId,
            PartId = _partId,
            AvailableQuantity = available,
            CreatedAt = DateTime.UtcNow, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

        _fixture.Context.SaveChanges();
    }

    // ---- the aggregation translates ---------------------------------------

    [Fact]
    public async Task An_empty_system_produces_zeroes_rather_than_failing()
    {
        // The conditional aggregation is a GroupBy over a constant, and an empty
        // table produces no group at all — so this is the case that would come
        // back null and throw if the fallback were missing.
        var summary = await Admin.GetSummaryAsync();

        summary.Procurement.Draft.Should().Be(0);
        summary.Inventory.StockedLines.Should().Be(0);
        summary.StockAlerts.Should().BeEmpty();
    }

    [Fact]
    public async Task Requests_are_counted_against_each_status_in_one_pass()
    {
        Request(PurchaseRequestStatus.Draft, _fixture.NorthDepotAId);
        Request(PurchaseRequestStatus.Draft, _fixture.NorthDepotAId);
        Request(PurchaseRequestStatus.Submitted, _fixture.NorthDepotAId);
        Request(PurchaseRequestStatus.Approved, _fixture.NorthDepotAId);

        var summary = await Admin.GetSummaryAsync();

        summary.Procurement.Draft.Should().Be(2);
        summary.Procurement.AwaitingApproval.Should().Be(1);
        summary.Procurement.Approved.Should().Be(1);

        // Approved with no order against it — the correlated subquery inside the
        // aggregate, which is the part most likely to defeat the translator.
        summary.Procurement.ReadyToOrder.Should().Be(1);
    }

    [Fact]
    public async Task Stock_bands_are_counted_in_one_pass_and_do_not_overlap()
    {
        Stock(_fixture.NorthDepotAId, available: 4);   // low, above zero
        Stock(_fixture.NorthDepotBId, available: 0);   // zero
        Stock(_fixture.SouthDepotId, available: -2);   // negative

        var inventory = (await Admin.GetSummaryAsync()).Inventory;

        inventory.StockedLines.Should().Be(3);

        // The dashboard's low-stock band deliberately excludes zero and negative,
        // because it shows those as their own figures beside it. The low-stock
        // *report* merges them; these two are allowed to differ and the difference
        // is the reason both exist.
        inventory.LowStock.Should().Be(1);
        inventory.ZeroStock.Should().Be(1);
        inventory.NegativeStock.Should().Be(1);
    }

    // ---- scoping ----------------------------------------------------------

    [Fact]
    public async Task The_figures_are_scoped_to_the_caller()
    {
        Request(PurchaseRequestStatus.Draft, _fixture.NorthDepotAId);
        Request(PurchaseRequestStatus.Draft, _fixture.SouthDepotId);
        Stock(_fixture.NorthDepotAId, available: 1);
        Stock(_fixture.SouthDepotId, available: 1);

        var northern = await ServiceFor(
                TestCurrentUser.AtDepot(_fixture.SecondUserId, _fixture.NorthDepotAId))
            .GetSummaryAsync();

        northern.Procurement.Draft.Should().Be(1);
        northern.Inventory.StockedLines.Should().Be(1);
    }

    [Fact]
    public async Task The_alert_list_does_not_name_another_divisions_depots()
    {
        Stock(_fixture.SouthDepotId, available: -5);
        Stock(_fixture.NorthDepotAId, available: 1);

        var northern = await ServiceFor(
                TestCurrentUser.AtDepot(_fixture.SecondUserId, _fixture.NorthDepotAId))
            .GetSummaryAsync();

        // The southern line is the worse anomaly and would sort to the top, so it
        // is exactly what a missing scope would surface first.
        northern.StockAlerts.Should().ContainSingle()
            .Which.DepotId.Should().Be(_fixture.NorthDepotAId);
    }

    [Fact]
    public async Task The_recent_requests_list_is_scoped_too()
    {
        Request(PurchaseRequestStatus.Draft, _fixture.SouthDepotId);

        var northern = await ServiceFor(
                TestCurrentUser.AtDepot(_fixture.SecondUserId, _fixture.NorthDepotAId))
            .GetSummaryAsync();

        northern.RecentRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task The_parts_catalogue_size_is_not_scoped()
    {
        // Deliberate: it is the size of shared master data, not a measure of
        // anybody's stock.
        var northern = await ServiceFor(
                TestCurrentUser.AtDepot(_fixture.SecondUserId, _fixture.NorthDepotAId))
            .GetSummaryAsync();

        northern.Inventory.TotalParts.Should().Be(1);
    }

    public void Dispose() => _fixture.Dispose();
}
