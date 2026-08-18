using Application.DTOs;
using Core.Entities;
using Core.Enums;
using Core.Exceptions;
using FluentAssertions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// The tyre lifecycle.
///
/// Two facts say the same thing — a tyre's status, and whether it has an
/// installation with no removal date — and every test here is really asking
/// whether they still agree. A register where they disagree describes a vehicle
/// that cannot exist.
/// </summary>
public class TyreServiceTests : IDisposable
{
    private readonly OrganizationFixture _fixture = new();
    private readonly TyreService _service;

    public TyreServiceTests()
    {
        _service = ServiceFor(TestCurrentUser.Unrestricted(_fixture.AdminUserId));
    }

    private TyreService ServiceFor(TestCurrentUser caller) =>
        new(
            _fixture.Context,
            new Repository<Tyre>(_fixture.Context),
            new Repository<TyreInstallation>(_fixture.Context),
            new UnitOfWork(_fixture.Context),
            caller,
            NullLogger<TyreService>.Instance);

    private Task<Guid> AddTyre(string number, Guid? depotId = null) =>
        _service.CreateAsync(new CreateTyreDto
        {
            TyreNumber = number,
            Size = "295/80 R22.5",
            Category = "Drive",
            WarrantyTill = DateTime.UtcNow.AddYears(2),
            DepotId = depotId ?? _fixture.NorthDepotAId
        }, _fixture.AdminUserId);

    private Task<Guid> Fit(Guid tyreId, string vehicle = "MH12AB1234", string position = "FRONT-LEFT") =>
        _service.FitAsync(
            tyreId,
            new FitTyreDto { VehicleRegistration = vehicle, Position = position },
            _fixture.AdminUserId);

    private TyreStatus StatusOf(Guid tyreId) =>
        _fixture.Context.Tyres.AsNoTracking().Single(x => x.Id == tyreId).Status;

    // ---- register ---------------------------------------------------------

    [Fact]
    public async Task A_new_tyre_starts_in_stock()
    {
        var id = await AddTyre("T-001");

        StatusOf(id).Should().Be(TyreStatus.InStock);
    }

    [Fact]
    public async Task Tyre_numbers_are_unique_and_case_folded()
    {
        await AddTyre("T-001");

        // Normalised on the way in, so "t-001" is the same tyre rather than a
        // second row the index would have rejected anyway.
        var again = () => AddTyre("t-001");

        await again.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task A_tyre_cannot_be_added_at_a_depot_the_caller_does_not_work_at()
    {
        var depotManager = ServiceFor(
            TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId));

        var act = () => depotManager.CreateAsync(new CreateTyreDto
        {
            TyreNumber = "T-999",
            Size = "295/80 R22.5",
            Category = "Drive",
            WarrantyTill = DateTime.UtcNow.AddYears(1),
            DepotId = _fixture.SouthDepotId
        }, _fixture.AdminUserId);

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task The_register_is_scoped_to_the_callers_depots()
    {
        await AddTyre("NORTH-1", _fixture.NorthDepotAId);
        await AddTyre("SOUTH-1", _fixture.SouthDepotId);

        var page = await ServiceFor(
                TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId))
            .SearchAsync(new TyreQuery());

        page.Items.Should().ContainSingle().Which.TyreNumber.Should().Be("NORTH-1");
    }

    // ---- fitting ----------------------------------------------------------

    [Fact]
    public async Task Fitting_a_tyre_marks_it_fitted_and_records_where_it_went()
    {
        var id = await AddTyre("T-001");

        await Fit(id);

        StatusOf(id).Should().Be(TyreStatus.Fitted);

        var detail = await _service.GetByIdAsync(id);
        detail.FittedTo.Should().Be("MH12AB1234");
        detail.FittedPosition.Should().Be("FRONT-LEFT");
    }

    [Fact]
    public async Task A_registration_is_normalised_so_spacing_does_not_create_a_second_vehicle()
    {
        var first = await AddTyre("T-001");
        var second = await AddTyre("T-002");

        await Fit(first, "MH 12 AB 1234", "FRONT-LEFT");

        // Same vehicle, same wheel, written differently. If normalisation were
        // missing this would fit rather than swap, and the vehicle would have two
        // front-left tyres.
        await Fit(second, "mh12ab1234", "front-left");

        StatusOf(first).Should().Be(TyreStatus.InStock);
        StatusOf(second).Should().Be(TyreStatus.Fitted);
    }

