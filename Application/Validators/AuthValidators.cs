using Application.DTOs;
using FluentValidation;

namespace Application.Validators
{
    public class LoginRequestDtoValidator : AbstractValidator<LoginRequestDto>
    {
        public LoginRequestDtoValidator()
        {
            // Shape only. Nothing here may hint at whether the account exists —
            // the service returns one indistinguishable message for every failure.
            RuleFor(x => x.Email)
                .NotEmpty().WithMessage("Email is required.")
                .EmailAddress().WithMessage("Enter a valid email address.");

            RuleFor(x => x.Password)
                .NotEmpty().WithMessage("Password is required.");
        }
    }

    public class CreateUserDtoValidator : AbstractValidator<CreateUserDto>
    {
        public CreateUserDtoValidator()
        {
            RuleFor(x => x.UserName)
                .NotEmpty().WithMessage("User name is required.")
                .MaximumLength(100).WithMessage("User name must be 100 characters or fewer.");

            RuleFor(x => x.Email)
                .NotEmpty().WithMessage("Email is required.")
                .EmailAddress().WithMessage("Enter a valid email address.")
                .MaximumLength(150).WithMessage("Email must be 150 characters or fewer.");

            RuleFor(x => x.Password).MustBeAUsablePassword();

            // Not optional. An account without a role mapping cannot sign in, and
            // repairing one used to mean hand-written SQL.
            RuleFor(x => x.Assignment)
                .NotNull().WithMessage("A role is required — an account without one cannot sign in.");

            RuleFor(x => x.Assignment)
                .SetValidator(new AssignRoleDtoValidator())
                .When(x => x.Assignment is not null);
        }
    }
}
