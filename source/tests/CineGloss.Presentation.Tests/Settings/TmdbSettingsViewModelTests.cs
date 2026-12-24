using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Presentation.Settings;
using Xunit;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class TmdbSettingsViewModelTests
{
    [Theory]
    [InlineData("连接成功", TmdbTestState.Ready, "可用")]
    [InlineData("Key 无效", TmdbTestState.Failed, "Key 无效")]
    [InlineData("无法连接 TMDB", TmdbTestState.Failed, "无法连接 TMDB")]
    public async Task Test_result_shows_ready_or_the_error(string serviceResult, TmdbTestState expectedState, string expectedText)
    {
        var secrets = new MemorySecretStore();
        var metadata = new FakeMetadataService { TestResult = serviceResult };
        var vm = new TmdbSettingsViewModel(secrets, metadata);
        vm.SaveKey("  test-key  ");

        Assert.True(vm.HasKey);
        Assert.Equal("已配置", vm.KeyStatusText);
        Assert.Equal(1, metadata.KeyChangedCalls);

        await vm.TestAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expectedState, vm.TestState);
        Assert.Equal(expectedText, vm.TestText);
    }

    [Fact]
    public async Task Changing_the_key_drops_the_test_result()
    {
        var secrets = new MemorySecretStore();
        var pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var metadata = new FakeMetadataService { TestHandler = _ => pending.Task };
        var vm = new TmdbSettingsViewModel(secrets, metadata);
        vm.SaveKey("first-key");

        var testTask = vm.TestAsync(TestContext.Current.CancellationToken);
        Assert.Equal(TmdbTestState.Testing, vm.TestState);

        vm.SaveKey("second-key");
        Assert.Equal(TmdbTestState.Idle, vm.TestState);
        Assert.Equal("用这个 Key 请求一次 TMDB，检查是否可用", vm.TestText);

        pending.SetResult("连接成功");
        await testTask;
        Assert.Equal(TmdbTestState.Idle, vm.TestState);
        Assert.Equal("用这个 Key 请求一次 TMDB，检查是否可用", vm.TestText);

        metadata.TestHandler = _ => Task.FromResult("连接成功");
        await vm.TestAsync(TestContext.Current.CancellationToken);
        Assert.Equal(TmdbTestState.Ready, vm.TestState);

        vm.ClearKey();
        Assert.False(vm.HasKey);
        Assert.Equal("未配置", vm.KeyStatusText);
        Assert.Equal(TmdbTestState.Idle, vm.TestState);
        Assert.Equal("用这个 Key 请求一次 TMDB，检查是否可用", vm.TestText);
    }

    private sealed class MemorySecretStore : ISecretStore
    {
        private readonly Dictionary<string, string> values = new(StringComparer.Ordinal);
        public string? Read(string key) => values.GetValueOrDefault(key);
        public void Write(string key, string value) => values[key] = value;
        public void Delete(string key) => values.Remove(key);
    }

    private sealed class FakeMetadataService : IMetadataService
    {
        public bool IsConfigured => true;
        public int KeyChangedCalls { get; private set; }
        public string TestResult { get; set; } = "连接成功";
        public Func<CancellationToken, Task<string>>? TestHandler { get; set; }

        public void KeyChanged() => KeyChangedCalls++;

        public Task<IReadOnlyList<MetadataCandidate>> SearchCandidatesAsync(MediaKind kind, string query, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MetadataCandidate>>([]);

        public Task RematchAsync(long titleId, MetadataCandidate candidate, CancellationToken ct) =>
            Task.CompletedTask;

        public Task<string> TestConnectionAsync(CancellationToken ct) =>
            TestHandler is not null ? TestHandler(ct) : Task.FromResult(TestResult);
    }
}
