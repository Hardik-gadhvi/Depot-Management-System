using Application.DTOs;
using Core.Enums;
using Core.Entities;
using Core.Exceptions;
using FluentAssertions;
using Infrastructure.Data;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Domain.Tests;

public class StockIssueServiceTests : IDisposable
{
    private readonly StockFixture _fixture = new();
    private readonly StockIssueService _service;
    private readonly GoodsReceiptService _receipts;

    public StockIssueServiceTests()
    {
        _service = new StockIssueService(
            _fixture.Context,
            new UnitOfWork(_fixture.Context),
            TestCurrentUser.Unrestricted(_fixture.UserId),
            NullLogger<StockIssueService>.Instance);

        _receipts = new GoodsReceiptService(
            _fixture.Context,
            new UnitOfWork(_fixture.Context),
            new Repository<GoodsReceiptNote>(_fixture.Context),
            TestCurrentUser.Unrestricted(_fixture.UserId),
            new DocumentNumberGenerator(_fixture.Context),
            NullLogger<GoodsReceiptService>.Instance);
    }

    private async Task StockUp(decimal quantity) =>
        await _receipts.CreateAsync(new CreateGRNDto
        {
            PurchaseOrderId = _fixture.PurchaseOrderId,
            DepotId = _fixture.DepotId,
            Items = new List<CreateGRNItemDto>
            {
                new() { PartId = _fixture.PartAId, ReceivedQuantity = quantity }
            }
        }, _fixture.UserId);

    private CreateStockIssueDto Issue(decimal quantity) => new()
    {
        DepotId = _fixture.DepotId,
        Reason = "Workshop",
        Items = new List<CreateStockIssueItemDto>
        {
            new() { PartId = _fixture.PartAId, Quantity = quantity }
        }
    };

    [Fact]
    public async Task Issuing_stock_reduces_the_balance()
    {
        await StockUp(10);

        await _service.IssueAsync(Issue(4), _fixture.UserId);

        _fixture.BalanceOf(_fixture.PartAId).Should().Be(6);
    }

    [Fact]
    public async Task Issuing_records_a_negative_movement_with_its_reason()
    {
        await StockUp(10);
        await _service.IssueAsync(Issue(4), _fixture.UserId);

        var issue = _fixture.Context.StockLedgerHistories
            .Single(x => x.TransactionType == nameof(TransactionType.ISSUE));

        issue.QuantityChanged.Should().Be(-4);
        issue.BalanceAfter.Should().Be(6);

        // The reason lives in its own column. It used to be concatenated into the
        // transaction type ("ISSUE - Workshop"), which made the type unqueryable.
        issue.Reason.Should().Be("Workshop");
        issue.TransactionType.Should().Be("ISSUE");
    }

    [Fact]
    public async Task Issuing_more_than_is_held_is_refused()
    {
        await StockUp(3);

        var act = async () => await _service.IssueAsync(Issue(4), _fixture.UserId);

        await act.Should().ThrowAsync<BusinessRuleException>()
            .Where(e => e.Message.Contains("Insufficient stock"));
    }

    [Fact]
    public async Task Issuing_a_part_the_depot_does_not_stock_is_refused()
    {
        var dto = Issue(1);
        dto.Items = new List<CreateStockIssueItemDto>
        {
            new() { PartId = _fixture.PartBId, Quantity = 1 }
        };

        await FluentActions.Awaiting(() => _service.IssueAsync(dto, _fixture.UserId))
            .Should().ThrowAsync<BusinessRuleException>()
            .Where(e => e.Message.Contains("not stocked"));
    }

    [Fact]
    public async Task Stock_can_be_taken_to_exactly_zero()
    {
        await StockUp(5);

        await _service.IssueAsync(Issue(5), _fixture.UserId);

        _fixture.BalanceOf(_fixture.PartAId).Should().Be(0);
    }

    [Fact]
    public async Task A_refused_line_rolls_back_the_whole_issue()
    {
        await StockUp(10);

        // First line is fine, second exceeds what is held.
        var dto = Issue(1);
        dto.Items = new List<CreateStockIssueItemDto>
        {
            new() { PartId = _fixture.PartAId, Quantity = 2 },
            new() { PartId = _fixture.PartBId, Quantity = 1 }
        };

        await FluentActions.Awaiting(() => _service.IssueAsync(dto, _fixture.UserId))
            .Should().ThrowAsync<BusinessRuleException>();

        _fixture.BalanceOf(_fixture.PartAId).Should().Be(10, "no line may survive a failed issue");

        _fixture.Context.StockLedgerHistories
            .Count(x => x.TransactionType == nameof(TransactionType.ISSUE))
            .Should().Be(0);
    }

    public void Dispose() => _fixture.Dispose();
}
