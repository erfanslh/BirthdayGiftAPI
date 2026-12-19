using System.ComponentModel.DataAnnotations;

namespace BirthdayApp.Options
{
    /// <summary>
    /// Limit for the public auth routes (register, login, verify, resend): each client IP gets
    /// <see cref="PermitLimit"/> requests per <see cref="WindowSeconds"/>, shared across those routes.
    /// </summary>
    public class RateLimitOptions
    {
        public const string SectionName = "RateLimit";
        // Name of the policy put on the auth routes with [EnableRateLimiting].
        public const string AuthPolicy = "auth";

        [Range(1, int.MaxValue, ErrorMessage = "RateLimit:PermitLimit must be greater than 0.")]
        public int PermitLimit { get; set; } = 10;

        [Range(1, int.MaxValue, ErrorMessage = "RateLimit:WindowSeconds must be greater than 0.")]
        public int WindowSeconds { get; set; } = 60;
    }
}
