namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// All tests that need PostgreSQL join this collection: they share one container
    /// and run one after another, so resetting the database between tests is safe.
    /// </summary>
    [CollectionDefinition(Name)]
    public sealed class DatabaseCollection : ICollectionFixture<PostgresFixture>
    {
        public const string Name = "Database";
    }
}
