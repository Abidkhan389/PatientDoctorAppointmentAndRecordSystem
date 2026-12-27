using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace PatientDoctor.Infrastructure.Utalities;

/// <summary>
/// Hangfire creates its own tables, but it can NOT create the database itself.
/// If the database named in the connection string is missing, every Hangfire call fails with
/// "Cannot open database ... Login failed". This creates the empty database when it does not exist.
/// </summary>
public static class HangfireDatabaseInitializer
{
    public static bool EnsureDatabaseExists(string? connectionString, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return false;

        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            var databaseName = builder.InitialCatalog;
            if (string.IsNullOrWhiteSpace(databaseName))
                return false;

            builder.InitialCatalog = "master";
            builder.ConnectTimeout = 10;

            using var connection = new SqlConnection(builder.ConnectionString);
            connection.Open();

            using var command = connection.CreateCommand();
            // database name is escaped as a SQL identifier; the existence check itself is parameterised
            command.CommandText =
                "DECLARE @sql nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@name); " +
                "IF DB_ID(@name) IS NULL EXEC(@sql);";
            command.Parameters.AddWithValue("@name", databaseName);
            command.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex)
        {
            // Never stop the API from starting because the scheduler database could not be prepared.
            logger?.LogWarning(ex, "Could not ensure the Hangfire database exists.");
            return false;
        }
    }
}
