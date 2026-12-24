#if CINEGLOSS_SELFTEST
using System.Text.Json;
using CineGloss.App.Android.Playback;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace CineGloss.App.Android.SelfTest;

internal static class TranslationSelfTest
{
    public const string TestKey = "cg-selftest-key";
    public const string TestModel = "slow-chat";
    private const string KeyBackupName = "ai.key.selftest-backup";
    private const string BackupFileName = "selftest-ai.json";

    public static void ApplyAiCommand(AppServices services, string action, string? url, string? batchText)
    {
        var log = services.Get<IAppLog>();
        var settings = services.Get<ISettingsStore>();
        var secrets = services.Get<ISecretStore>();
        var backupPath = Path.Combine(services.Get<AppDataPaths>().Root, BackupFileName);

        if (string.Equals(action, "set", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                log.Write("ai.selftest", "result=missing_url");
                return;
            }

            var existingKey = secrets.Read(TranslationSecrets.ApiKey);
            var existingBackup = secrets.Read(KeyBackupName);
            var hasBackup = !string.IsNullOrEmpty(existingBackup);

            if (!hasBackup && !string.IsNullOrEmpty(existingKey) &&
                !string.Equals(existingKey, TestKey, StringComparison.Ordinal))
            {
                secrets.Write(KeyBackupName, existingKey);
                var verify = secrets.Read(KeyBackupName);
                if (!string.Equals(verify, existingKey, StringComparison.Ordinal))
                {
                    log.Write("ai.selftest", "result=backup_failed");
                    return;
                }
                hasBackup = true;
            }

            SavedAiSettings saved;
            if (File.Exists(backupPath))
            {
                saved = JsonSerializer.Deserialize<SavedAiSettings>(File.ReadAllText(backupPath))
                    ?? new SavedAiSettings(settings.Current.Translation, !string.IsNullOrEmpty(existingKey), []);
            }
            else
            {
                saved = new SavedAiSettings(settings.Current.Translation, !string.IsNullOrEmpty(existingKey), []);
            }

            var batch = int.TryParse(batchText, out var parsedBatch) && parsedBatch > 0
                ? parsedBatch
                : settings.Current.Translation.BatchSize;

            settings.Update(current => current with
            {
                Translation = current.Translation with
                {
                    Provider = ChatProvider.OpenAiCompatible,
                    BaseUrl = url.Trim(),
                    Model = TestModel,
                    FirstBatchSize = batch,
                    BatchSize = batch,
                    WebSearch = false,
                }
            });

            var fps = new List<string>(saved.Fingerprints ?? []);
            if (ModelProfile.TryCreate(settings.Current.Translation) is { } profile)
            {
                var fp = CacheIdentity.Fingerprint(profile, LexiconSchema.Version);
                if (!fps.Contains(fp, StringComparer.Ordinal))
                    fps.Add(fp);
            }

            saved = saved with { Fingerprints = fps };
            File.WriteAllText(backupPath, JsonSerializer.Serialize(saved));

            secrets.Write(TranslationSecrets.ApiKey, TestKey);
            log.Write("ai.selftest",
                FormattableString.Invariant($"result=set batch={batch} key_backup={(hasBackup ? 1 : 0)}"));
            return;
        }

        if (string.Equals(action, "restore", StringComparison.OrdinalIgnoreCase))
        {
            var keyRestored = false;
            var deletedRevisions = 0;
            SavedAiSettings? saved = null;

            if (File.Exists(backupPath))
            {
                saved = JsonSerializer.Deserialize<SavedAiSettings>(File.ReadAllText(backupPath));
                if (saved is not null)
                    settings.Update(current => current with { Translation = saved.Translation });
            }

            var backupKey = secrets.Read(KeyBackupName);
            if (!string.IsNullOrEmpty(backupKey))
            {
                secrets.Write(TranslationSecrets.ApiKey, backupKey);
                var verify = secrets.Read(TranslationSecrets.ApiKey);
                if (!string.Equals(verify, backupKey, StringComparison.Ordinal))
                {
                    log.Write("ai.selftest", "result=restore_key_failed");
                    return;
                }
                secrets.Delete(KeyBackupName);
                keyRestored = true;
            }
            else
            {
                var currentKey = secrets.Read(TranslationSecrets.ApiKey);
                if (string.Equals(currentKey, TestKey, StringComparison.Ordinal))
                    secrets.Delete(TranslationSecrets.ApiKey);
            }

            if (saved?.Fingerprints is { Count: > 0 } fingerprints)
            {
                deletedRevisions = DeleteRevisionsForFingerprints(
                    services.Get<SqliteDatabase>(),
                    services.Get<SqliteRequestTraceStore>(),
                    fingerprints);
            }

            if (File.Exists(backupPath))
                File.Delete(backupPath);

            log.Write("ai.selftest",
                FormattableString.Invariant($"result=restored key_restored={(keyRestored ? 1 : 0)} revisions={deletedRevisions}"));
        }
    }

