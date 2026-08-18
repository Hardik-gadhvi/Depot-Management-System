using Application.DTOs;
using Core.Entities;
using Core.Exceptions;
using FluentAssertions;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// Row-level scoping, end to end through a service.
///
/// The unit tests on <see cref="Core.Authorization.AccessScope"/> prove the rule;
/// these prove it is actually reaching the query. That distinction matters here
/// more than anywhere else in the codebase: a scope that is computed correctly
/// and then not applied looks exactly like one that works, right up until someone
/// reads another division's data.
/// </summary>
public class ScopedAccessTests : IDisposable
{
    private readonly OrganizationFixture _fixture = new();

    private readonly Guid _categoryId = Guid.NewGuid();
    private readonly Guid _partId = Guid.NewGuid();

    public ScopedAccessTests()
    {
        // Every caller below is the same person with a different scope.
        // RequestedByUserId is a real foreign key, so inventing an id would fail on
        // the write tests for a reason that has nothing to do with scoping.
        var now = DateTime.UtcNow;
        var context = _fixture.Context;

        context.PartCategories.Add(new PartCategory
        {
            Id = _categoryId, Name = "Category",
            CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

        context.Parts.Add(new Part
        {
            Id = _partId, PartCode = "PART", PartName = "Part", Unit = "NOS",
            CategoryId = _categoryId,
            CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

        // One stocked line at each of the three depots, so "which rows come back"
        // has a different answer for every scope under test.
        foreach (var depotId in new[] { _fixture.NorthDepotAId, _fixture.NorthDepotBId, _fixture.SouthDepotId })
        {
            context.StockLedgers.Add(new StockLedger
            {
                Id = Guid.NewGuid(),
                DepotId = depotId,
                PartId = _partId,
                AvailableQuantity = 10,
                CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
            });

            context.PurchaseRequests.Add(new PurchaseRequest
            {
                Id = Guid.NewGuid(),
                RequestNumber = $"PR-{depotId.ToString()[..8]}",
                DepotId = depotId,
                RequestedByUserId = _fixture.AdminUserId,
                Status = Core.Enums.PurchaseRequestStatus.Draft,
                CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
            });
        }

        context.SaveChanges();
    }

    private StockService StockFor(TestCurrentUser caller) =>
        new(
            _fixture.Context,
            new Repository<StockLedger>(_fixture.Context),
            new Repository<StockLedgerHistory>(_fixture.Context),
            caller);

    private ReportService ReportsFor(TestCurrentUser caller) =>
        new(_fixture.Context, caller);

    private PurchaseRequestService RequestsFor(TestCurrentUser caller) =>
        new(
            _fixture.Context,
            new Repository<PurchaseRequest>(_fixture.Context),
            caller,
            new DocumentNumberGenerator(_fixture.Context),
            NullLogger<PurchaseRequestService>.Instance);

    // ---- reads ------------------------------------------------------------

    [Fact]
    public async Task An_administrator_sees_every_depot()
    {
        var page = await StockFor(TestCurrentUser.Unrestricted(_fixture.AdminUserId))
            .SearchAsync(new StockQuery());

        page.TotalCount.Should().Be(3);
    }

    [Fact]
    public async Task A_depot_manager_sees_only_their_own_depot()
    {
        var page = await StockFor(TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .SearchAsync(new StockQuery());

        page.Items.Should().ContainSingle()
            .Which.DepotId.Should().Be(_fixture.NorthDepotAId);
    }

    [Fact]
    public async Task A_division_manager_sees_every_depot_in_their_division()
    {
        var page = await StockFor(
                TestCurrentUser.OverDivision(_fixture.AdminUserId, _fixture.NorthDivisionId))
            .SearchAsync(new StockQuery());

        page.TotalCount.Should().Be(2);
        page.Items.Select(x => x.DepotId).Should()
            .BeEquivalentTo(new[] { _fixture.NorthDepotAId, _fixture.NorthDepotBId });
    }

    [Fact]
    public async Task A_caller_with_no_grants_sees_nothing()
    {
        var page = await StockFor(TestCurrentUser.WithNoGrants(_fixture.AdminUserId))
            .SearchAsync(new StockQuery());

        page.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task A_filter_naming_another_depot_does_not_widen_the_scope()
    {
        // Asking for a depot outside the scope narrows to nothing rather than
        // overriding it — the filter and the scope are ANDed, not ORed.
        var page = await StockFor(TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .SearchAsync(new StockQuery { DepotId = _fixture.SouthDepotId });

        page.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task The_purchase_request_list_is_scoped_too()
    {
        var page = await RequestsFor(TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .SearchAsync(new PurchaseRequestQuery());

        page.Items.Should().ContainSingle()
            .Which.DepotId.Should().Be(_fixture.NorthDepotAId);
    }

    [Fact]
    public async Task A_request_outside_the_scope_cannot_be_fetched_by_id()
    {
        // The half-fix this guards against is scoping the list and leaving the
        // detail open, which turns a filter into a formality.
        var southernRequest = _fixture.Context.PurchaseRequests
            .Single(x => x.DepotId == _fixture.SouthDepotId).Id;

        var act = () => RequestsFor(TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .GetDetailAsync(southernRequest);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task An_export_is_scoped_like_the_list_it_mirrors()
    {
        var rows = await StockFor(TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .ListForExportAsync(new StockQuery());

        rows.Should().ContainSingle();
    }

    // ---- reports ----------------------------------------------------------

    [Fact]
    public async Task A_report_counts_only_what_the_caller_may_see()
    {
        // Reports were the last thing scoping reached, and the worst place to miss:
        // a leak here arrives as a number. A depot manager reading "3 stocked
        // lines" cannot tell that two of them belong to another division, and
        // nothing on the screen invites them to ask.
        var report = await ReportsFor(
                TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .GetStockSummaryAsync(new StockSummaryQuery());

        report.Totals.StockedLines.Should().Be(1);
        report.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task A_division_manager_sees_their_whole_division_in_a_report()
    {
        var report = await ReportsFor(
                TestCurrentUser.OverDivision(_fixture.AdminUserId, _fixture.NorthDivisionId))
            .GetStockSummaryAsync(new StockSummaryQuery());

        report.Totals.StockedLines.Should().Be(2);
    }

    [Fact]
    public async Task The_procurement_report_is_scoped_too()
    {
        var report = await ReportsFor(
                TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .GetProcurementSummaryAsync(new ProcurementSummaryQuery());

        report.Requests.Should().Be(1);
        report.ByDepot.Should().ContainSingle();
    }

    [Fact]
    public async Task An_administrator_still_sees_every_depot_in_a_report()
    {
        var report = await ReportsFor(TestCurrentUser.Unrestricted(_fixture.AdminUserId))
            .GetStockSummaryAsync(new StockSummaryQuery());

        report.Totals.StockedLines.Should().Be(3);
    }

    // ---- writes -----------------------------------------------------------

    [Fact]
    public async Task A_request_cannot_be_raised_for_a_depot_outside_the_scope()
    {
        // Reads are filtered by specification, but a write names its depot
        // outright — so it needs its own guard, not the same one.
        var act = () => RequestsFor(TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .CreateAsync(NewRequest(_fixture.SouthDepotId), _fixture.AdminUserId);

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task A_request_can_be_raised_for_a_depot_inside_the_scope()
    {
        var id = await RequestsFor(TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .CreateAsync(NewRequest(_fixture.NorthDepotAId), _fixture.AdminUserId);

        id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task A_division_manager_may_raise_for_any_depot_in_their_division()
    {
        var id = await RequestsFor(
                TestCurrentUser.OverDivision(_fixture.AdminUserId, _fixture.NorthDivisionId))
            .CreateAsync(NewRequest(_fixture.NorthDepotBId), _fixture.AdminUserId);

        id.Should().NotBeEmpty();
    }

    private CreatePurchaseRequestDto NewRequest(Guid depotId) => new()
    {
        DepotId = depotId,
        Items = new List<CreatePurchaseRequestItemDto>
        {
            new() { PartId = _partId, Quantity = 1 }
        }
    };

    public void Dispose() => _fixture.Dispose();
}
