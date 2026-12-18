using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    /// <summary>
    /// Rules shared by adding and updating a wish, so both endpoints can never drift apart.
    /// </summary>
    public static class WishItemRules
    {
        public const int TitleMaxLength = 100;
        public const int DescriptionMaxLength = 1000;
        public const int LinkMaxLength = 2048;

        public static IRuleBuilderOptions<T, string> WishTitle<T>(this IRuleBuilder<T, string> rule) =>
            rule.NotEmpty().WithMessage("Title must not be empty")
                .MaximumLength(TitleMaxLength).WithMessage($"Title must not exceed {TitleMaxLength} characters");

        public static IRuleBuilderOptions<T, string?> WishDescription<T>(this IRuleBuilder<T, string?> rule) =>
            rule.MaximumLength(DescriptionMaxLength).WithMessage($"Description must not exceed {DescriptionMaxLength} characters");

        // Only absolute http/https URLs: blocks javascript:, data: and other schemes that would run
        // code or open local files when the frontend renders the link.
        public static IRuleBuilderOptions<T, string?> WishLink<T>(this IRuleBuilder<T, string?> rule) =>
            rule.MaximumLength(LinkMaxLength).WithMessage($"Link must not exceed {LinkMaxLength} characters")
                .Must(BeHttpUrl).WithMessage("Link must be an absolute http or https URL");

        private static bool BeHttpUrl(string? link) =>
            string.IsNullOrEmpty(link)
            || (Uri.TryCreate(link, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps));
    }
}
