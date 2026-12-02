using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OrderFlow.IntegrationTests;

namespace OrderFlow.Tests;

public abstract class IntegrationTestBase
{

    public IntegrationTestBase()
    {
        IntegrationTestResources.AddCleanupTask(this.CleanupTestRowsAsync);
    }

    protected static async Task<SqlConnection> OpenAsync(string database)
    {
        var connectionString = IntegrationTestSetup.GetConnectionString(database);

        var connection = new SqlConnection(connectionString);
        try
        {
            await connection.OpenAsync();
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    protected static async Task WaitForAsync(string expected, Func<Task<string?>> read)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        string? actual;
        do
        {
            actual = await read();
            if (actual == expected)
                return;
            await Task.Delay(TimeSpan.FromMilliseconds(500));
        } while (elapsed.Elapsed < TimeSpan.FromSeconds(45));

        Assert.Fail($"Expected '{expected}' within 45 seconds. Last observed: '{actual ?? "<missing>"}'.");
    }

    protected static async Task<T?> ReadAsync<T>(string database, string sql, Guid id)
    {
        await using var connection = await OpenAsync(database);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        var value = await command.ExecuteScalarAsync();
        if (value is T result)
            return result;
        if (typeof(T).IsValueType || value is not null and not DBNull)
            throw new AssertFailedException($"No {typeof(T).Name} value found for {id} in {database}.");
        return default;
    }

    protected abstract Task CleanupTestRowsAsync();
}
