using Application.DTOs;
using Core.Entities;
using Core.Enums;
using FluentAssertions;
using Infrastructure.Services;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// The aggregate reports.
///
/// These exist as much to prove the GROUP BY translates as to prove the numbers:
/// a grouped count that EF cannot translate fails at runtime, not at build, and a
/// report is exactly the kind of screen nobody opens until a demo.
/// </summary>
public class ReportServiceTests : IDisposable
{
    private readonly StockFixture _fixture = new();
    private readonly ReportService _service;

    public ReportServiceTests()
    {
        _service = new ReportService(
            _fixture.Context, TestCurrentUser.Unrestricted(_fixture.UserId));
    }

    private void Stock(Guid partId, decimal available, decimal reorderLevel = 0)
    {
        var part = _fixture.Context.Parts.Single(x => x.Id == partId);
        part.ReorderLevel = reorderLevel;

        _fixture.Context.StockLedgers.Add(new StockLedger
        {
            Id = Guid.NewGuid(),
            DepotId = _fixture.DepotId,
            PartId = partId,
            AvailableQuantity = available,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _fixture.UserId,
            IsActive = true
        });

        _fixture.Context.SaveChanges();
    }

    // ---- stock summary ----------------------------------------------------

    [Fact]
    public async Task Stock_is_counted_by_depot()
    {
        Stock(_fixture.PartAId, available: 5, reorderLevel: 10);
        Stock(_fixture.PartBId, available: 50);

        var report = await _service.GetStockSummaryAsync(new StockSummaryQuery());

        var row = report.Rows.Should().ContainSingle().Subject;

        row.GroupName.Should().Be("Depot");
        row.StockedLines.Should().Be(2);
        row.InStock.Should().Be(2);
        row.BelowReorder.Should().Be(1);
    }

    [Fact]
    public async Task Stock_can_be_counted_by_category_instead()
    {
        // Both fixture parts share one category, so the two depot lines collapse
        // into a single category row — which is the point of the second lens.
        Stock(_fixture.PartAId, available: 5);
        Stock(_fixture.PartBId, available: 5);

        var report = await _service.GetStockSummaryAsync(
            new StockSummaryQuery { GroupBy = StockGrouping.Category });

        report.Rows.Should().ContainSingle().Which.StockedLines.Should().Be(2);
        report.GroupBy.Should().Be(StockGrouping.Category);
    }

    [Fact]
    public async Task Zero_and_negative_lines_are_counted_apart_from_in_stock()
    {
        Stock(_fixture.PartAId, available: 0);
        Stock(_fixture.PartBId, available: -3);

        var totals = (await _service.GetStockSummaryAsync(new StockSummaryQuery())).Totals;

        totals.StockedLines.Should().Be(2);
        totals.InStock.Should().Be(0);
        totals.ZeroStock.Should().Be(1);
        totals.NegativeStock.Should().Be(1);
    }

    [Fact]
    public async Task A_part_with_no_reorder_level_is_never_counted_as_below_it()
    {
        Stock(_fixture.PartAId, available: 0, reorderLevel: 0);

        (await _service.GetStockSummaryAsync(new StockSummaryQuery()))
            .Totals.BelowReorder.Should().Be(0);
    }

    [Fact]
    public async Task The_totals_respect_the_filter_they_were_taken_under()
    {
        Stock(_fixture.PartAId, available: 5);

        var elsewhere = await _service.GetStockSummaryAsync(
            new StockSummaryQuery { DepotId = Guid.NewGuid() });

        elsewhere.Rows.Should().BeEmpty();
        elsewhere.Totals.StockedLines.Should().Be(0);
    }

    // ---- procurement ------------------------------------------------------

    [Fact]
    public async Task Every_request_status_appears_even_with_no_requests_in_it()
    {
        var report = await _service.GetProcurementSummaryAsync(new ProcurementSummaryQuery());

        // A missing row reads as "none" only to someone who already knew the row
        // could be missing.
        report.RequestsByStatus.Should().HaveCount(5);
        report.RequestsByStatus.Select(x => x.StatusName).Should()
            .ContainInOrder("Draft", "Submitted", "Approved", "Rejected", "Cancelled");
    }

    [Fact]
    public async Task Requests_are_counted_against_their_status()
    {
        // The fixture seeds one approved request.
        var report = await _service.GetProcurementSummaryAsync(new ProcurementSummaryQuery());

        report.Requests.Should().Be(1);
        report.RequestsByStatus
            .Single(x => x.StatusId == (int)PurchaseRequestStatus.Approved)
            .Count.Should().Be(1);
    }

    [Fact]
    public async Task Orders_and_receipts_are_counted_per_depot()
    {
        var report = await _service.GetProcurementSummaryAsync(new ProcurementSummaryQuery());

        var depot = report.ByDepot.Should().ContainSingle().Subject;

        depot.DepotName.Should().Be("Depot");
        depot.Requests.Should().Be(1);
        depot.Orders.Should().Be(1);
    }

    [Fact]
    public async Task A_period_that_excludes_everything_reports_zero_rather_than_failing()
    {
        var report = await _service.GetProcurementSummaryAsync(new ProcurementSummaryQuery
        {
            FromDate = new DateTime(2000, 1, 1),
            ToDate = new DateTime(2000, 12, 31)
        });

        report.Requests.Should().Be(0);
        report.Orders.Should().Be(0);
        report.Receipts.Should().Be(0);
        report.ByDepot.Should().BeEmpty();

        // An empty SUM is null in SQL, not zero. Reporting null as a blank rather
        // than 0.00 is the classic way a report ends up saying nothing at all.
        report.OrderValue.Should().Be(0m);
    }

    [Fact]
    public async Task A_depot_filter_applies_to_all_three_document_types()
    {
        var report = await _service.GetProcurementSummaryAsync(
            new ProcurementSummaryQuery { DepotId = Guid.NewGuid() });

        report.Requests.Should().Be(0);
        report.Orders.Should().Be(0);
        report.Receipts.Should().Be(0);
    }

    public void Dispose() => _fixture.Dispose();
}
