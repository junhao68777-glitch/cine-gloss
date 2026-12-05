using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Validation;
using CineGloss.Infrastructure.Lexicon;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Subtitles;
using CineGloss.Infrastructure.Threading;
using CineGloss.Infrastructure.Translation;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Translation;

public sealed class RealTranslationTrial
{
    private static readonly Dictionary<string, (string Model, string Effort)> AllVariants = new(StringComparer.OrdinalIgnoreCase)
    {
        ["flash-low"] = ("deepseek-flash", "low"),
        ["flash-none"] = ("deepseek-flash", "none"),
        ["flash-high"] = ("deepseek-flash", "high"),
        ["pro-low"] = ("deepseek-v4-pro", "low")
    };

    private static readonly JsonSerializerOptions PrettyJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    [Fact(Explicit = true)]
    public async Task Run_variants()
    {
        var mkvPath = Environment.GetEnvironmentVariable("CINEGLOSS_REAL_MKV");
        var depsDir = Environment.GetEnvironmentVariable("CINEGLOSS_DEPS_DIR");
        if (string.IsNullOrWhiteSpace(mkvPath) || string.IsNullOrWhiteSpace(depsDir))
            Assert.Skip("CINEGLOSS_REAL_MKV or CINEGLOSS_DEPS_DIR is not set.");

        var dictPath = Path.Combine(depsDir, "dict", "dict.db");
        Assert.True(File.Exists(dictPath), $"dict.db not found at {dictPath}");

        var secrets = new UserCredentialReader();
        Assert.False(string.IsNullOrWhiteSpace(secrets.Read(TranslationSecrets.ApiKey)),
            "DeepSeek API key not found in Windows Credential Manager (CineGloss/ai/default).");

        var ct = TestContext.Current.CancellationToken;
        var video = new LocalFileVideoSourceFactory().TryCreate(mkvPath);
        Assert.NotNull(video);

        var source = new LocalSubtitleSource(video);
        var tracks = await source.ListTracksAsync(ct);
        var englishTrackIds = tracks
            .Where(static t => t.Format != SubtitleFormat.Graphic &&
                               SubtitleLanguage.IsEnglishOrUnknown(t.Language) &&
                               !SubtitleTrackScorer.LooksForced(t))
            .Select(static t => t.Id)
            .ToArray();
        Assert.NotEmpty(englishTrackIds);

        var read = await source.ReadCuesAsync(englishTrackIds, null, ct);
        var counts = read.Cues.ToDictionary(static kv => kv.Key, static kv => kv.Value.Count);
        var chosenId = SubtitleTrackScorer.Choose(tracks, counts);
        Assert.NotNull(chosenId);

        var fullCues = read.Cues[chosenId];
        var cues = fullCues.Take(340).Select((c, i) => c with { Index = i }).ToArray();
        var sourceHash = ComputeSourceHash(cues);

        var selectedNames = (Environment.GetEnvironmentVariable("CINEGLOSS_TRIAL_VARIANTS") ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var variantsToRun = selectedNames.Length > 0
            ? selectedNames
            : ["flash-low", "flash-none", "flash-high", "pro-low"];

        var outRoot = Path.Combine(TestPaths.RepoRoot, "tmp", "m4-trial");
        Directory.CreateDirectory(outRoot);

        foreach (var variant in variantsToRun)
        {
            Assert.True(AllVariants.TryGetValue(variant, out var spec), $"Unknown variant: {variant}");
            await RunSingleVariantAsync(variant, spec.Model, spec.Effort, chosenId, cues, sourceHash, dictPath, secrets, outRoot, ct);
        }
    }

    private static async Task RunSingleVariantAsync(
        string variant,
        string model,
        string effort,
        string trackId,
        Cue[] cues,
        string sourceHash,
        string dictPath,
        ISecretStore secrets,
        string outRoot,
        CancellationToken ct)
    {
        var tempDir = TestPaths.NewTempDirectory();
        var logsDir = Path.Combine(outRoot, "logs", variant);
        if (Directory.Exists(logsDir))
            Directory.Delete(logsDir, recursive: true);
        Directory.CreateDirectory(logsDir);

        try
        {
            var clock = new SystemClock();
            var log = new FileAppLog(logsDir, clock);
            var db = new SqliteDatabase(Path.Combine(tempDir, "cinegloss.db"));
            var mediaRepo = new SqliteMediaItemRepository(db);
            var media = mediaRepo.GetOrAdd(new Core.Playback.VideoIdentity(Path.Combine(tempDir, "trial.mkv"), 1, clock.UtcNow));
            var store = new SqliteTranslationStore(db);

            using var lexStore = SqliteLexiconStore.TryOpen(dictPath, log);
            Assert.NotNull(lexStore);
            var lexicon = new StoreLexicon(lexStore);

            var settings = new JsonSettingsStore(Path.Combine(tempDir, "settings.json"));
            settings.Update(s => s with
            {
                Translation = s.Translation with
                {
                    Provider = ChatProvider.DeepSeek,
                    BaseUrl = "https://api.deepseek.com",
                    Model = model,
                    ReasoningEffort = effort
                }
            });

            using var transport = new HttpChatTransport(HttpChatTransport.CreateHandler(), secrets, HttpChatTransportOptions.Default);
            using var queue = new TranslationQueue(
                transport, store, () => lexicon, settings, secrets, new TaskDelay(), clock, log, () => Random.Shared.NextDouble());

            var doneTcs = new TaskCompletionSource<JobSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Changed += (_, e) =>
            {
                if (e.MediaId != media.Id) return;
                var snap = queue.Snapshot(new TranslationJobKey(media.Id, trackId));
                if (snap is not null && snap.State is JobState.Completed or JobState.CompletedWithFailures or JobState.ConfigurationError or JobState.Stopped)
                    doneTcs.TrySetResult(snap);
            };

            queue.Start(new TranslationJobRequest(media.Id, "Trial", trackId, cues, sourceHash, 0, Retranslate: false));

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromMinutes(20));
            var finalSnap = await doneTcs.Task.WaitAsync(timeoutCts.Token);

            var display = queue.Display(sourceHash, "");
            var results = display.Results;

            var batchRows = finalSnap.Rows.Where(r => r.Kind == TranslationRowKind.Batch).ToArray();
            var allUsages = batchRows.SelectMany(r => r.Usage).ToArray();
            var allFailures = batchRows.SelectMany(r => r.Failures).ToArray();

            var truncations = allFailures.Count(f => f.Kind is BatchFailureKind.Truncated or BatchFailureKind.TruncatedSingle);
            var repairs = allUsages.Count(u => u.IsRepair);
            var wholeRetries = allUsages.Count(u => !u.IsRepair && u.Attempt > 1);
            var firstAttemptInvalid = allFailures.Where(f => f.Attempt == 1 && f.Kind == BatchFailureKind.Validation).Sum(f => f.Cues.Count);
            var finalFailed = cues.Count(c => !results.ContainsKey(c.Index));

            var totalIn = allUsages.Sum(u => u.Usage?.PromptTokens ?? 0);
            var totalOut = allUsages.Sum(u => u.Usage?.CompletionTokens ?? 0);
            var totalReasoning = allUsages.Sum(u => u.Usage?.ReasoningTokens ?? 0);
            var totalCacheHit = allUsages.Sum(u => u.Usage?.CacheHitTokens ?? 0);
            var maxReasoning = allUsages.Select(u => u.Usage?.ReasoningTokens ?? 0).DefaultIfEmpty(0).Max();

            var nonPassthroughCues = cues.Where(c => !TranslationItems.IsPassthrough(c.Text)).ToArray();
            var nonReasoningOut = Math.Max(0, totalOut - totalReasoning);
            var avgNonReasoningPerCue = nonPassthroughCues.Length > 0 ? (double)nonReasoningOut / nonPassthroughCues.Length : 0;

            var totalGlosses = 0;
            var capHitCues = 0;
            var unlistedTotal = 0;
            var unlistedWithGloss = 0;
            var itemsById = new Dictionary<int, TranslationItem>(cues.Length);
            foreach (var cue in cues)
            {
                var item = TranslationItems.Create(cue, lexicon);
                itemsById[cue.Index] = item;
                if (results.TryGetValue(cue.Index, out var res))
                {
                    totalGlosses += res.Glosses.Count;
                    if (res.Glosses.Count >= GlossFilter.MaxPerCue)
                        capHitCues++;
                    foreach (var u in item.Unlisted)
                    {
                        unlistedTotal++;
                        if (res.Glosses.Any(g => g.Term.Contains(u, StringComparison.OrdinalIgnoreCase)))
                            unlistedWithGloss++;
                    }
                }
            }

            var avgGlosses = results.Count > 0 ? (double)totalGlosses / results.Count : 0;

            var stats = new
            {
                variant,
                model,
                effort,
                state = finalSnap.State.ToString(),
                cues = cues.Length,
                nonPassthroughCues = nonPassthroughCues.Length,
                batches = batchRows.Length,
                requests = allUsages.Length,
                truncations,
                repairs,
                wholeRetries,
                finalFailed,
                firstAttemptInvalid,
                inputTokens = totalIn,
                outputTokens = totalOut,
                reasoningTokens = totalReasoning,
                cacheHitTokens = totalCacheHit,
                maxReasoningPerRequest = maxReasoning,
                elapsedSeconds = Math.Round(finalSnap.Elapsed.TotalSeconds, 2),
                avgNonReasoningOutputPerCue = Math.Round(avgNonReasoningPerCue, 2),
                avgKeptGlossesPerCue = Math.Round(avgGlosses, 2),
                glossCapHitCues = capHitCues,
                unlistedTotal,
                unlistedWithGloss
            };

            File.WriteAllText(
                Path.Combine(outRoot, $"{variant}.json"),
                JsonSerializer.Serialize(stats, PrettyJson),
                new UTF8Encoding(false));

            var tsv = new StringBuilder();
            tsv.AppendLine("index\toriginal\ttranslation\tglosses\tunlisted");
            for (var k = 0; k < 30; k++)
            {
                var idx = 5 + 11 * k;
                if (idx >= cues.Length) break;
                var cue = cues[idx];
                var item = itemsById[idx];
                results.TryGetValue(idx, out var res);
                var orig = EscapeTsv(cue.Text);
                var trans = EscapeTsv(res?.Translation ?? "");
                var glossText = res is null
                    ? ""
                    : string.Join(';', res.Glosses.Select(g => $"{EscapeTsv(g.Term)}={EscapeTsv(g.Meaning)}"));
                var unlistedText = string.Join(',', item.Unlisted);
                tsv.AppendLine($"{idx}\t{orig}\t{trans}\t{glossText}\t{unlistedText}");
            }

            File.WriteAllText(
                Path.Combine(outRoot, $"{variant}-samples.tsv"),
                tsv.ToString(),
                new UTF8Encoding(false));

            var line = FormattableString.Invariant(
                $"trial variant={variant} cues={cues.Length} failed={finalFailed} seconds={Math.Round(finalSnap.Elapsed.TotalSeconds, 1)}");
            Console.WriteLine(line);
            TestContext.Current.TestOutputHelper?.WriteLine(line);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private static string ComputeSourceHash(IReadOnlyList<Cue> cues)
    {
        var sb = new StringBuilder();
        foreach (var cue in cues)
        {
            sb.Append(cue.Text);
            sb.Append('\0');
        }
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    private static string EscapeTsv(string text) =>
        text.Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\t", " ");

    private sealed class UserCredentialReader : ISecretStore
    {
        private const int CredTypeGeneric = 1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CREDENTIAL
        {
            public uint Flags;
            public uint Type;
            public IntPtr TargetName;
            public IntPtr Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public IntPtr TargetAlias;
            public IntPtr UserName;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredReadW(string target, uint type, uint reservedFlag, out IntPtr credentialPtr);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern void CredFree(IntPtr cred);

        public string? Read(string key)
        {
            if (!CredReadW(key, CredTypeGeneric, 0, out var ptr))
                return null;
            try
            {
                var cred = Marshal.PtrToStructure<CREDENTIAL>(ptr);
                if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0)
                    return string.Empty;
                var bytes = new byte[cred.CredentialBlobSize];
                Marshal.Copy(cred.CredentialBlob, bytes, 0, bytes.Length);
                return Encoding.UTF8.GetString(bytes);
            }
            finally
            {
                CredFree(ptr);
            }
        }

        public void Write(string key, string secret) => throw new NotSupportedException();
        public void Delete(string key) => throw new NotSupportedException();
    }
}