    private static int DeleteRevisionsForFingerprints(
        SqliteDatabase database,
        SqliteRequestTraceStore traces,
        IReadOnlyList<string> fingerprints)
    {
        var revIds = new List<long>();
        var deletedRevisions = 0;

        using (var conn = database.OpenConnection())
        using (var tx = conn.BeginTransaction())
        {
            using (var selectCmd = conn.CreateCommand())
            {
                selectCmd.Transaction = tx;
                selectCmd.CommandText = "SELECT id FROM translation_revision WHERE profile_fingerprint = $fp;";
                var fpParam = selectCmd.Parameters.Add("$fp", SqliteType.Text);
                foreach (var fp in fingerprints)
                {
                    if (string.IsNullOrEmpty(fp))
                        continue;
                    fpParam.Value = fp;
                    using var reader = selectCmd.ExecuteReader();
                    while (reader.Read())
                        revIds.Add(reader.GetInt64(0));
                }
            }

            if (revIds.Count > 0)
            {
                using var delCue = conn.CreateCommand();
                delCue.Transaction = tx;
                delCue.CommandText = "DELETE FROM cue_result WHERE revision_id = $id;";
                var cueParam = delCue.Parameters.Add("$id", SqliteType.Integer);

                using var delTrace = conn.CreateCommand();
                delTrace.Transaction = tx;
                delTrace.CommandText = "DELETE FROM request_trace WHERE kind = 'batch' AND revision_id = $id;";
                var traceParam = delTrace.Parameters.Add("$id", SqliteType.Integer);

                using var delRev = conn.CreateCommand();
                delRev.Transaction = tx;
                delRev.CommandText = "DELETE FROM translation_revision WHERE id = $id;";
                var revParam = delRev.Parameters.Add("$id", SqliteType.Integer);

                foreach (var id in revIds.Distinct())
                {
                    cueParam.Value = id;
                    delCue.ExecuteNonQuery();
                    traceParam.Value = id;
                    delTrace.ExecuteNonQuery();
                    revParam.Value = id;
                    deletedRevisions += delRev.ExecuteNonQuery();
                }
            }

            tx.Commit();
        }

        if (revIds.Count > 0)
            traces.DeleteRevisionFolders(revIds.Distinct());

        return deletedRevisions;
    }

    public static async Task RunTranslateCommandAsync(AppServices services, string action, CancellationToken ct)
    {
        var log = services.Get<IAppLog>();
        var queue = services.Get<TranslationQueue>();
        var host = services.Get<PlayerHost>();

        if (string.Equals(action, "timelimit", StringComparison.OrdinalIgnoreCase))
        {
            services.Get<CineGloss.Presentation.Shell.TranslationResultNotifier>().StopForTimeLimit();
            log.Write("translation.selftest", "action=timelimit");
            return;
        }

        if (string.Equals(action, "stopall", StringComparison.OrdinalIgnoreCase))
        {
            queue.StopAll();
            log.Write("translation.selftest", "action=stopall");
            return;
        }

        if (string.Equals(action, "retryfailed", StringComparison.OrdinalIgnoreCase))
        {
            if (host.Translation?.Translations.Key is { } retryKey)
            {
                queue.RetryFailed(retryKey);
                log.Write("translation.selftest", "action=retryfailed result=queued");
            }
            else
            {
                log.Write("translation.selftest", "action=retryfailed result=no_key");
            }
            return;
        }

        if (string.Equals(action, "status", StringComparison.OrdinalIgnoreCase))
        {
            var snap = host.Translation?.Translations.Key is { } key
                ? queue.Snapshot(key)
                : queue.ActiveJobs.FirstOrDefault();
            if (snap is null)
            {
                log.Write("translation.selftest", "state=none done=0 total=0");
            }
            else
            {
                log.Write("translation.selftest",
                    FormattableString.Invariant($"state={snap.State} done={snap.DoneCues} total={snap.TotalCues}"));
            }
            return;
        }

        if (string.Equals(action, "stop", StringComparison.OrdinalIgnoreCase))
        {
            if (host.Translation?.Translations.Key is { } stopKey)
                queue.Stop(stopKey);
            else
                queue.StopAll();
            log.Write("translation.selftest", "action=stop");
            return;
        }

        if (string.Equals(action, "start", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(action, "retranslate", StringComparison.OrdinalIgnoreCase))
        {
            var retranslate = string.Equals(action, "retranslate", StringComparison.OrdinalIgnoreCase);
            for (var i = 0; i < 60 && !ct.IsCancellationRequested; i++)
            {
                var session = host.Translation;
                if (session is not null && session.Translations.Track is { Cues.Count: > 0 })
                {
                    var req = retranslate
                        ? session.Panel.CreateRetranslateRequest()
                        : session.Panel.CreateMainRequest();
                    if (req is null)
                    {
                        log.Write("translation.selftest", $"action={action} result=no_request state={session.Panel.MainAction}");
                        return;
                    }
                    await session.StartAsync(req, searchDecision: false);
                    log.Write("translation.selftest", FormattableString.Invariant($"action={action} result=queued total={req.Cues.Count}"));
                    return;
                }
                await Task.Delay(500, ct);
            }
            log.Write("translation.selftest", $"action={action} result=timeout_waiting_subtitles");
        }
    }

    private sealed record SavedAiSettings(
        TranslationSettings Translation,
        bool HadKey,
        List<string>? Fingerprints = null);
}
#endif
