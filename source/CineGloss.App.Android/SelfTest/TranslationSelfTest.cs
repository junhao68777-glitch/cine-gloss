#if CINEGLOSS_SELFTEST
using System.Text.Json;
using CineGloss.App.Android.Playback;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Infrastructure.Storage;

namespace CineGloss.App.Android.SelfTest;

internal static class TranslationSelfTest
{
    public const string TestKey = "cg-selftest-key";
    public const string TestModel = "slow-chat";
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
            if (!string.IsNullOrEmpty(existingKey) && !string.Equals(existingKey, TestKey, StringComparison.Ordinal))
            {
                log.Write("ai.selftest", "result=refused");
                return;
            }

            if (!File.Exists(backupPath))
            {
                var backup = new SavedAiSettings(settings.Current.Translation, !string.IsNullOrEmpty(existingKey));
                File.WriteAllText(backupPath, JsonSerializer.Serialize(backup));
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
            secrets.Write(TranslationSecrets.ApiKey, TestKey);
            log.Write("ai.selftest", FormattableString.Invariant($"result=set batch={batch}"));
            return;
        }

        if (string.Equals(action, "restore", StringComparison.OrdinalIgnoreCase))
        {
            if (File.Exists(backupPath))
            {
                var saved = JsonSerializer.Deserialize<SavedAiSettings>(File.ReadAllText(backupPath));
                if (saved is not null)
                    settings.Update(current => current with { Translation = saved.Translation });
                File.Delete(backupPath);
            }

            var currentKey = secrets.Read(TranslationSecrets.ApiKey);
            if (string.Equals(currentKey, TestKey, StringComparison.Ordinal))
                secrets.Delete(TranslationSecrets.ApiKey);

            log.Write("ai.selftest", "result=restored");
        }
    }

    public static async Task RunTranslateCommandAsync(AppServices services, string action, CancellationToken ct)
    {
        var log = services.Get<IAppLog>();
        var queue = services.Get<TranslationQueue>();
        var host = services.Get<PlayerHost>();

        if (string.Equals(action, "stopall", StringComparison.OrdinalIgnoreCase))
        {
            queue.StopAll();
            log.Write("translation.selftest", "action=stopall");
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

    private sealed record SavedAiSettings(TranslationSettings Translation, bool HadKey);
}
#endif
