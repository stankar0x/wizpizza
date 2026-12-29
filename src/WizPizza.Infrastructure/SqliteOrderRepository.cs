using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using WizPizza.Application;
using WizPizza.Domain;

namespace WizPizza.Infrastructure;

// SQLite storage for placed orders (ADR-0008). The idempotency key is UNIQUE, so the database itself refuses a second order
// with the same key, even when two requests race. Each order is stored as JSON alongside its key and status.
public sealed class SqliteOrderRepository : IOrderRepository, IDisposable, IAsyncDisposable
{
    private const string Schema = """
        CREATE TABLE IF NOT EXISTS orders (
            id TEXT PRIMARY KEY,
            idempotency_key TEXT NOT NULL UNIQUE,
            fingerprint TEXT NOT NULL,
            status TEXT NOT NULL,
            version INTEGER NOT NULL,
            body TEXT NOT NULL);
        """;

    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };

    private readonly SqliteConnection _connection;

    // One connection serves all requests, so commands are run one at a time.
    private readonly SemaphoreSlim _gate = new(1, 1);

    private SqliteOrderRepository(SqliteConnection connection) => _connection = connection;

    public static async Task<SqliteOrderRepository> OpenAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = Schema;
        await command.ExecuteNonQueryAsync(cancellationToken);

        return new SqliteOrderRepository(connection);
    }

    public async Task<PlacedOrder?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = "SELECT body FROM orders WHERE idempotency_key = @key";
            command.Parameters.AddWithValue("@key", idempotencyKey);

            var body = (string?)await command.ExecuteScalarAsync(cancellationToken);
            return body is null ? null : JsonSerializer.Deserialize<PlacedOrder>(body, Options);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> AddIfNewKeyAsync(PlacedOrder order, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = """
                INSERT INTO orders (id, idempotency_key, fingerprint, status, version, body)
                VALUES (@id, @key, @fingerprint, @status, @version, @body)
                ON CONFLICT(idempotency_key) DO NOTHING
                """;
            command.Parameters.AddWithValue("@id", order.Id);
            command.Parameters.AddWithValue("@key", order.IdempotencyKey);
            command.Parameters.AddWithValue("@fingerprint", order.Fingerprint);
            command.Parameters.AddWithValue("@status", order.Status.ToString());
            command.Parameters.AddWithValue("@version", order.Version);
            command.Parameters.AddWithValue("@body", JsonSerializer.Serialize(order, Options));

            return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PlacedOrder?> FindAsync(string orderId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = "SELECT body FROM orders WHERE id = @id";
            command.Parameters.AddWithValue("@id", orderId);

            var body = (string?)await command.ExecuteScalarAsync(cancellationToken);
            return body is null ? null : JsonSerializer.Deserialize<PlacedOrder>(body, Options);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<PlacedOrder>> FindOpenAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = "SELECT body FROM orders WHERE status IN ('NotStarted', 'Started', 'ReadyForPickup')";

            var orders = new List<PlacedOrder>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                orders.Add(JsonSerializer.Deserialize<PlacedOrder>(reader.GetString(0), Options)!);
            }

            return orders;
        }
        finally
        {
            _gate.Release();
        }
    }

    // One conditional write: it applies only if the stored version is still the one the change was based on (ADR-0008).
    public async Task<bool> TryReplaceAsync(PlacedOrder order, int expectedVersion, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = """
                UPDATE orders SET status = @status, version = @version, body = @body
                WHERE id = @id AND version = @expected
                """;
            command.Parameters.AddWithValue("@id", order.Id);
            command.Parameters.AddWithValue("@status", order.Status.ToString());
            command.Parameters.AddWithValue("@version", order.Version);
            command.Parameters.AddWithValue("@body", JsonSerializer.Serialize(order, Options));
            command.Parameters.AddWithValue("@expected", expectedVersion);

            return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
        }
        finally
        {
            _gate.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    // Synchronous too, because the host's synchronous shutdown path only disposes IDisposable services.
    public void Dispose()
    {
        _connection.Dispose();
        // Pooled connections keep the database file open; clear the pool so the file is released.
        SqliteConnection.ClearPool(_connection);
        _gate.Dispose();
    }
}
