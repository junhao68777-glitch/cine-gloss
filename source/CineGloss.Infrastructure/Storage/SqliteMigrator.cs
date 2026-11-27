using System.Globalization;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public static class SqliteMigrator
{
    private const string ResourcePrefix = "migrations/";

    public static void Migrate(SqliteConnection connection)
    {
        var assembly = typeof(SqliteMigrator).Assembly;
        var scripts = new List<(int Version, string Sql)>();
        foreach (var name in assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal) || !name.EndsWith(".sql", StringComparison.Ordinal))
                continue;

            var fileName = name.AsSpan(ResourcePrefix.Length);
            if (fileName.Length < 10 || fileName[4] != '_' ||
                !int.TryParse(fileName[..4], NumberStyles.None, CultureInfo.InvariantCulture, out var version))
                throw new InvalidOperationException($"Invalid migration resource name: {name}");

            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            scripts.Add((version, reader.ReadToEnd()));
        }

        Migrate(connection, scripts);
    }

    internal static void Migrate(SqliteConnection connection, IReadOnlyList<(int Version, string Sql)> scripts)
    {
        var ordered = scripts.OrderBy(script => script.Version).ToArray();
        for (var i = 0; i < ordered.Length; i++)
        {
            if (ordered[i].Version != i + 1)
                throw new InvalidOperationException("Migration versions must be contiguous and start at 1.");
        }

        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL";
        command.ExecuteNonQuery();

        using var transaction = connection.BeginTransaction(deferred: false);
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version";
        var current = (long)command.ExecuteScalar()!;
        if (current > ordered.Length)
            throw new InvalidOperationException($"Database schema version {current} is newer than the supported version {ordered.Length}.");

        if (current < ordered.Length)
        {
            foreach (var (version, sql) in ordered)
            {
                if (version <= current)
                    continue;

                command.CommandText = sql;
                command.ExecuteNonQuery();
            }

            command.CommandText = FormattableString.Invariant($"PRAGMA user_version = {ordered.Length}");
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }
}
