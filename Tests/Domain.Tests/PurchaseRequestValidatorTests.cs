using Application.DTOs;
using Application.Validators;
using FluentAssertions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// Validators are pure too, so the rules that turn bad payloads into 422s are
/// verified here rather than by poking a running API.
/// </summary>
public class PurchaseRequestValidatorTests
{
    private readonly CreatePurchaseRequestDtoValidator _validator = new();

    private static CreatePurchaseRequestDto Valid() => new()
    {
        DepotId = Guid.NewGuid(),
        Items = new List<CreatePurchaseRequestItemDto>
        {
            new() { PartId = Guid.NewGuid(), Quantity = 5 }
        }
    };

    [Fact]
    public void Accepts_a_well_formed_request()
    {
        _validator.Validate(Valid()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Rejects_an_empty_depot()
    {
        var dto = Valid();
        dto.DepotId = Guid.Empty;

        _validator.Validate(dto).Errors
            .Should().ContainSingle(e => e.PropertyName == nameof(dto.DepotId));
    }

    [Fact]
    public void Rejects_a_request_with_no_lines()
    {
        var dto = Valid();
        dto.Items.Clear();

        _validator.Validate(dto).IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-0.001)]
    public void Rejects_a_non_positive_quantity(decimal quantity)
    {
        var dto = Valid();
        dto.Items[0].Quantity = quantity;

        _validator.Validate(dto).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Rejects_an_implausibly_large_quantity()
    {
        // Guards against a slipped decimal point turning 10 into 10,000,000.
        var dto = Valid();
        dto.Items[0].Quantity = ValidationRules.MaxLineQuantity + 1;

        _validator.Validate(dto).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Rejects_the_same_part_on_two_lines()
    {
        var partId = Guid.NewGuid();
        var dto = Valid();
        dto.Items = new List<CreatePurchaseRequestItemDto>
        {
            new() { PartId = partId, Quantity = 2 },
            new() { PartId = partId, Quantity = 3 }
        };

        var result = _validator.Validate(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("more than once"));
    }

    [Fact]
    public void Allows_different_parts_on_separate_lines()
    {
        var dto = Valid();
        dto.Items = new List<CreatePurchaseRequestItemDto>
        {
            new() { PartId = Guid.NewGuid(), Quantity = 2 },
            new() { PartId = Guid.NewGuid(), Quantity = 3 }
        };

        _validator.Validate(dto).IsValid.Should().BeTrue();
    }
}

public class RejectPurchaseRequestValidatorTests
{
    private readonly RejectPurchaseRequestDtoValidator _validator = new();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no")]
    public void Requires_a_substantive_reason(string reason)
    {
        _validator.Validate(new RejectPurchaseRequestDto { Reason = reason })
            .IsValid.Should().BeFalse();
    }

    [Fact]
    public void Accepts_a_real_reason()
    {
        _validator.Validate(new RejectPurchaseRequestDto
        {
            Reason = "Budget exhausted for this quarter."
        }).IsValid.Should().BeTrue();
    }
}
