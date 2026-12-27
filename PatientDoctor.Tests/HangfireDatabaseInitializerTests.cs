using FluentAssertions;
using PatientDoctor.Infrastructure.Utalities;

namespace PatientDoctor.Tests;

public class HangfireDatabaseInitializerTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_connection_string_returns_false_without_throwing(string? cs) =>
        HangfireDatabaseInitializer.EnsureDatabaseExists(cs).Should().BeFalse();

    [Fact]
    public void Connection_string_without_database_name_returns_false() =>
        HangfireDatabaseInitializer.EnsureDatabaseExists("Server=localhost;User Id=sa;Password=x;TrustServerCertificate=True;")
            .Should().BeFalse();

    [Fact] // SQL server down / wrong password must never crash application start-up
    public void Unreachable_server_returns_false_without_throwing() =>
        HangfireDatabaseInitializer.EnsureDatabaseExists(
            "Server=127.0.0.1,1;Database=JobDb;User Id=sa;Password=x;TrustServerCertificate=True;Connect Timeout=1;")
            .Should().BeFalse();
}

/// <summary>Runs only when TEST_SQL_CONNECTION (a connection string with rights to CREATE DATABASE) is set.</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION")))
            Skip = "Set TEST_SQL_CONNECTION to run SQL Server integration tests.";
    }
}

public class HangfireDatabaseInitializerSqlServerTests
{
    private static bool Exists(string baseCs, string name)
    {
        using var c = new Microsoft.Data.SqlClient.SqlConnection(baseCs);
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM sys.databases WHERE name = @n";
        cmd.Parameters.AddWithValue("@n", name);
        return (int)cmd.ExecuteScalar()! == 1;
    }

    private static void Drop(string baseCs, string name)
    {
        using var c = new Microsoft.Data.SqlClient.SqlConnection(baseCs);
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DECLARE @sql nvarchar(max) = N'DROP DATABASE ' + QUOTENAME(@n); IF DB_ID(@n) IS NOT NULL EXEC(@sql);";
        cmd.Parameters.AddWithValue("@n", name);
        cmd.ExecuteNonQuery();
    }

    [SqlServerFact]
    public void Creates_missing_database_and_is_safe_to_run_twice()
    {
        var baseCs = Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION")!;
        var name = "HangfireInitTest_" + Guid.NewGuid().ToString("N");
        var cs = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(baseCs) { InitialCatalog = name }.ConnectionString;
        try
        {
            Exists(baseCs, name).Should().BeFalse();

            HangfireDatabaseInitializer.EnsureDatabaseExists(cs).Should().BeTrue();
            Exists(baseCs, name).Should().BeTrue();

            HangfireDatabaseInitializer.EnsureDatabaseExists(cs).Should().BeTrue(); // already exists -> no error
        }
        finally { Drop(baseCs, name); }
    }

    [SqlServerFact]
    public void Odd_database_name_is_quoted_safely()
    {
        var baseCs = Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION")!;
        var name = "Hang fire]Test_" + Guid.NewGuid().ToString("N")[..8];
        var cs = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(baseCs) { InitialCatalog = name }.ConnectionString;
        try
        {
            HangfireDatabaseInitializer.EnsureDatabaseExists(cs).Should().BeTrue();
            Exists(baseCs, name).Should().BeTrue();
        }
        finally { Drop(baseCs, name); }
    }
}
