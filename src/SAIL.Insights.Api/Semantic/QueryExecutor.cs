using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;

namespace SAIL.Insights.Api.Semantic;

public interface IQueryExecutor
{
    Task<IReadOnlyList<Dictionary<string, object?>>> ExecuteAsync(CompiledQuery query, CancellationToken ct);
}

/// <summary>
/// Executes compiled queries with the read-only warehouse login (see database/005_readonly_login.sql).
/// </summary>
public sealed class SqlQueryExecutor(IConfiguration configuration) : IQueryExecutor
{
    private readonly string _connectionString = configuration.GetConnectionString("Warehouse")
        ?? throw new InvalidOperationException("ConnectionStrings:Warehouse is not configured.");

    private readonly int _timeoutSeconds = configuration.GetValue("Query:CommandTimeoutSeconds", 30);

    public async Task<IReadOnlyList<Dictionary<string, object?>>> ExecuteAsync(CompiledQuery query, CancellationToken ct)
    {
        var parameters = new DynamicParameters();
        foreach (var (name, value) in query.Parameters) parameters.Add(name, value);

        await using var db = new SqlConnection(_connectionString);
        await db.OpenAsync(ct);
        // Belt and braces on top of the read-only login: the session cannot modify data.
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        var command = new CommandDefinition(query.Sql, parameters, tx, _timeoutSeconds, CommandType.Text, cancellationToken: ct);
        await using var reader = await db.ExecuteReaderAsync(command);

        var rows = new List<Dictionary<string, object?>>();
        while (await reader.ReadAsync(ct))
        {
            var row = new Dictionary<string, object?>(reader.FieldCount, StringComparer.Ordinal);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                var value = reader.IsDBNull(i) ? null : reader.GetValue(i);
                row[reader.GetName(i)] = value is DateTime dt ? DateOnly.FromDateTime(dt).ToString("yyyy-MM-dd") : value;
            }
            rows.Add(row);
        }
        await reader.CloseAsync();
        await tx.RollbackAsync(ct);
        return rows;
    }
}
