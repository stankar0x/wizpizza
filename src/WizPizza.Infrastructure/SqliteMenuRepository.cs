using System.Globalization;
using Microsoft.Data.Sqlite;
using WizPizza.Application;
using WizPizza.Domain;

namespace WizPizza.Infrastructure;

// SQLite implementation of IMenuRepository. Prices are stored as text so decimal values stay exact (ADR-0003).
public sealed class SqliteMenuRepository : IMenuRepository, IDisposable, IAsyncDisposable
{
    private const string Schema = """
        CREATE TABLE IF NOT EXISTS sizes (
            code TEXT PRIMARY KEY,
            name TEXT NOT NULL,
            price TEXT NOT NULL,
            sort_order INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS topping_categories (
            code TEXT PRIMARY KEY,
            name TEXT NOT NULL,
            percent_of_base_price TEXT NOT NULL,
            sort_order INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS toppings (
            code TEXT PRIMARY KEY,
            name TEXT NOT NULL,
            category_code TEXT NOT NULL REFERENCES topping_categories(code),
            allows_double INTEGER NOT NULL,
            sort_order INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS seed_state (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            version INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS settings (
            key TEXT PRIMARY KEY,
            value TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS promo_codes (
            code TEXT PRIMARY KEY,
            kind TEXT NOT NULL,
            value TEXT NOT NULL,
            minimum_subtotal TEXT NULL,
            sort_order INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS promo_states (
            code TEXT PRIMARY KEY,
            active INTEGER NOT NULL);
        """;

    private const string TaxRateKey = "tax_rate_percent";

    private readonly SqliteConnection _connection;

    private SqliteMenuRepository(SqliteConnection connection) => _connection = connection;

    public static async Task<SqliteMenuRepository> OpenAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = Schema;
        await command.ExecuteNonQueryAsync(cancellationToken);

