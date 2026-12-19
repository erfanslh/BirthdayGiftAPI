using BirthdayApp.DTO;
using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    public class GoogleSignInValidator : AbstractValidator<GoogleSignInDTO>
    {
        public GoogleSignInValidator()
        {
            RuleFor(x => x.IdToken)
                .NotEmpty().WithMessage("IdToken must not be empty");
        }
    }
}
