using BirthdayApp.DTO;
using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    public class UpcomingBirthdaysQueryValidator : AbstractValidator<UpcomingBirthdaysQueryDTO>
    {
        public const int MaxDays = 365;

        public UpcomingBirthdaysQueryValidator()
        {
            // 365 days already covers every friend's next birthday.
            RuleFor(x => x.Days).InclusiveBetween(1, MaxDays);
        }
    }
}
