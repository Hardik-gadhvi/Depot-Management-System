using Core.Entities;
using FluentAssertions;
using Infrastructure.Services;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// The category hierarchy and the part counts hung off it.
///
/// The counts are the part worth pinning: "direct only" is a choice, and the
/// screen shows a rolled-up figure beside it, so a change here would make two
/// numbers on one row disagree.
/// </summary>
public class PartCategoryTreeTests : IDisposable
{
    private readonly OrganizationFixture _fixture = new();
    private readonly PartCategoryService _service;

    private readonly Guid _engineId = Guid.NewGuid();
    private readonly Guid _filtersId = Guid.NewGuid();
    private readonly Guid _hydraulicsId = Guid.NewGuid();

    public PartCategoryTreeTests()
    {
        _service = new PartCategoryService(_fixture.Context);

        // Engine ▸ Filters, and Hydraulics alongside. "Filters" under two parents
        // is the case the server's uniqueness rule exists for.
        Category(_engineId, "Engine", null);
        Category(_filtersId, "Filters", _engineId);
        Category(_hydraulicsId, "Hydraulics", null);

        _fixture.Context.SaveChanges();
    }

    private void Category(Guid id, string name, Guid? parentId) =>
        _fixture.Context.PartCategories.Add(new PartCategory
        {
            Id = id,
            Name = name,
            ParentCategoryId = parentId,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _fixture.AdminUserId,
            IsActive = true
        });

    private void Part(string code, Guid categoryId, bool isActive = true)
    {
        _fixture.Context.Parts.Add(new Part
        {
            Id = Guid.NewGuid(),
            PartCode = code,
            PartName = code,
            Unit = "NOS",
            CategoryId = categoryId,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _fixture.AdminUserId,
            IsActive = isActive
        });

        _fixture.Context.SaveChanges();
    }

    [Fact]
    public async Task Children_are_nested_under_their_parent()
    {
        var tree = await _service.GetTreeAsync();

        tree.Should().HaveCount(2);

        var engine = tree.Single(x => x.Name == "Engine");
        engine.Children.Should().ContainSingle().Which.Name.Should().Be("Filters");
    }

    [Fact]
    public async Task Roots_come_back_in_name_order()
    {
        var tree = await _service.GetTreeAsync();

        tree.Select(x => x.Name).Should().ContainInOrder("Engine", "Hydraulics");
    }

    [Fact]
    public async Task A_part_counts_against_its_own_category_only()
    {
        Part("FILTER-1", _filtersId);

        var tree = await _service.GetTreeAsync();
        var engine = tree.Single(x => x.Name == "Engine");

        // The parent stays at zero. Rolling up is the client's job, over a tree it
        // already holds, and doing it in both places is how the two disagree.
        engine.PartCount.Should().Be(0);
        engine.Children.Single().PartCount.Should().Be(1);
    }

    [Fact]
    public async Task A_category_with_no_parts_reports_zero_rather_than_being_absent()
    {
        var tree = await _service.GetTreeAsync();

        tree.Single(x => x.Name == "Hydraulics").PartCount.Should().Be(0);
    }

    [Fact]
    public async Task A_deactivated_part_is_not_counted()
    {
        Part("GONE", _hydraulicsId, isActive: false);
        Part("HERE", _hydraulicsId);

        var tree = await _service.GetTreeAsync();

        tree.Single(x => x.Name == "Hydraulics").PartCount.Should().Be(1);
    }

    public void Dispose() => _fixture.Dispose();
}
