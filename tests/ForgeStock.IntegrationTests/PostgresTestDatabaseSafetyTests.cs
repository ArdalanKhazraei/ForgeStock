
namespace ForgeStock.IntegrationTests;

public sealed class PostgresTestDatabaseSafetyTests
{
    private const string ConnectionStringEnvironmentVariable =
        "FORGESTOCK_TEST_CONNECTION_STRING";

    [Fact]
    public void Constructor_WhenConnectionStringIsMissing_Throws()
    {
        WithConnectionString(
            null,
            () =>
            {
                var exception = Assert.Throws<InvalidOperationException>(
                    () => new PostgresTestDatabase());

                Assert.Contains(
                    "FORGESTOCK_TEST_CONNECTION_STRING",
                    exception.Message);
            });
    }

    [Theory]
    [InlineData("forgestock")]
    [InlineData("mytestproduction")]
    [InlineData("forgestock_dev")]
    public void Constructor_WhenDatabaseNameDoesNotEndWithTest_Throws(
        string databaseName)
    {
        WithConnectionString(
            $"Host=localhost;Database={databaseName};Username=test;Password=test",
            () =>
            {
                var exception = Assert.Throws<InvalidOperationException>(
                    () => new PostgresTestDatabase());

                Assert.Contains(
                    "ends with '_test'",
                    exception.Message);
            });
    }

    [Theory]
    [InlineData("forgestock_test")]
    [InlineData("forgestock_integration_test")]
    [InlineData("FORGESTOCK_TEST")]
    public void Constructor_WhenDatabaseNameEndsWithTest_Succeeds(
        string databaseName)
    {
        WithConnectionString(
            $"Host=localhost;Database={databaseName};Username=test;Password=test",
            () =>
            {
                var database = new PostgresTestDatabase();

                Assert.NotNull(database);
            });
    }

    private static void WithConnectionString(
        string? connectionString,
        Action assertion)
    {
        var previousValue = Environment.GetEnvironmentVariable(
            ConnectionStringEnvironmentVariable);

        try
        {
            Environment.SetEnvironmentVariable(
                ConnectionStringEnvironmentVariable,
                connectionString);

            assertion();
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                ConnectionStringEnvironmentVariable,
                previousValue);
        }
    }
}
