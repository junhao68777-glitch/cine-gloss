using CineGloss.Core.Abstractions;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteLocalGrantStore(SqliteDatabase database) : ILocalGrantStore
{
    public IReadOnlyList<LocalGrant> List()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, kind, system_uri, document_key, display_name, added_utc
            FROM local_grant
            ORDER BY id ASC;
            """;
        var grants = new List<LocalGrant>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            grants.Add(ReadGrant(reader));
        return grants;
    }

    public LocalGrant? Find(long id)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, kind, system_uri, document_key, display_name, added_utc
            FROM local_grant
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadGrant(reader) : null;
    }

    public LocalGrant? FindByDocument(LocalGrantKind kind, string documentKey)
    {
        if (string.IsNullOrEmpty(documentKey))
            return null;
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, kind, system_uri, document_key, display_name, added_utc
            FROM local_grant
            WHERE kind = $kind AND document_key = $key
            ORDER BY id ASC
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$kind", KindText(kind));
        command.Parameters.AddWithValue("$key", documentKey);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadGrant(reader) : null;
    }

    public LocalGrant Add(LocalGrantKind kind, string? systemUri, string? documentKey, string displayName, DateTimeOffset utc)
    {
        var addedMs = utc.ToUnixTimeMilliseconds();
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO local_grant (kind, system_uri, document_key, display_name, added_utc)
            VALUES ($kind, $uri, $key, $name, $added);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$kind", KindText(kind));
        command.Parameters.AddWithValue("$uri", (object?)systemUri ?? DBNull.Value);
        command.Parameters.AddWithValue("$key", (object?)documentKey ?? DBNull.Value);
        command.Parameters.AddWithValue("$name", displayName);
        command.Parameters.AddWithValue("$added", addedMs);
        var id = (long)command.ExecuteScalar()!;
        return new LocalGrant(id, kind, systemUri, documentKey, displayName, DateTimeOffset.FromUnixTimeMilliseconds(addedMs));
    }

    public void Update(long id, string? systemUri, string? documentKey, string displayName)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE local_grant
            SET system_uri = $uri,
                document_key = $key,
                display_name = $name
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$uri", (object?)systemUri ?? DBNull.Value);
        command.Parameters.AddWithValue("$key", (object?)documentKey ?? DBNull.Value);
        command.Parameters.AddWithValue("$name", displayName);
        command.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM local_grant WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<LocalGrant> DeleteUnusedFileGrants()
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);
        var unused = new List<LocalGrant>();
        using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText = """
                SELECT g.id, g.kind, g.system_uri, g.document_key, g.display_name, g.added_utc
                FROM local_grant g
                WHERE g.kind = 'file'
                  AND NOT EXISTS (
                      SELECT 1 FROM media_item m
                      WHERE m.path LIKE ('cinegloss-local://' || g.id || '/%')
                  )
                ORDER BY g.id ASC;
                """;
            using var reader = select.ExecuteReader();
            while (reader.Read())
                unused.Add(ReadGrant(reader));
        }

        if (unused.Count > 0)
        {
            using var delete = connection.CreateCommand();
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM local_grant WHERE id = $id;";
            var idParam = delete.Parameters.Add("$id", SqliteType.Integer);
            foreach (var grant in unused)
            {
                idParam.Value = grant.Id;
                delete.ExecuteNonQuery();
            }
        }

        transaction.Commit();
        return unused;
    }

    private static string KindText(LocalGrantKind kind) => kind == LocalGrantKind.Folder ? "folder" : "file";

    private static LocalGrant ReadGrant(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.GetString(1) == "folder" ? LocalGrantKind.Folder : LocalGrantKind.File,
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetString(3),
        reader.GetString(4),
        DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5)));
}