        return new SqliteMenuRepository(connection);
    }

    public async Task<Menu> GetMenuAsync(CancellationToken cancellationToken = default)
    {
        var sizes = new List<Size>();
        await using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT code, name, price FROM sizes ORDER BY sort_order";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                sizes.Add(new Size(reader.GetString(0), reader.GetString(1), ParseDecimal(reader.GetString(2))));
            }
        }

        var categories = new List<ToppingCategory>();
        await using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT code, name, percent_of_base_price FROM topping_categories ORDER BY sort_order";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                categories.Add(new ToppingCategory(reader.GetString(0), reader.GetString(1), ParseDecimal(reader.GetString(2))));
            }
        }

        var toppings = new List<Topping>();
        await using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT code, name, category_code, allows_double FROM toppings ORDER BY sort_order";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                toppings.Add(new Topping(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3) != 0));
            }
        }

        decimal taxRate;
        await using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT value FROM settings WHERE key = @key";
            command.Parameters.AddWithValue("@key", TaxRateKey);
            var value = await command.ExecuteScalarAsync(cancellationToken);
            taxRate = value is string text ? ParseDecimal(text) : 0m;
        }

        var promos = new List<Promo>();
        await using (var command = _connection.CreateCommand())
        {
            // ADR-0013: a code with no row in promo_states is active.
            command.CommandText = """
                SELECT c.code, c.kind, c.value, c.minimum_subtotal, COALESCE(s.active, 1)
                FROM promo_codes c LEFT JOIN promo_states s ON s.code = c.code
                ORDER BY c.sort_order
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var kind = Enum.Parse<PromoKind>(reader.GetString(1));
                var minimum = reader.IsDBNull(3) ? (decimal?)null : ParseDecimal(reader.GetString(3));
                promos.Add(new Promo(reader.GetString(0), kind, ParseDecimal(reader.GetString(2)), minimum, reader.GetInt64(4) != 0));
            }
        }

        return new Menu(sizes, categories, toppings, taxRate, promos);
    }

    // ADR-0013: returns false when no promo has that code. The seed never writes promo_states, so it cannot re-enable a code.
    public async Task<bool> SetPromoActiveAsync(string code, bool active, CancellationToken cancellationToken = default)
    {
        var normalized = code.Trim().ToUpperInvariant();

        await using (var exists = _connection.CreateCommand())
        {
            exists.CommandText = "SELECT COUNT(*) FROM promo_codes WHERE code = @code";
            exists.Parameters.AddWithValue("@code", normalized);
            if (Convert.ToInt64(await exists.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) == 0)
            {
                return false;
            }
        }

        await using var command = _connection.CreateCommand();
        command.CommandText = """
            INSERT INTO promo_states (code, active) VALUES (@code, @active)
            ON CONFLICT(code) DO UPDATE SET active = excluded.active
            """;
        command.Parameters.AddWithValue("@code", normalized);
        command.Parameters.AddWithValue("@active", active ? 1 : 0);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return true;
    }

    public async Task<int?> GetSeedVersionAsync(CancellationToken cancellationToken = default)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = "SELECT version FROM seed_state WHERE id = 1";
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull ? null : Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    public async Task ApplySeedAsync(MenuSeed seed, CancellationToken cancellationToken = default)
    {
        await using var transaction = (SqliteTransaction)await _connection.BeginTransactionAsync(cancellationToken);

        for (var i = 0; i < seed.Sizes.Count; i++)
        {
            var size = seed.Sizes[i];
            await ExecuteAsync(
                """
                INSERT INTO sizes (code, name, price, sort_order) VALUES (@code, @name, @price, @order)
                ON CONFLICT(code) DO UPDATE SET name = excluded.name, price = excluded.price, sort_order = excluded.sort_order
                """,
                transaction, cancellationToken,
                ("@code", size.Code), ("@name", size.Name), ("@price", FormatDecimal(size.Price)), ("@order", i));
        }

        for (var i = 0; i < seed.ToppingCategories.Count; i++)
        {
            var category = seed.ToppingCategories[i];
            await ExecuteAsync(
                """
                INSERT INTO topping_categories (code, name, percent_of_base_price, sort_order) VALUES (@code, @name, @percent, @order)
                ON CONFLICT(code) DO UPDATE SET name = excluded.name, percent_of_base_price = excluded.percent_of_base_price, sort_order = excluded.sort_order
                """,
                transaction, cancellationToken,
                ("@code", category.Code), ("@name", category.Name), ("@percent", FormatDecimal(category.PercentOfBasePrice)), ("@order", i));
        }

        for (var i = 0; i < seed.Toppings.Count; i++)
        {
            var topping = seed.Toppings[i];
            await ExecuteAsync(
                """
                INSERT INTO toppings (code, name, category_code, allows_double, sort_order) VALUES (@code, @name, @category, @double, @order)
                ON CONFLICT(code) DO UPDATE SET name = excluded.name, category_code = excluded.category_code,
                    allows_double = excluded.allows_double, sort_order = excluded.sort_order
                """,
                transaction, cancellationToken,
                ("@code", topping.Code), ("@name", topping.Name), ("@category", topping.CategoryCode),
                ("@double", topping.AllowsDouble ? 1 : 0), ("@order", i));
        }

        for (var i = 0; i < seed.Promos.Count; i++)
        {
            var promo = seed.Promos[i];
            await ExecuteAsync(
                """
                INSERT INTO promo_codes (code, kind, value, minimum_subtotal, sort_order) VALUES (@code, @kind, @value, @minimum, @order)
                ON CONFLICT(code) DO UPDATE SET kind = excluded.kind, value = excluded.value,
                    minimum_subtotal = excluded.minimum_subtotal, sort_order = excluded.sort_order
                """,
                transaction, cancellationToken,
                ("@code", promo.Code), ("@kind", promo.Kind.ToString()), ("@value", FormatDecimal(promo.Value)),
                ("@minimum", promo.MinimumSubtotal is { } minimum ? FormatDecimal(minimum) : (object)DBNull.Value),
                ("@order", i));
        }

        // ADR-0013 amendment: the seed sets each promo's enabled flag when it applies a version.
        foreach (var promo in seed.Promos)
        {
            await ExecuteAsync(
                """
                INSERT INTO promo_states (code, active) VALUES (@code, @active)
                ON CONFLICT(code) DO UPDATE SET active = excluded.active
                """,
                transaction, cancellationToken,
                ("@code", promo.Code), ("@active", promo.Active ? 1 : 0));
        }

        await ExecuteAsync(
            """
            INSERT INTO settings (key, value) VALUES (@key, @value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value
            """,
            transaction, cancellationToken,
            ("@key", TaxRateKey), ("@value", FormatDecimal(seed.TaxRatePercent)));

        await ExecuteAsync(
            """
            INSERT INTO seed_state (id, version) VALUES (1, @version)
            ON CONFLICT(id) DO UPDATE SET version = excluded.version
            """,
            transaction, cancellationToken,
            ("@version", seed.Version));

        await transaction.CommitAsync(cancellationToken);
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
    }

    private async Task ExecuteAsync(string sql, SqliteTransaction transaction, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string FormatDecimal(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static decimal ParseDecimal(string value) => decimal.Parse(value, NumberStyles.Number, CultureInfo.InvariantCulture);
}
