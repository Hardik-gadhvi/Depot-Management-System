using Application.DTOs;
using FluentValidation;

namespace Application.Validators
{
    public class UpdateProfileDtoValidator : AbstractValidator<UpdateProfileDto>
    {
        public UpdateProfileDtoValidator()
        {
            RuleFor(x => x.UserName)
                .NotEmpty().WithMessage("Your name is required.")
                .MaximumLength(100).WithMessage("Name must be 100 characters or fewer.");

            // Loose on purpose. Nothing in this system dials or texts the number,
            // so a strict pattern would only reject legitimate formats — country
            // codes, extensions, spacing — for no benefit anyone can point to.
            RuleFor(x => x.PhoneNumber)
                .MaximumLength(30).WithMessage("Phone number must be 30 characters or fewer.")
                .Matches(@"^[0-9+()\-\s]*$")
                .WithMessage("Phone number may contain only digits, spaces and + ( ) -.")
                .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        }
    }

    public class ChangeEmailDtoValidator : AbstractValidator<ChangeEmailDto>
    {
        public ChangeEmailDtoValidator()
        {
            RuleFor(x => x.NewEmail)
                .NotEmpty().WithMessage("Email is required.")
                .EmailAddress().WithMessage("Enter a valid email address.")
                .MaximumLength(150).WithMessage("Email must be 150 characters or fewer.");

            // Shape only — whether it is *correct* is the service's answer, and it
            // gives one message for every failure.
            RuleFor(x => x.CurrentPassword)
                .NotEmpty().WithMessage("Enter your current password to confirm.");
        }
    }

    public class ChangePasswordDtoValidator : AbstractValidator<ChangePasswordDto>
    {
        public ChangePasswordDtoValidator()
        {
            RuleFor(x => x.CurrentPassword)
                .NotEmpty().WithMessage("Enter your current password.");

            RuleFor(x => x.NewPassword).MustBeAUsablePassword();
        }
    }

    public class PreferencesDtoValidator : AbstractValidator<PreferencesDto>
    {
        public PreferencesDtoValidator()
        {
            // The service falls back to "system" for anything unrecognised, so this
            // is here to tell a caller they sent nonsense rather than to protect
            // the write.
            RuleFor(x => x.Theme)
                .Must(theme => theme is "light" or "dark" or "system")
                .WithMessage("Theme must be light, dark or system.");
        }
    }
}
