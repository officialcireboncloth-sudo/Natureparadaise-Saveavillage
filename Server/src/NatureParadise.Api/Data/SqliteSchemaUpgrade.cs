using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace NatureParadise.Api.Data;

/// <summary>
/// Local SQLite databases are made with EnsureCreated, which never changes an existing file. This adds the
/// tables and columns that newer versions of the model have, so a local test database (and its accounts)
/// survives server updates. PostgreSQL on the VPS uses real migrations instead.
/// </summary>
public static partial class SqliteSchemaUpgrade
{
    public static async Task RunAsync(GameDbContext db, ILogger logger, CancellationToken ct = default)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open) await connection.OpenAsync(ct);

        var tables = new HashSet<string>(await ListAsync(connection, "SELECT name FROM sqlite_master WHERE type = 'table'", ct), StringComparer.OrdinalIgnoreCase);
        var script = StatementSplit().Split(db.Database.GenerateCreateScript()).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

        foreach (var table in db.Model.GetEntityTypes().Select(e => e.GetTableName()).OfType<string>().Distinct())
        {
            if (!tables.Contains(table))
            {
                // Create the missing table with its indexes, exactly as EnsureCreated would.
                foreach (var statement in script.Where(s => s.Contains($"TABLE \"{table}\"") || s.Contains($"ON \"{table}\"")))
                    await ExecuteAsync(connection, statement, ct);
                logger.LogInformation("Database lokal: tabel {Table} ditambahkan.", table);
                continue;
            }

            var columns = new HashSet<string>(await ListAsync(connection, $"SELECT name FROM pragma_table_info('{table}')", ct), StringComparer.OrdinalIgnoreCase);
            var store = StoreObjectIdentifier.Table(table);
            foreach (var property in db.Model.GetEntityTypes().Where(e => e.GetTableName() == table).SelectMany(e => e.GetProperties()))
            {
                string? column = property.GetColumnName(store);
                if (column == null || !columns.Add(column)) continue;
                await ExecuteAsync(connection, $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {property.GetColumnType()}{Default(property)}", ct);
                logger.LogInformation("Database lokal: kolom {Table}.{Column} ditambahkan.", table, column);
            }
        }
    }

    /// <summary>SQLite needs a default to add a NOT NULL column to a table that already has rows.</summary>
    static string Default(IProperty property)
    {
        if (property.IsNullable) return " NULL";
        var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
        string value = type == typeof(string) ? "''"
            : type == typeof(byte[]) ? "X''"
            : type == typeof(DateTime) ? "'0001-01-01 00:00:00'"
            : type == typeof(Guid) ? "'00000000-0000-0000-0000-000000000000'"
            : "0";
        return $" NOT NULL DEFAULT {value}";
    }

    static async Task<List<string>> ListAsync(DbConnection connection, string sql, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var result = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) result.Add(reader.GetString(0));
        return result;
    }

    static async Task ExecuteAsync(DbConnection connection, string sql, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(ct);
    }

    [GeneratedRegex(@";\s*(?:\r?\n|$)")]
    private static partial Regex StatementSplit();
}
