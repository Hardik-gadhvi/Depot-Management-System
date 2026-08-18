using Application.DTOs;
using Application.Interfaces;
using Core.Entities;
using Core.Enums;
using FluentAssertions;
using Infrastructure.Services;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// The header search.
///
/// The rule that matters most here is the quiet one: a search box that ignored
/// scoping would be a way to discover another depot's documents by typing their
/// numbers and reading the results, without ever opening one.
/// </summary>
public class SearchServiceTests : IDisposable
{
    private readonly OrganizationFixture _fixture = new();

    private readonly Guid _categoryId = Guid.NewGuid();

    public SearchServiceTests()
    {
        var now = DateTime.UtcNow;
        var context = _fixture.Context;

        context.PartCategories.Add(new PartCategory
        {
            Id = _categoryId, Name = "Category",
            CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

        context.Parts.Add(new Part
        {
            Id = Guid.NewGuid(),
            PartCode = "FILTER-900",
            PartName = "Oil filter",
            Unit = "NOS",
            CategoryId = _categoryId,
            CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

        // One request and one tyre at each end of the organisation, so "which
        // rows come back" has a different answer per scope.
        AddRequest("PR-NORTH-900", _fixture.NorthDepotAId, now);
        AddRequest("PR-SOUTH-900", _fixture.SouthDepotId, now);

        AddTyre("TYRE-900-N", _fixture.NorthDepotAId, now);
        AddTyre("TYRE-900-S", _fixture.SouthDepotId, now);

        context.SaveChanges();
    }

    private void AddRequest(string number, Guid depotId, DateTime now) =>
        _fixture.Context.PurchaseRequests.Add(new PurchaseRequest
        {
            Id = Guid.NewGuid(),
            RequestNumber = number,
            DepotId = depotId,
            RequestedByUserId = _fixture.AdminUserId,
            Status = PurchaseRequestStatus.Draft,
            CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

    private void AddTyre(string number, Guid depotId, DateTime now) =>
        _fixture.Context.Tyres.Add(new Tyre
        {
            Id = Guid.NewGuid(),
            TyreNumber = number,
            Size = "295/80 R22.5",
            Category = "Drive",
            WarrantyTill = now.AddYears(1),
            DepotId = depotId,
            Status = TyreStatus.InStock,
            CreatedAt = now, CreatedBy = _fixture.AdminUserId, IsActive = true
        });

    private SearchService ServiceFor(TestCurrentUser caller) =>
        new(_fixture.Context, caller);

    private SearchService Admin => ServiceFor(TestCurrentUser.Unrestricted(_fixture.AdminUserId));

    private SearchService NorthDepot =>
        ServiceFor(TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId));

    private static IEnumerable<string> Titles(SearchResultsDto results, SearchHitType type) =>
        results.Groups.SingleOrDefault(g => g.Type == type)?.Hits.Select(h => h.Title)
        ?? Enumerable.Empty<string>();

    // ---- the term ---------------------------------------------------------

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a")]
    [InlineData(null)]
    public async Task A_term_that_is_too_short_returns_nothing_rather_than_everything(string? term)
    {
        var results = await Admin.SearchAsync(term);

        results.Groups.Should().BeEmpty();
        results.TotalHits.Should().Be(0);
    }

    [Fact]
    public async Task Matching_is_case_insensitive()
    {
        var results = await Admin.SearchAsync("filter-900");

        Titles(results, SearchHitType.Part).Should().Contain("FILTER-900");
    }

    [Fact]
    public async Task A_part_matches_on_its_name_as_well_as_its_code()
    {
        var results = await Admin.SearchAsync("oil");

        Titles(results, SearchHitType.Part).Should().Contain("FILTER-900");
    }

    // ---- grouping ---------------------------------------------------------

    [Fact]
    public async Task Hits_are_grouped_by_what_they_are()
    {
        var results = await Admin.SearchAsync("900");

        // One term reaching three kinds of document is the whole point of a single
        // search box rather than one per screen.
        results.Groups.Select(g => g.Type).Should().Contain(new[]
        {
            SearchHitType.Part,
            SearchHitType.PurchaseRequest,
            SearchHitType.Tyre
        });
    }

    [Fact]
    public async Task An_empty_group_is_dropped_rather_than_returned_bare()
    {
        var results = await Admin.SearchAsync("FILTER");

        // A heading with nothing under it reads as a failure to load.
        results.Groups.Should().OnlyContain(g => g.Hits.Count > 0);
        results.Groups.Should().ContainSingle();
    }

    [Fact]
    public async Task A_group_reports_when_it_was_cut_short()
    {
        var now = DateTime.UtcNow;

        // One past the per-group limit, so the flag has something to be true about.
        for (var i = 0; i < ISearchService.HitsPerGroup + 1; i++)
        {
            AddTyre($"BULK-{i:D3}", _fixture.NorthDepotAId, now);
        }

        _fixture.Context.SaveChanges();

        var group = (await Admin.SearchAsync("BULK")).Groups.Single();

        group.Hits.Should().HaveCount(ISearchService.HitsPerGroup);
        group.HasMore.Should().BeTrue();
    }

    [Fact]
    public async Task A_group_within_the_limit_does_not_claim_there_is_more()
    {
        (await Admin.SearchAsync("FILTER")).Groups.Single().HasMore.Should().BeFalse();
    }

    // ---- scoping ----------------------------------------------------------

    [Fact]
    public async Task Documents_outside_the_callers_depots_are_not_findable()
    {
        var results = await NorthDepot.SearchAsync("PR-");

        Titles(results, SearchHitType.PurchaseRequest).Should()
            .ContainSingle().And.Contain("PR-NORTH-900");
    }

    [Fact]
    public async Task Knowing_the_exact_number_does_not_help()
    {
        // Typing another depot's document number is the obvious probe, and it must
        // come back empty rather than confirming the document exists.
        var results = await NorthDepot.SearchAsync("PR-SOUTH-900");

        results.Groups.Should().BeEmpty();
    }

    [Fact]
    public async Task Tyres_are_scoped_as_well_as_procurement_documents()
    {
        var results = await NorthDepot.SearchAsync("TYRE-900");

        Titles(results, SearchHitType.Tyre).Should().ContainSingle().And.Contain("TYRE-900-N");
    }

    [Fact]
    public async Task Parts_are_shared_master_data_and_stay_visible()
    {
        // A depot manager who cannot see another depot's stock can still look up
        // what a part number means — that is not somebody else's data.
        var results = await NorthDepot.SearchAsync("FILTER");

        Titles(results, SearchHitType.Part).Should().Contain("FILTER-900");
    }

    [Fact]
    public async Task A_caller_with_no_grants_finds_no_documents()
    {
        var results = await ServiceFor(TestCurrentUser.WithNoGrants(_fixture.AdminUserId))
            .SearchAsync("900");

        results.Groups.Should().OnlyContain(g => g.Type == SearchHitType.Part);
    }

    public void Dispose() => _fixture.Dispose();
}
