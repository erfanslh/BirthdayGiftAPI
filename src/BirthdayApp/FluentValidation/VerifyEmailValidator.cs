using BirthdayApp.DTO;
using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    public class VerifyEmailValidator : AbstractValidator<VerifyEmailDTO>
    {
        public VerifyEmailValidator()
        {
            RuleFor(x => x.Email)
                .NotEmpty().WithMessage("Email must not be empty")
                .EmailAddress().WithMessage("Incorrect Email Address");

            RuleFor(x => x.Password)
                .NotEmpty().WithMessage("Password must not be empty");

            RuleFor(x => x.Code)
                .Matches(@"^\d{6}$").WithMessage("The code must be 6 digits");
        }
    }
}
