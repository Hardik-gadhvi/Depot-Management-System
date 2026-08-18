using Application.Common;
using Application.DTOs;
using Core.Entities;
using FluentAssertions;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// What counts as "needs reordering".
///
/// The boundary cases are the whole value of the report: a part exactly at its
/// level, a part with no level set, and a part that has run out. Each one is a
/// decision someone will question, so each one is pinned.
/// </summary>
public class LowStockReportTests : IDisposable
{
    private readonly StockFixture _fixture = new();
    private readonly StockService _service;

    public LowStockReportTests()
    {
        _service = new StockService(
            _fixture.Context,
            new Repository<StockLedger>(_fixture.Context),
            new Repository<StockLedgerHistory>(_fixture.Context),
            TestCurrentUser.Unrestricted(_fixture.UserId));
    }

    private void Stock(Guid partId, decimal available, decimal reorderLevel)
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

    private Task<PagedResponse<StockBalanceDto>> LowStock() =>
        _service.SearchAsync(new StockQuery { Status = StockStatusFilter.BelowReorder });

    [Fact]
    public async Task A_part_below_its_reorder_level_is_reported()
    {
        Stock(_fixture.PartAId, available: 4, reorderLevel: 10);

        var page = await LowStock();

        page.Items.Should().ContainSingle().Which.PartId.Should().Be(_fixture.PartAId);
    }

    [Fact]
    public async Task A_part_exactly_at_its_reorder_level_is_reported()
    {
        // The reorder level is the point at which you reorder, not the point below
        // which you do — otherwise the level is never actually acted on.
        Stock(_fixture.PartAId, available: 10, reorderLevel: 10);

        (await LowStock()).TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task A_part_above_its_reorder_level_is_not_reported()
    {
        Stock(_fixture.PartAId, available: 11, reorderLevel: 10);

        (await LowStock()).TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task A_part_with_no_reorder_level_is_never_reported()
    {
        // Zero means "not tracked". Reading it as a threshold would put every part
        // in the system on the buying list the moment it hit zero.
        Stock(_fixture.PartAId, available: 0, reorderLevel: 0);

        (await LowStock()).TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task A_tracked_part_that_has_run_out_is_reported()
    {
        // Wider than the dashboard's low-stock tile, which counts only the band
        // above zero because it sits beside a separate Zero tile. A buyer working
        // from this list needs the out-of-stock lines most of all.
        Stock(_fixture.PartAId, available: 0, reorderLevel: 5);

        (await LowStock()).TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task The_report_carries_the_reorder_level_so_the_shortfall_can_be_shown()
    {
        Stock(_fixture.PartAId, available: 4, reorderLevel: 10);

        var row = (await LowStock()).Items.Single();

        row.AvailableQuantity.Should().Be(4);
        row.ReorderLevel.Should().Be(10);
    }

    [Fact(Skip = "SQLite cannot ORDER BY a decimal expression; verify against PostgreSQL.")]
    public async Task Sorting_by_shortfall_puts_the_most_urgent_first()
    {
        // Same family as "SQLite cannot SUM decimals": the translation is fine and
        // PostgreSQL runs it, but the SQLite provider refuses decimal ORDER BY
        // outright. Note that the pre-existing sort-by-quantity on the stock
        // overview has exactly the same property and no test at all.
        Stock(_fixture.PartAId, available: 8, reorderLevel: 10);  // short by 2
        Stock(_fixture.PartBId, available: 1, reorderLevel: 10);  // short by 9

        var page = await _service.SearchAsync(new StockQuery
        {
            Status = StockStatusFilter.BelowReorder,
            SortBy = "shortfall",
            SortDescending = true
        });

        page.Items.Select(x => x.PartId).Should()
            .ContainInOrder(_fixture.PartBId, _fixture.PartAId);
    }

    [Fact]
    public async Task An_export_returns_every_matching_row_rather_than_a_page()
    {
        Stock(_fixture.PartAId, available: 1, reorderLevel: 10);
        Stock(_fixture.PartBId, available: 2, reorderLevel: 10);

        var rows = await _service.ListForExportAsync(new StockQuery
        {
            Status = StockStatusFilter.BelowReorder,
            PageSize = 1
        });

        // The page size is deliberately ignored — a report that stops at the end
        // of page one is not a report.
        rows.Should().HaveCount(2);
    }

    public void Dispose() => _fixture.Dispose();
}
