using BirthdayApp.Options;
using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace BirthdayApp.Services
{
    /// <summary>Checks a Google ID token with Google's library: signature (Google's public keys), issuer, expiry and audience.</summary>
    public sealed class GoogleTokenValidator : IGoogleTokenValidator
    {
        private readonly GoogleJsonWebSignature.ValidationSettings _settings;
        private readonly ILogger<GoogleTokenValidator> _logger;

        public GoogleTokenValidator(IOptions<GoogleOptions> options, ILogger<GoogleTokenValidator> logger)
        {
            _settings = CreateSettings(options.Value.ClientId);
            _logger = logger;
        }

        public static GoogleJsonWebSignature.ValidationSettings CreateSettings(string clientId) => new()
        {
            // Only tokens issued for our client id: a token another app received can't be replayed here.
            Audience = [clientId],
            // Our server clock may be a few seconds off Google's: don't refuse a fresh token as "not valid yet"
            // (or a just-expired one) because of that.
            IssuedAtClockTolerance = TimeSpan.FromSeconds(30),
            ExpirationTimeClockTolerance = TimeSpan.FromSeconds(30)
        };

        public async Task<GoogleUser?> ValidateAsync(string idToken)
        {
            try
            {
                var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, _settings);
                if (string.IsNullOrEmpty(payload.Email))
                {
                    return null;
                }
                return new GoogleUser(payload.Subject, payload.Email, payload.EmailVerified, payload.GivenName, payload.FamilyName);
            }
            // A bad token can fail as any of these (bad claims, empty, not Base64, not JSON). Network errors
            // reaching Google are NOT caught: Google being down is a 500, not "your token is invalid".
            catch (Exception ex) when (ex is InvalidJwtException or ArgumentException or FormatException
                or Newtonsoft.Json.JsonException)
            {
                _logger.LogInformation("Refused a Google ID token: {Reason}", ex.Message);
                return null;
            }
        }
    }
}
