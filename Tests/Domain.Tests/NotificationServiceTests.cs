using Application.DTOs;
using Core.Entities;
using Core.Enums;
using FluentAssertions;
using Infrastructure.Services;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// The attention list behind the bell.
///
/// Every item here is a claim that something needs doing, so the tests are
/// mostly about the opposite: that nothing is claimed when there is nothing to
/// do, and that the claim belongs to the person being shown it.
/// </summary>
public class NotificationServiceTests : IDisposable
{
    private readonly OrganizationFixture _fixture = new();
    private readonly Guid _categoryId = Guid.NewGuid();
    private readonly Guid _partId = Guid.NewGuid();

    public NotificationServiceTests()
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

    private NotificationService ServiceFor(TestCurrentUser caller) =>
        new(_fixture.Context, caller);

    private NotificationService Admin =>
        ServiceFor(TestCurrentUser.Unrestricted(_fixture.AdminUserId));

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

    private Guid Request(PurchaseRequestStatus status, Guid raisedBy, Guid? depotId = null)
    {
        var id = Guid.NewGuid();

        _fixture.Context.PurchaseRequests.Add(new PurchaseRequest
        {
            Id = id,
            RequestNumber = $"PR-{id.ToString()[..8]}",
            DepotId = depotId ?? _fixture.NorthDepotAId,
            RequestedByUserId = raisedBy,
            Status = status,
            CreatedAt = DateTime.UtcNow, CreatedBy = raisedBy, IsActive = true
        });

        _fixture.Context.SaveChanges();

        return id;
    }

    private static int CountOf(NotificationsDto feed, NotificationKind kind) =>
        feed.Items.SingleOrDefault(x => x.Kind == kind)?.Count ?? 0;

    // ---- nothing to report ------------------------------------------------

    [Fact]
    public async Task An_empty_system_reports_nothing_rather_than_a_list_of_zeroes()
    {
        var feed = await Admin.GetAsync();

        // A bell listing five things that all say "0" has told the user nothing
        // and trained them to stop looking.
        feed.Items.Should().BeEmpty();
        feed.Total.Should().Be(0);
    }

    // ---- approvals --------------------------------------------------------

    [Fact]
    public async Task A_submitted_request_awaits_an_approver()
    {
        Request(PurchaseRequestStatus.Submitted, raisedBy: _fixture.AdminUserId);

        // Approving as somebody other than the raiser, which is the only way the
        // item can appear at all.
        var feed = await ServiceFor(
                TestCurrentUser.OverDivision(_fixture.SecondUserId, _fixture.NorthDivisionId))
            .GetAsync();

        CountOf(feed, NotificationKind.AwaitingYourApproval).Should().Be(1);
    }

    [Fact]
    public async Task Your_own_request_does_not_await_your_approval()
    {
        var approver = _fixture.AdminUserId;
        Request(PurchaseRequestStatus.Submitted, raisedBy: approver);

        // Separation of duties again: counting it would send the approver to a
        // queue where the only button is disabled.
        var feed = await ServiceFor(TestCurrentUser.Unrestricted(approver)).GetAsync();

        CountOf(feed, NotificationKind.AwaitingYourApproval).Should().Be(0);
    }

    [Fact]
    public async Task Someone_who_cannot_approve_is_not_shown_an_approval_queue()
    {
        Request(PurchaseRequestStatus.Submitted, raisedBy: _fixture.AdminUserId);

        var feed = await ServiceFor(
                TestCurrentUser.AtDepot(_fixture.SecondUserId, _fixture.NorthDepotAId))
            .GetAsync();

        CountOf(feed, NotificationKind.AwaitingYourApproval).Should().Be(0);
    }

    [Fact]
    public async Task An_approved_request_with_no_order_is_the_buyers_queue()
    {
        Request(PurchaseRequestStatus.Approved, raisedBy: _fixture.AdminUserId);

        // The step most easily forgotten, because approval feels like the end.
        CountOf(await Admin.GetAsync(), NotificationKind.ReadyToOrder).Should().Be(1);
    }

    [Fact]
    public async Task An_approved_request_that_was_ordered_drops_off_the_queue()
    {
        var requestId = Request(PurchaseRequestStatus.Approved, raisedBy: _fixture.AdminUserId);

        _fixture.Context.PurchaseOrders.Add(new PurchaseOrder
        {
            Id = Guid.NewGuid(),
            OrderNumber = "PO-000001",
            PurchaseRequestId = requestId,
            SubTotal = 100, GstAmount = 18, TotalAmount = 118,
            CreatedAt = DateTime.UtcNow, CreatedBy = _fixture.AdminUserId, IsActive = true
        });
        _fixture.Context.SaveChanges();

        CountOf(await Admin.GetAsync(), NotificationKind.ReadyToOrder).Should().Be(0);
    }

    // ---- stock ------------------------------------------------------------

    [Fact]
    public async Task Stock_at_or_below_its_reorder_level_is_reported()
    {
        Stock(_fixture.NorthDepotAId, available: 4);

        CountOf(await Admin.GetAsync(), NotificationKind.LowStock).Should().Be(1);
    }

    [Fact]
    public async Task A_negative_balance_is_raised_as_an_alert_rather_than_a_warning()
    {
        Stock(_fixture.NorthDepotAId, available: -2);

        var item = (await Admin.GetAsync()).Items
            .Single(x => x.Kind == NotificationKind.NegativeStock);

        // Not a business situation to manage — evidence that something posted
        // twice or out of order.
        item.Severity.Should().Be(NotificationSeverity.Alert);
    }

    // ---- scoping ----------------------------------------------------------

    [Fact]
    public async Task The_counts_are_scoped_to_the_caller()
    {
        Stock(_fixture.NorthDepotAId, available: 1);
        Stock(_fixture.SouthDepotId, available: 1);

        var northern = await ServiceFor(
                TestCurrentUser.AtDepot(_fixture.SecondUserId, _fixture.NorthDepotAId))
            .GetAsync();

        // A badge counting another division's work is worse than no badge: it
        // sends someone to a screen that will not show them what it promised.
        CountOf(northern, NotificationKind.LowStock).Should().Be(1);
        CountOf(await Admin.GetAsync(), NotificationKind.LowStock).Should().Be(2);
    }

    [Fact]
    public async Task The_total_is_the_sum_of_the_counts_not_of_the_items()
    {
        Stock(_fixture.NorthDepotAId, available: 1);
        Stock(_fixture.SouthDepotId, available: -1);

        var feed = await Admin.GetAsync();

        // Two items — low stock and negative stock — but three counted things,
        // because the negative line is deliberately in both. It is genuinely below
        // its reorder level *and* genuinely a posting error, and those want two
        // different actions from two different people. Deduplicating them would
        // hide one of the two.
        feed.Items.Should().HaveCount(2);
        feed.Total.Should().Be(3);
    }

    public void Dispose() => _fixture.Dispose();
}
