using System.ComponentModel.DataAnnotations;

namespace BirthdayApp.Options
{
    /// <summary>
    /// Limit for the public auth routes (register, login, verify, resend, google): each client IP gets
    /// <see cref="PermitLimit"/> requests per <see cref="WindowSeconds"/>, shared across those routes.
    /// User search has its own limit per signed-in user (<see cref="SearchPermitLimit"/> per <see cref="SearchWindowSeconds"/>).
    /// </summary>
    public class RateLimitOptions
    {
        public const string SectionName = "RateLimit";
        // Name of the policy put on the auth routes with [EnableRateLimiting].
        public const string AuthPolicy = "auth";
        // Name of the policy on GET /api/users (search can tell whether an email is registered).
        public const string SearchPolicy = "search";

        [Range(1, int.MaxValue, ErrorMessage = "RateLimit:PermitLimit must be greater than 0.")]
        public int PermitLimit { get; set; } = 10;

        [Range(1, int.MaxValue, ErrorMessage = "RateLimit:WindowSeconds must be greater than 0.")]
        public int WindowSeconds { get; set; } = 60;

        [Range(1, int.MaxValue, ErrorMessage = "RateLimit:SearchPermitLimit must be greater than 0.")]
        public int SearchPermitLimit { get; set; } = 30;

        [Range(1, int.MaxValue, ErrorMessage = "RateLimit:SearchWindowSeconds must be greater than 0.")]
        public int SearchWindowSeconds { get; set; } = 60;
    }
}
