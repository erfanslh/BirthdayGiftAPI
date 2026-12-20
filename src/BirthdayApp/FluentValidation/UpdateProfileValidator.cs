using BirthdayApp.DTO;
using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    public class UpdateProfileValidator : AbstractValidator<UpdateProfileDTO>
    {
        public UpdateProfileValidator()
        {
            RuleFor(x => x.FirstName).FirstName();
            RuleFor(x => x.LastName).LastName();
            RuleFor(x => x.BirthDate).BirthDate();
        }
    }
}
