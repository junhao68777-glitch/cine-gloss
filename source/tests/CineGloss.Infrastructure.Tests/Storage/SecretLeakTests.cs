using System.Net;
using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Translation;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SecretLeakTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();

    [Fact]
    public async Task Key_is_not_written_to_settings_database_or_logs()
    {
        var key = "sk-leak-" + Guid.NewGuid().ToString("N");
        var settingsPath = Path.Combine(directory, "settings.json");
        var dbPath = Path.Combine(directory, "cinegloss.db");
        var logsDir = Path.Combine(directory, "logs");

        var settings = new JsonSettingsStore(settingsPath);
        _ = new SqliteDatabase(dbPath);
        var log = new FileAppLog(logsDir, new SystemClock());

        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, key);

        var handler = new EchoKey401Handler(key);
        using var transport = new HttpChatTransport(handler, secrets, HttpChatTransportOptions.Default);
        var tester = new ConnectionTester(transport, () => 0);

        var profile = ModelProfile.TryCreate(settings.Current.Translation)!;
        var result = await tester.TestAsync(profile, TestContext.Current.CancellationToken);
        Assert.False(result.Success);
        Assert.Equal(ChatErrorKind.Unauthorized, result.Error);

        settings.Update(s => s with { Translation = s.Translation with { Model = "deepseek-flash" } });
        log.Write("settings.test", "status=401");

        SqliteConnection.ClearAllPools();

        var utf8Key = Encoding.UTF8.GetBytes(key);
        var utf16Key = Encoding.Unicode.GetBytes(key);
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var bytes = File.ReadAllBytes(file);
            Assert.False(ContainsSubsequence(bytes, utf8Key), $"UTF-8 key found in {file}");
            Assert.False(ContainsSubsequence(bytes, utf16Key), $"UTF-16 key found in {file}");
        }
    }

    [Fact]
    public async Task Tmdb_key_is_not_written_to_settings_database_or_logs()
    {
        var key = Guid.NewGuid().ToString("N");
        var settingsPath = Path.Combine(directory, "tmdb-settings.json");
        var dbPath = Path.Combine(directory, "tmdb.db");
        var logsDir = Path.Combine(directory, "tmdb-logs");

        _ = new JsonSettingsStore(settingsPath);
        _ = new SqliteDatabase(dbPath);
        var log = new FileAppLog(logsDir, new SystemClock());
        var secrets = new MemorySecretStore();
        secrets.Write(CineGloss.Core.Library.MetadataSecrets.TmdbKey, key);

        using var provider = new CineGloss.Infrastructure.Metadata.TmdbMetadataProvider(
            new EchoKey401Handler(key), secrets, new CineGloss.Infrastructure.Threading.TaskDelay(), log);
        await Assert.ThrowsAsync<CineGloss.Core.Library.MetadataException>(() =>
            provider.TestAsync(TestContext.Current.CancellationToken));

        SqliteConnection.ClearAllPools();

        var utf8Key = Encoding.UTF8.GetBytes(key);
        var utf16Key = Encoding.Unicode.GetBytes(key);
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var bytes = File.ReadAllBytes(file);
            Assert.False(ContainsSubsequence(bytes, utf8Key), $"UTF-8 TMDB key found in {file}");
            Assert.False(ContainsSubsequence(bytes, utf16Key), $"UTF-16 TMDB key found in {file}");
        }
    }

    private static bool ContainsSubsequence(byte[] haystack, byte[] needle)
    {
        if (needle.Length == 0 || haystack.Length < needle.Length)
            return false;
        return haystack.AsSpan().IndexOf(needle) >= 0;
    }

    private sealed class EchoKey401Handler(string secret) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent($$$"""{"error":{"message":"invalid key {{{secret}}}"}}""", Encoding.UTF8, "application/json")
            });
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
