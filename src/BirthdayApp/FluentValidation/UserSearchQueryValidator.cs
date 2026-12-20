using BirthdayApp.DTO;
using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    public class UserSearchQueryValidator : AbstractValidator<UserSearchQueryDTO>
    {
        public const int QueryMinLength = 2;
        public const int QueryMaxLength = 100;
        public const int MaxPage = 1000;
        public const int MaxPageSize = 50;

        public UserSearchQueryValidator()
        {
            // Spaces around the query don't count (the service trims it too).
            RuleFor(x => x.Query)
                .Must(q => q is not null && q.Trim().Length is >= QueryMinLength and <= QueryMaxLength)
                .WithMessage($"Query must be {QueryMinLength} to {QueryMaxLength} characters.");
            // The cap keeps (Page - 1) * PageSize far from an int overflow.
            RuleFor(x => x.Page).InclusiveBetween(1, MaxPage);
            RuleFor(x => x.PageSize).InclusiveBetween(1, MaxPageSize);
        }
    }
}
