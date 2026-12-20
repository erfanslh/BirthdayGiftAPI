namespace BirthdayApp.Tests.Services
{
    /// <summary>A clock that always says the same time, so date logic can be tested on any day.</summary>
    public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
