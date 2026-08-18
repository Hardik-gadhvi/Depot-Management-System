using Application.DTOs;
using FluentValidation;

namespace Application.Validators
{
    public class RejectPurchaseRequestDtoValidator : AbstractValidator<RejectPurchaseRequestDto>
    {
        public RejectPurchaseRequestDtoValidator()
        {
            // A rejection without an explanation leaves the depot with nothing to
            // act on, and leaves no record of why the decision was made.
            RuleFor(x => x.Reason)
                .NotEmpty().WithMessage("A reason is required when rejecting a request.")
                .MinimumLength(5).WithMessage("Give a reason of at least 5 characters.")
                .MaximumLength(500).WithMessage("Reason must be 500 characters or fewer.");
        }
    }
}
