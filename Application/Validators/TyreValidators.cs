using Application.DTOs;
using FluentValidation;

namespace Application.Validators
{
    public class CreateTyreDtoValidator : AbstractValidator<CreateTyreDto>
    {
        public CreateTyreDtoValidator()
        {
            RuleFor(x => x.TyreNumber)
                .NotEmpty().WithMessage("Tyre number is required.")
                .MaximumLength(50).WithMessage("Tyre number must be 50 characters or fewer.");

            RuleFor(x => x.Size)
                .NotEmpty().WithMessage("Size is required.")
                .MaximumLength(50).WithMessage("Size must be 50 characters or fewer.");

            RuleFor(x => x.Category)
                .NotEmpty().WithMessage("Category is required.")
                .MaximumLength(50).WithMessage("Category must be 50 characters or fewer.");

            RuleFor(x => x.DepotId).MustBeProvidedId("Depot");

            // No upper bound, and no requirement that it be in the future: a tyre
            // bought second-hand may arrive with its warranty already spent, and
            // refusing to record that would only mean the date is left blank.
            RuleFor(x => x.WarrantyTill)
                .NotEmpty().WithMessage("Warranty date is required.");
        }
    }

    public class FitTyreDtoValidator : AbstractValidator<FitTyreDto>
    {
        public FitTyreDtoValidator()
        {
            RuleFor(x => x.VehicleRegistration)
                .NotEmpty().WithMessage("Vehicle registration is required.")
                .MaximumLength(20).WithMessage("Registration must be 20 characters or fewer.");

            // Free text because fleets label wheels differently — FRONT-LEFT, FL,
            // AXLE1-NS. Constraining it to one vocabulary would mean the depot that
            // uses another simply could not record where the tyre went.
            RuleFor(x => x.Position)
                .NotEmpty().WithMessage("Wheel position is required.")
                .MaximumLength(20).WithMessage("Position must be 20 characters or fewer.");
        }
    }
}
