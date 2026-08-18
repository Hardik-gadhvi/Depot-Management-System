using Application.DTOs;
using FluentValidation;

namespace Application.Validators
{
    public class CreatePartCategoryDtoValidator : AbstractValidator<CreatePartCategoryDto>
    {
        public CreatePartCategoryDtoValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Category name is required.")
                .MaximumLength(100).WithMessage("Category name must be 100 characters or fewer.");

            // Null means a root category, which is valid. An all-zeros GUID is not.
            RuleFor(x => x.ParentCategoryId!.Value)
                .MustBeProvidedId("Parent category")
                .When(x => x.ParentCategoryId.HasValue);
        }
    }

    public class CreatePartDtoValidator : AbstractValidator<CreatePartDto>
    {
        public CreatePartDtoValidator()
        {
            RuleFor(x => x.PartCode)
                .NotEmpty().WithMessage("Part code is required.")
                .MaximumLength(50).WithMessage("Part code must be 50 characters or fewer.")
                .Matches("^[A-Za-z0-9./-]+$")
                .WithMessage("Part code may contain only letters, numbers and the characters . / -");

            RuleFor(x => x.PartName)
                .NotEmpty().WithMessage("Part name is required.")
                .MaximumLength(150).WithMessage("Part name must be 150 characters or fewer.");

            RuleFor(x => x.Unit)
                .NotEmpty().WithMessage("Unit of measure is required.")
                .MaximumLength(20).WithMessage("Unit must be 20 characters or fewer.");

            RuleFor(x => x.CategoryId).MustBeProvidedId("Category");
        }
    }

    public class CreateStockIssueItemDtoValidator : AbstractValidator<CreateStockIssueItemDto>
    {
        public CreateStockIssueItemDtoValidator()
        {
            RuleFor(x => x.PartId).MustBeProvidedId("Part");
            RuleFor(x => x.Quantity).MustBeAPositiveQuantity();
        }
    }

    public class CreateStockIssueDtoValidator : AbstractValidator<CreateStockIssueDto>
    {
        public CreateStockIssueDtoValidator()
        {
            RuleFor(x => x.DepotId).MustBeProvidedId("Depot");

            RuleFor(x => x.Reason)
                .NotEmpty().WithMessage("A reason is required so the movement can be audited.")
                .MaximumLength(250).WithMessage("Reason must be 250 characters or fewer.");

            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("Add at least one part to issue.");

            RuleFor(x => x.Items).MustHaveDistinctParts(item => item.PartId);

            RuleForEach(x => x.Items).SetValidator(new CreateStockIssueItemDtoValidator());
        }
    }
}
