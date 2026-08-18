using Application.DTOs;
using FluentAssertions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// How a caller-supplied date becomes a database bound.
///
/// These assert the <see cref="DateTimeKind"/> directly rather than going through
/// a query, because SQLite will happily accept an Unspecified DateTime and
/// PostgreSQL will not — so the failure this guards against cannot be reproduced
/// by the provider the tests run on. It reached a user as
/// "Cannot write DateTime with Kind=Unspecified to PostgreSQL type
/// 'timestamp with time zone'", which reads like an internal error rather than
/// anything to do with the date they picked.
/// </summary>
public class DateBoundTests
{
    /// <summary>Exactly what the model binder produces from <c>?fromDate=2026-07-19</c>.</summary>
    private static readonly DateTime AsBound = new(2026, 7, 19, 0, 0, 0, DateTimeKind.Unspecified);

    [Fact]
    public void A_bare_date_from_a_caller_is_pinned_to_utc()
    {
        var query = new PurchaseRequestQuery { FromDate = AsBound };

        query.FromDate!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void A_time_component_is_discarded_because_these_are_day_bounds()
    {
        var query = new PurchaseRequestQuery
        {
            FromDate = new DateTime(2026, 7, 19, 14, 30, 0, DateTimeKind.Unspecified)
        };

        query.FromDate.Should().Be(new DateTime(2026, 7, 19, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void The_upper_bound_is_the_following_midnight_so_the_end_date_is_included()
    {
        var query = new PurchaseRequestQuery { ToDate = AsBound };

        // A request created at 14:30 on the 19th must fall inside "to 19 July".
        query.ToDateExclusive.Should().Be(new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc));
        query.ToDateExclusive!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void An_unset_bound_stays_unset_rather_than_becoming_a_default_date()
    {
        var query = new PurchaseRequestQuery();

        query.FromDate.Should().BeNull();
        query.ToDate.Should().BeNull();
        query.ToDateExclusive.Should().BeNull();
    }

    [Fact]
    public void A_local_date_is_taken_at_face_value_rather_than_shifted()
    {
        // The calendar day the caller typed is the day they meant. Converting via
        // ToUniversalTime would move it by the server's offset, so a depot east of
        // UTC would silently lose the first hours of its range.
        var query = new PurchaseRequestQuery
        {
            FromDate = new DateTime(2026, 7, 19, 9, 0, 0, DateTimeKind.Local)
        };

        query.FromDate.Should().Be(new DateTime(2026, 7, 19, 0, 0, 0, DateTimeKind.Utc));
    }

    [Theory]
    [MemberData(nameof(EveryDateFilteredQuery))]
    public void Every_date_filtered_query_applies_the_same_rule(object query)
    {
        // Named individually so adding a sixth query type without wiring the rule
        // in shows up here rather than in a screen.
        var fromDate = query.GetType().GetProperty("FromDate")!;
        fromDate.SetValue(query, AsBound);

        var stored = (DateTime?)fromDate.GetValue(query);

        stored!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    // ---- write paths ------------------------------------------------------

    [Fact]
    public void A_warranty_date_is_pinned_and_floored()
    {
        // Written straight to a timestamptz column, so it fails on the way in
        // rather than on a filter — adding a tyre would have thrown.
        var dto = new CreateTyreDto { WarrantyTill = AsBound };

        dto.WarrantyTill.Kind.Should().Be(DateTimeKind.Utc);
        dto.WarrantyTill.Should().Be(new DateTime(2026, 7, 19, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void A_fitting_time_is_pinned_but_not_floored()
    {
        // Unlike a day bound, this is the moment the work happened. Flooring it
        // would throw away when a tyre actually went on.
        var dto = new FitTyreDto
        {
            InstalledAt = new DateTime(2026, 7, 19, 14, 30, 0, DateTimeKind.Unspecified)
        };

        dto.InstalledAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
        dto.InstalledAt!.Value.TimeOfDay.Should().Be(TimeSpan.FromHours(14.5));
    }

    [Fact]
    public void A_removal_time_supplied_as_local_is_converted_rather_than_relabelled()
    {
        // A Local instant carries a real offset, so the moment it names is
        // knowable — converting is right where relabelling would not be.
        var local = new DateTime(2026, 7, 19, 14, 30, 0, DateTimeKind.Local);

        var dto = new RemoveTyreDto { RemovedAt = local };

        dto.RemovedAt.Should().Be(local.ToUniversalTime());
        dto.RemovedAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    public static TheoryData<object> EveryDateFilteredQuery() => new()
    {
        new PurchaseRequestQuery(),
        new PurchaseOrderQuery(),
        new GoodsReceiptQuery(),
        new StockLedgerQuery(),
        new ProcurementSummaryQuery()
    };
}
