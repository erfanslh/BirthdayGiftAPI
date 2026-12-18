using BirthdayApp.DTO;
using FluentValidation;
using System.Data;

namespace BirthdayApp.FluentValidation
{
    public class RegisterValidator : AbstractValidator<RegisterDTO>
    {
        public RegisterValidator()
        {
            RuleFor(x => x.Email)
              .NotEmpty().WithMessage("Email must not be empty")
              .EmailAddress().WithMessage("Incorrect Email Address");

            // Mirrors ASP.NET Core Identity's default password policy, so a password that passes
            // here is never rejected later by UserManager.CreateAsync.
            RuleFor(x => x.Password)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithMessage("Password must not be empty")
                .MinimumLength(8).WithMessage("Password must have at least 8 characters")
                .Must(p => p.Any(c => c is >= 'A' and <= 'Z')).WithMessage("Password must contain an uppercase letter (A-Z)")
                .Must(p => p.Any(c => c is >= 'a' and <= 'z')).WithMessage("Password must contain a lowercase letter (a-z)")
                .Must(p => p.Any(c => c is >= '0' and <= '9')).WithMessage("Password must contain a digit (0-9)")
                .Must(p => p.Any(c => !char.IsAsciiLetterOrDigit(c))).WithMessage("Password must contain a symbol (e.g. ! @ # $)");

            RuleFor(x => x.BirthDate)
                .GreaterThanOrEqualTo(new DateOnly(1900, 1, 1)).WithMessage("Birth date must not be before 1900")
                .Must(d => d <= DateOnly.FromDateTime(DateTime.UtcNow)).WithMessage("Birth date must not be in the future");


            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Please enter your Name")
                .MaximumLength(30).WithMessage("Name must not exceed 30 characters");
        }
    }
}
