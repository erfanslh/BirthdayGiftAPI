using System.ComponentModel.DataAnnotations;
using MailKit.Security;

namespace BirthdayApp.Options
{
    public class SmtpOptions : IValidatableObject
    {
        public const string SectionName = "Smtp";

        [Required]
        public string Host { get; set; } = string.Empty;

        [Range(1, 65535)]
        public int Port { get; set; }

        [Required]
        [EmailAddress]
        public string FromAddress { get; set; } = string.Empty;

        [Required]
        public string FromName { get; set; } = string.Empty;

        /// <summary>SMTP login. Leave both empty for a server without login (Mailpit). The password is a secret: user-secrets only.</summary>
        public string? Username { get; set; }

        public string? Password { get; set; }

        /// <summary>Auto = TLS from the start on port 465, otherwise STARTTLS when the server offers it.</summary>
        public SecureSocketOptions Security { get; set; } = SecureSocketOptions.Auto;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (string.IsNullOrEmpty(Username) != string.IsNullOrEmpty(Password))
            {
                yield return new ValidationResult(
                    "Set both Username and Password, or neither.", [nameof(Username), nameof(Password)]);
            }
        }
    }
}
