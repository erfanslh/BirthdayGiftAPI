using System.ComponentModel.DataAnnotations;

namespace BirthdayApp.Options
{
    public class JwtOptions
    {
        public const string SectionName = "Jwt";

        [Required]
        [MinLength(32, ErrorMessage = "Jwt:Key must be at least 32 characters long.")]
        public string Key { get; set; } = string.Empty;

        [Required]
        public string Issuer { get; set; } = string.Empty;

        [Required]
        public string Audience { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Jwt:ExpiryMinutes must be greater than 0.")]
        public int ExpiryMinutes { get; set; }
    }
}
