using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    /// <summary>
    /// Rules shared by register and the profile, so both endpoints can never drift apart.
    /// </summary>
    public static class UserRules
    {
        public const int NameMaxLength = 30;
        public static readonly DateOnly EarliestBirthDate = new(1900, 1, 1);

        public static IRuleBuilderOptions<T, string> FirstName<T>(this IRuleBuilder<T, string> rule) =>
            rule.NotEmpty().WithMessage("First name must not be empty")
                .MaximumLength(NameMaxLength).WithMessage($"First name must not exceed {NameMaxLength} characters");

        public static IRuleBuilderOptions<T, string> LastName<T>(this IRuleBuilder<T, string> rule) =>
            rule.NotEmpty().WithMessage("Last name must not be empty")
                .MaximumLength(NameMaxLength).WithMessage($"Last name must not exceed {NameMaxLength} characters");

        public static IRuleBuilderOptions<T, DateOnly> BirthDate<T>(this IRuleBuilder<T, DateOnly> rule) =>
            rule.GreaterThanOrEqualTo(EarliestBirthDate).WithMessage("Birth date must not be before 1900")
                .Must(d => d <= DateOnly.FromDateTime(DateTime.UtcNow)).WithMessage("Birth date must not be in the future");
    }
}
