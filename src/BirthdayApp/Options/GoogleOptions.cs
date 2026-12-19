using System.ComponentModel.DataAnnotations;

namespace BirthdayApp.Options
{
    public class GoogleOptions
    {
        public const string SectionName = "Google";

        // The OAuth client id from Google Cloud Console. Not a secret (the frontend has it too), but required:
        // it's the audience every Google ID token must be issued for.
        [Required(AllowEmptyStrings = false, ErrorMessage = "Google:ClientId is required.")]
        public string ClientId { get; set; } = string.Empty;
    }
}