    [Fact]
    public async Task A_fitted_tyre_cannot_be_fitted_again()
    {
        var id = await AddTyre("T-001");
        await Fit(id);

        var act = () => Fit(id, "MH12CD5678", "REAR-LEFT");

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Fitting_over_an_occupied_wheel_swaps_the_tyre_that_was_there()
    {
        var old = await AddTyre("OLD-1");
        var replacement = await AddTyre("NEW-1");

        await Fit(old);
        var installationId = await Fit(replacement);

        StatusOf(old).Should().Be(TyreStatus.InStock);
        StatusOf(replacement).Should().Be(TyreStatus.Fitted);

        var installation = _fixture.Context.TyreInstallations
            .AsNoTracking().Single(x => x.Id == installationId);

        // The swap is recorded, not just implied by two rows with adjacent dates.
        installation.ReplacedTyreId.Should().Be(old);
    }

    [Fact]
    public async Task A_swap_closes_the_old_installation_rather_than_leaving_two_open()
    {
        var old = await AddTyre("OLD-1");
        var replacement = await AddTyre("NEW-1");

        await Fit(old);
        await Fit(replacement);

        var open = _fixture.Context.TyreInstallations
            .AsNoTracking()
            .Where(x => x.VehicleRegistration == "MH12AB1234" && x.RemovedAt == null)
            .ToList();

        open.Should().ContainSingle().Which.TyreId.Should().Be(replacement);
    }

    [Fact]
    public async Task Refitting_the_same_tyre_to_the_same_wheel_is_refused()
    {
        var id = await AddTyre("T-001");
        await Fit(id);

        // Would otherwise remove the tyre and fit it back in one step, closing its
        // own installation and leaving a confusing pair of rows.
        var act = () => Fit(id);

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    // ---- removing and scrapping -------------------------------------------

    [Fact]
    public async Task Removing_a_tyre_returns_it_to_stock_and_closes_the_installation()
    {
        var id = await AddTyre("T-001");
        await Fit(id);

        await _service.RemoveAsync(id, new RemoveTyreDto(), _fixture.AdminUserId);

        StatusOf(id).Should().Be(TyreStatus.InStock);

        _fixture.Context.TyreInstallations.AsNoTracking()
            .Single(x => x.TyreId == id).RemovedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task A_tyre_can_be_scrapped_as_it_comes_off()
    {
        var id = await AddTyre("T-001");
        await Fit(id);

        await _service.RemoveAsync(id, new RemoveTyreDto { Scrap = true }, _fixture.AdminUserId);

        StatusOf(id).Should().Be(TyreStatus.Scrapped);
    }

    [Fact]
    public async Task A_tyre_that_is_not_fitted_cannot_be_removed()
    {
        var id = await AddTyre("T-001");

        var act = () => _service.RemoveAsync(id, new RemoveTyreDto(), _fixture.AdminUserId);

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task A_fitted_tyre_cannot_be_scrapped_without_taking_it_off()
    {
        var id = await AddTyre("T-001");
        await Fit(id);

        // Otherwise the register would show a vehicle running on a scrapped tyre.
        var act = () => _service.ScrapAsync(id, _fixture.AdminUserId);

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Scrapping_is_final()
    {
        var id = await AddTyre("T-001");
        await _service.ScrapAsync(id, _fixture.AdminUserId);

        var refit = () => Fit(id);
        var rescrap = () => _service.ScrapAsync(id, _fixture.AdminUserId);

        await refit.Should().ThrowAsync<BusinessRuleException>();
        await rescrap.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task A_scrapped_tyre_keeps_the_history_of_what_it_was_fitted_to()
    {
        var id = await AddTyre("T-001");
        await Fit(id);
        await _service.RemoveAsync(id, new RemoveTyreDto { Scrap = true }, _fixture.AdminUserId);

        var detail = await _service.GetByIdAsync(id);

        // The row is kept rather than deleted — that is the point of a register.
        detail.History.Should().ContainSingle()
            .Which.VehicleRegistration.Should().Be("MH12AB1234");
        detail.FittedTo.Should().BeNull();
    }

    // ---- history ----------------------------------------------------------

    [Fact]
    public async Task The_history_can_be_narrowed_to_what_is_on_the_road_now()
    {
        var onRoad = await AddTyre("ON-ROAD");
        var comeOff = await AddTyre("COME-OFF");

        await Fit(comeOff, "MH12AB1234", "REAR-LEFT");
        await _service.RemoveAsync(comeOff, new RemoveTyreDto(), _fixture.AdminUserId);
        await Fit(onRoad, "MH12AB1234", "REAR-LEFT");

        var current = await _service.SearchInstallationsAsync(
            new TyreInstallationQuery { Current = true });

        current.Items.Should().ContainSingle().Which.TyreNumber.Should().Be("ON-ROAD");
    }

    [Fact]
    public void The_stored_status_values_are_pinned()
    {
        // Persisted as ints. If someone reorders the enum the database and the
        // code disagree silently — this makes that a build failure instead, the
        // same way PurchaseRequestStatus is pinned.
        ((int)TyreStatus.InStock).Should().Be(1);
        ((int)TyreStatus.Fitted).Should().Be(2);
        ((int)TyreStatus.Scrapped).Should().Be(3);
    }

    public void Dispose() => _fixture.Dispose();
}
