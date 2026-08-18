using Application.DTOs;
using FluentValidation;

namespace Application.Validators
{
    public class CreateDivisionDtoValidator : AbstractValidator<CreateDivisionDto>
    {
        public CreateDivisionDtoValidator()
        {
            RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Division code is required.")
                .MaximumLength(20).WithMessage("Division code must be 20 characters or fewer.")
                .Matches("^[A-Za-z0-9-]+$")
                .WithMessage("Division code may contain only letters, numbers and hyphens.");

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Division name is required.")
                .MaximumLength(100).WithMessage("Division name must be 100 characters or fewer.");
        }
    }

    public class CreateDepotDtoValidator : AbstractValidator<CreateDepotDto>
    {
        public CreateDepotDtoValidator()
        {
            RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Depot code is required.")
                .MaximumLength(20).WithMessage("Depot code must be 20 characters or fewer.")
                .Matches("^[A-Za-z0-9-]+$")
                .WithMessage("Depot code may contain only letters, numbers and hyphens.");

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Depot name is required.")
                .MaximumLength(100).WithMessage("Depot name must be 100 characters or fewer.");

            RuleFor(x => x.DivisionId).MustBeProvidedId("Division");
        }
    }

    public class CreateRoleDtoValidator : AbstractValidator<CreateRoleDto>
    {
        public CreateRoleDtoValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Role name is required.")
                .MaximumLength(50).WithMessage("Role name must be 50 characters or fewer.");
        }
    }
}
