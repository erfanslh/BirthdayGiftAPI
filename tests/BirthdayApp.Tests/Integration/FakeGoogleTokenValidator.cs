using System.Collections.Concurrent;
using BirthdayApp.Services;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>Stands in for Google: only tokens handed out by <see cref="Issue"/> are valid.</summary>
    public sealed class FakeGoogleTokenValidator : IGoogleTokenValidator
    {
        private readonly ConcurrentDictionary<string, GoogleUser> _tokens = new();

        public string Issue(GoogleUser user)
        {
            var token = Guid.NewGuid().ToString("N");
            _tokens[token] = user;
            return token;
        }

        public Task<GoogleUser?> ValidateAsync(string idToken) =>
            Task.FromResult(_tokens.TryGetValue(idToken, out var user) ? user : null);
    }
}
