using DoIt.Infrastructure.Persistence;
using FluentAssertions;

namespace DoIt.UnitTests;

public sealed class PostgresConnectionStringHelperTests
{
    [Fact]
    public void Normalize_LeavesKeyValueConnectionStringUnchanged()
    {
        const string input = "Host=localhost;Port=5432;Database=doit_dev;Username=postgres;Password=postgres";

        PostgresConnectionStringHelper.Normalize(input).Should().Be(input);
    }

    [Fact]
    public void Normalize_ConvertsNeonPostgresqlUriWithQueryParams()
    {
        const string input = "postgresql://doit_owner:p%40ss%3Aword@ep-calm-hill-123456.ap-southeast-1.aws.neon.tech/neondb?sslmode=require&channel_binding=require";

        var normalized = PostgresConnectionStringHelper.Normalize(input);

        normalized.Should().Contain("Host=ep-calm-hill-123456.ap-southeast-1.aws.neon.tech");
        normalized.Should().Contain("Port=5432");
        normalized.Should().Contain("Database=neondb");
        normalized.Should().Contain("Username=doit_owner");
        normalized.Should().Contain("Password=p@ss:word");
        normalized.Should().Contain("SSL Mode=Require");
    }
}
