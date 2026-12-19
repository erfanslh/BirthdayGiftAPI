using System.Net.Http.Json;
using System.Text.Json.Nodes;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Starts one Mailpit container (fake SMTP server with an HTTP API) that requires SMTP login.
    /// The password is generated at runtime, so no secret lives in the repository.
    /// </summary>
    public sealed class MailpitFixture : IAsyncLifetime
    {
        private const int SmtpPort = 1025;
        private const int HttpPort = 8025;

        public string Username { get; } = "tests";
        public string Password { get; } = Guid.NewGuid().ToString("N");

        private readonly IContainer _container;
        private HttpClient _api = null!;

        public MailpitFixture()
        {
            _container = new ContainerBuilder("axllent/mailpit:v1.34.1")
                .WithPortBinding(SmtpPort, true)
                .WithPortBinding(HttpPort, true)
                .WithEnvironment("MP_SMTP_AUTH", $"{Username}:{Password}")
                .WithEnvironment("MP_SMTP_AUTH_ALLOW_INSECURE", "true")
                .WithWaitStrategy(Wait.ForUnixContainer()
                    .UntilHttpRequestIsSucceeded(request => request.ForPort(HttpPort).ForPath("/livez")))
                .Build();
        }

        public string Host => _container.Hostname;

        public int Port => _container.GetMappedPublicPort(SmtpPort);

        public async Task InitializeAsync()
        {
            await _container.StartAsync();
            _api = new HttpClient { BaseAddress = new Uri($"http://{_container.Hostname}:{_container.GetMappedPublicPort(HttpPort)}") };
        }

        public async Task DisposeAsync()
        {
            _api.Dispose();
            await _container.DisposeAsync();
        }

        public async Task DeleteAllMessagesAsync() =>
            (await _api.DeleteAsync("/api/v1/messages")).EnsureSuccessStatusCode();

        /// <summary>Summaries of every received message (Subject, From, To, ID).</summary>
        public async Task<JsonArray> MessagesAsync() =>
            (await _api.GetFromJsonAsync<JsonObject>("/api/v1/messages"))!["messages"]!.AsArray();

        /// <summary>One message with its bodies (HTML, Text).</summary>
        public async Task<JsonObject> MessageAsync(string id) =>
            (await _api.GetFromJsonAsync<JsonObject>($"/api/v1/message/{id}"))!;
    }
}
