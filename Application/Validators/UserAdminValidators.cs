using Application.DTOs;
using FluentValidation;

namespace Application.Validators
{
    public class AssignRoleDtoValidator : AbstractValidator<AssignRoleDto>
    {
        public AssignRoleDtoValidator()
        {
            RuleFor(x => x.RoleId).MustBeProvidedId("Role");

            // Which of division and depot must be present depends on the role, and
            // the role's name is not in this payload — only its id. That check
            // belongs to RoleScopeRules, which the service applies once the role
            // has been read. Validation here is limited to what the payload alone
            // can prove.
        }
    }

    public class ResetPasswordDtoValidator : AbstractValidator<ResetPasswordDto>
    {
        public ResetPasswordDtoValidator()
        {
            RuleFor(x => x.NewPassword).MustBeAUsablePassword();
        }
    }
}
