using Application.DTOs;
using Core.Entities;
using Core.Exceptions;
using FluentAssertions;
using Infrastructure.Data;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// The stock-posting rules, exercised against a real relational database.
/// These are the tests the brief singles out: GRN processing, stock update,
/// stock history, and invalid stock operations.
/// </summary>
public class GoodsReceiptServiceTests : IDisposable
{
    private readonly StockFixture _fixture = new();
    private readonly GoodsReceiptService _service;

    public GoodsReceiptServiceTests()
    {
        _service = new GoodsReceiptService(
            _fixture.Context,
            new UnitOfWork(_fixture.Context),
            new Repository<GoodsReceiptNote>(_fixture.Context),
            TestCurrentUser.Unrestricted(_fixture.UserId),
            new DocumentNumberGenerator(_fixture.Context),
            NullLogger<GoodsReceiptService>.Instance);
    }

    private CreateGRNDto Receipt(decimal quantity, string? key = null) => new()
    {
        PurchaseOrderId = _fixture.PurchaseOrderId,
        DepotId = _fixture.DepotId,
        IdempotencyKey = key,
        Items = new List<CreateGRNItemDto>
        {
            new() { PartId = _fixture.PartAId, ReceivedQuantity = quantity }
        }
    };

    [Fact]
    public async Task Receiving_goods_increases_the_balance()
    {
        await _service.CreateAsync(Receipt(4), _fixture.UserId);

        _fixture.BalanceOf(_fixture.PartAId).Should().Be(4);
    }

    [Fact]
    public async Task Receiving_goods_writes_an_audit_row_carrying_the_new_balance()
    {
        await _service.CreateAsync(Receipt(4), _fixture.UserId);
        await _service.CreateAsync(Receipt(3), _fixture.UserId);

        var history = _fixture.Context.StockLedgerHistories
            .Where(x => x.PartId == _fixture.PartAId)
            .OrderBy(x => x.ActionDate).ThenBy(x => x.Id)
            .ToList();

        history.Should().HaveCount(2);
        history.Select(x => x.QuantityChanged).Should().Equal(4, 3);

        // The running balance is what makes the ledger verifiable by replay.
        history.Last().BalanceAfter.Should().Be(7);
        history.Sum(x => x.QuantityChanged).Should().Be(_fixture.BalanceOf(_fixture.PartAId));
    }

    [Fact]
    public async Task Replaying_the_same_idempotency_key_does_not_post_twice()
    {
        var first = await _service.CreateAsync(Receipt(4, "retry-key"), _fixture.UserId);
        var second = await _service.CreateAsync(Receipt(4, "retry-key"), _fixture.UserId);

        second.Should().Be(first, "a replay must return the original receipt");
        _fixture.BalanceOf(_fixture.PartAId).Should().Be(4, "stock must move exactly once");

        _fixture.Context.GoodsReceiptNotes.Count().Should().Be(1);
    }

    [Fact]
    public async Task Receiving_more_than_was_ordered_is_refused()
    {
        // 10 were ordered.
        var act = async () => await _service.CreateAsync(Receipt(11), _fixture.UserId);

        await act.Should().ThrowAsync<BusinessRuleException>()
            .Where(e => e.Errors.Any(m => m.Contains("ordered 10")));
    }

    [Fact]
    public async Task Cumulative_receipts_cannot_exceed_the_order()
    {
        await _service.CreateAsync(Receipt(6), _fixture.UserId);

        // This is what stops a duplicate submission without an idempotency key:
        // the running total goes past the ordered quantity.
        var act = async () => await _service.CreateAsync(Receipt(6), _fixture.UserId);

        await act.Should().ThrowAsync<BusinessRuleException>();
        _fixture.BalanceOf(_fixture.PartAId).Should().Be(6, "the refused receipt must not post");
    }

    [Fact]
    public async Task Receiving_a_part_that_is_not_on_the_order_is_refused()
    {
        var dto = Receipt(1);
        dto.Items = new List<CreateGRNItemDto>
        {
            new() { PartId = _fixture.PartBId, ReceivedQuantity = 1 }
        };

        var act = async () => await _service.CreateAsync(dto, _fixture.UserId);

        await act.Should().ThrowAsync<BusinessRuleException>()
            .Where(e => e.Message.Contains("not on this purchase order"));
    }

    [Fact]
    public async Task An_unknown_purchase_order_is_a_not_found()
    {
        var dto = Receipt(1);
        dto.PurchaseOrderId = Guid.NewGuid();

        await FluentActions.Awaiting(() => _service.CreateAsync(dto, _fixture.UserId))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task A_refused_receipt_leaves_no_partial_write()
    {
        // The second line breaks the rules; the first must not survive it.
        var dto = Receipt(1);
        dto.Items = new List<CreateGRNItemDto>
        {
            new() { PartId = _fixture.PartAId, ReceivedQuantity = 5 },
            new() { PartId = _fixture.PartBId, ReceivedQuantity = 5 }
        };

        await FluentActions.Awaiting(() => _service.CreateAsync(dto, _fixture.UserId))
            .Should().ThrowAsync<BusinessRuleException>();

        _fixture.BalanceOf(_fixture.PartAId).Should().Be(0);
        _fixture.Context.GoodsReceiptNotes.Count().Should().Be(0);
        _fixture.Context.StockLedgerHistories.Count().Should().Be(0);
    }

    public void Dispose() => _fixture.Dispose();
}
