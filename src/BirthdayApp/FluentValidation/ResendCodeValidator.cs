using BirthdayApp.DTO;
using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    public class ResendCodeValidator : AbstractValidator<ResendCodeDTO>
    {
        public ResendCodeValidator()
        {
            RuleFor(x => x.Email)
                .NotEmpty().WithMessage("Email must not be empty")
                .EmailAddress().WithMessage("Incorrect Email Address");
        }
    }
}
