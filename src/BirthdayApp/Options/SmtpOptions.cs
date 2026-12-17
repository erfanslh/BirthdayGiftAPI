using System.ComponentModel.DataAnnotations;

namespace BirthdayApp.Options
{
    public class SmtpOptions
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
    }
}
