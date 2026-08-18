using Application.DTOs;
using FluentValidation;

namespace Application.Validators
{
    public class CreatePurchaseRequestItemDtoValidator : AbstractValidator<CreatePurchaseRequestItemDto>
    {
        public CreatePurchaseRequestItemDtoValidator()
        {
            RuleFor(x => x.PartId).MustBeProvidedId("Part");
            RuleFor(x => x.Quantity).MustBeAPositiveQuantity();
        }
    }

    public class CreatePurchaseRequestDtoValidator : AbstractValidator<CreatePurchaseRequestDto>
    {
        public CreatePurchaseRequestDtoValidator()
        {
            RuleFor(x => x.DepotId).MustBeProvidedId("Depot");

            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("Add at least one part to the request.");

            RuleFor(x => x.Items).MustHaveDistinctParts(item => item.PartId);

            RuleForEach(x => x.Items).SetValidator(new CreatePurchaseRequestItemDtoValidator());
        }
    }

    public class CreatePurchaseOrderItemDtoValidator : AbstractValidator<CreatePurchaseOrderItemDto>
    {
        public CreatePurchaseOrderItemDtoValidator()
        {
            RuleFor(x => x.PartId).MustBeProvidedId("Part");
            RuleFor(x => x.Quantity).MustBeAPositiveQuantity();

            // Zero is allowed: free-of-charge replacements under warranty are real.
            RuleFor(x => x.UnitPrice)
                .GreaterThanOrEqualTo(0).WithMessage("Unit price cannot be negative.")
                .LessThanOrEqualTo(10_000_000).WithMessage("Unit price is implausibly large.");

            RuleFor(x => x.GstPercent)
                .InclusiveBetween(0, 100).WithMessage("GST percent must be between 0 and 100.");
        }
    }

    public class CreatePurchaseOrderDtoValidator : AbstractValidator<CreatePurchaseOrderDto>
    {
        public CreatePurchaseOrderDtoValidator()
        {
            RuleFor(x => x.PurchaseRequestId).MustBeProvidedId("Purchase request");

            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("Add at least one line to the order.");

            RuleFor(x => x.Items).MustHaveDistinctParts(item => item.PartId);

            RuleForEach(x => x.Items).SetValidator(new CreatePurchaseOrderItemDtoValidator());
        }
    }

    public class CreateGRNItemDtoValidator : AbstractValidator<CreateGRNItemDto>
    {
        public CreateGRNItemDtoValidator()
        {
            RuleFor(x => x.PartId).MustBeProvidedId("Part");

            RuleFor(x => x.ReceivedQuantity)
                .GreaterThan(0).WithMessage("Received quantity must be greater than zero.")
                .LessThanOrEqualTo(ValidationRules.MaxLineQuantity)
                .WithMessage($"Received quantity must not exceed {ValidationRules.MaxLineQuantity:N0}.");
        }
    }

    public class CreateGRNDtoValidator : AbstractValidator<CreateGRNDto>
    {
        public CreateGRNDtoValidator()
        {
            RuleFor(x => x.PurchaseOrderId).MustBeProvidedId("Purchase order");
            RuleFor(x => x.DepotId).MustBeProvidedId("Depot");

            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("Add at least one received line.");

            RuleFor(x => x.Items).MustHaveDistinctParts(item => item.PartId);

            RuleForEach(x => x.Items).SetValidator(new CreateGRNItemDtoValidator());
        }
    }
}
