#if CINEGLOSS_SELFTEST
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace CineGloss.App.Android.SelfTest;

internal static class TmdbSelfTest
{
    public const string TestKey = "cg-selftest-tmdb-key";
    private const string KeyBackupName = "tmdb.key.selftest-backup";
    private const string FakeOrigin = "http://127.0.0.1:8098";

    public static HttpMessageHandler WrapHandler(HttpMessageHandler inner, ISecretStore secrets) =>
        new RedirectHandler(inner, secrets);

    public static void ApplyCommand(AppServices services, string action)
    {
        var log = services.Get<IAppLog>();
        var secrets = services.Get<ISecretStore>();
        var metadata = services.Get<MetadataService>();

        if (string.Equals(action, "set", StringComparison.OrdinalIgnoreCase))
        {
            var existingKey = secrets.Read(MetadataSecrets.TmdbKey);
            var existingBackup = secrets.Read(KeyBackupName);
            var hasBackup = !string.IsNullOrEmpty(existingBackup);

            if (!hasBackup && !string.IsNullOrEmpty(existingKey) &&
                !string.Equals(existingKey, TestKey, StringComparison.Ordinal))
            {
                secrets.Write(KeyBackupName, existingKey);
                var verify = secrets.Read(KeyBackupName);
                if (!string.Equals(verify, existingKey, StringComparison.Ordinal))
                {
                    log.Write("tmdb.selftest", "result=backup_failed");
                    return;
                }
                hasBackup = true;
            }

            secrets.Write(MetadataSecrets.TmdbKey, TestKey);
            metadata.KeyChanged();
            log.Write("tmdb.selftest", FormattableString.Invariant($"result=set key_backup={(hasBackup ? 1 : 0)}"));
            return;
        }

        if (string.Equals(action, "restore", StringComparison.OrdinalIgnoreCase))
        {
            var keyRestored = false;
            var backupKey = secrets.Read(KeyBackupName);
            if (!string.IsNullOrEmpty(backupKey))
            {
                secrets.Write(MetadataSecrets.TmdbKey, backupKey);
                var verify = secrets.Read(MetadataSecrets.TmdbKey);
                if (!string.Equals(verify, backupKey, StringComparison.Ordinal))
                {
                    log.Write("tmdb.selftest", "result=restore_key_failed");
                    return;
                }
                secrets.Delete(KeyBackupName);
                keyRestored = true;
            }
            else
            {
                var currentKey = secrets.Read(MetadataSecrets.TmdbKey);
                if (string.Equals(currentKey, TestKey, StringComparison.Ordinal))
                    secrets.Delete(MetadataSecrets.TmdbKey);
            }

            var resetTitles = ResetSelfTestMetadata(
                services.Get<SqliteDatabase>(),
                services.Get<AppDataPaths>().PostersDirectory);
            services.Get<LibraryChanges>().Notify();
            log.Write("tmdb.selftest",
                FormattableString.Invariant($"result=restored key_restored={(keyRestored ? 1 : 0)} titles={resetTitles}"));
        }
    }

    private static int ResetSelfTestMetadata(SqliteDatabase database, string postersDirectory)
    {
        var titleIds = new List<long>();
        var filesToDelete = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using (var conn = database.OpenConnection())
        using (var tx = conn.BeginTransaction())
        {
            using (var select = conn.CreateCommand())
            {
                select.Transaction = tx;
                select.CommandText = """
                    SELECT id, poster_file, backdrop_file, logo_file
                    FROM library_title
                    WHERE source = 'local' AND overview LIKE '[selftest]%';
                    """;
                using var reader = select.ExecuteReader();
                while (reader.Read())
                {
                    titleIds.Add(reader.GetInt64(0));
                    for (var i = 1; i <= 3; i++)
                    {
                        if (!reader.IsDBNull(i))
                            filesToDelete.Add(reader.GetString(i));
                    }
                }
            }

            if (titleIds.Count > 0)
            {
                using var deleteEpisodes = conn.CreateCommand();
                deleteEpisodes.Transaction = tx;
                deleteEpisodes.CommandText = "DELETE FROM library_episode_name WHERE title_id = $id;";
                var epParam = deleteEpisodes.Parameters.Add("$id", SqliteType.Integer);

                using var resetTitle = conn.CreateCommand();
                resetTitle.Transaction = tx;
                resetTitle.CommandText = """
                    UPDATE library_title
                    SET tmdb_id = NULL,
                        metadata_state = 'pending',
                        metadata_version = NULL,
                        metadata_utc = NULL,
                        is_manual = 0,
                        display_title = NULL,
                        original_title = NULL,
                        overview = NULL,
                        rating = NULL,
                        genres = NULL,
                        release_date = NULL,
                        runtime_minutes = NULL,
                        season_count = NULL,
                        poster_file = NULL,
                        backdrop_file = NULL,
                        logo_file = NULL,
                        characters = NULL,
                        tagline = NULL,
                        tagline_en = NULL,
                        certification = NULL,
                        certification_region = NULL,
                        vote_count = NULL,
                        countries = NULL,
                        directors = NULL,
                        writers = NULL,
                        composers = NULL,
                        creators = NULL,
                        cast_members = NULL
                    WHERE id = $id;
                    """;
                var titleParam = resetTitle.Parameters.Add("$id", SqliteType.Integer);

                foreach (var id in titleIds)
                {
                    epParam.Value = id;
                    deleteEpisodes.ExecuteNonQuery();
                    titleParam.Value = id;
                    resetTitle.ExecuteNonQuery();
                }
            }

            tx.Commit();
        }

        foreach (var file in filesToDelete)
        {
            if (string.IsNullOrWhiteSpace(file))
                continue;
            var full = Path.Combine(postersDirectory, file);
            try
            {
                if (File.Exists(full))
                    File.Delete(full);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return titleIds.Count;
    }

    private sealed class RedirectHandler(HttpMessageHandler inner, ISecretStore secrets) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var key = secrets.Read(MetadataSecrets.TmdbKey)?.Trim();
            if (string.Equals(key, TestKey, StringComparison.Ordinal) &&
                request.RequestUri is { } uri &&
                (string.Equals(uri.Host, "api.themoviedb.org", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(uri.Host, "image.tmdb.org", StringComparison.OrdinalIgnoreCase)))
            {
                var builder = new UriBuilder(uri)
                {
                    Scheme = "http",
                    Host = "127.0.0.1",
                    Port = 8098
                };
                request.RequestUri = builder.Uri;
            }
            return base.SendAsync(request, cancellationToken);
        }
    }
}
#endif
