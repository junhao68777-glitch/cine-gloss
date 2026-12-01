using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Tests.Fakes;
using Xunit;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class TranslationSettingsViewModelTests
{
    private static (TranslationSettingsViewModel Vm, MemorySettings Settings, MemorySecretStore Secrets, FakeChatTransport Transport) Create(
        MemoryRequestTraceStore? traces = null)
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        var transport = new FakeChatTransport();
        var ticks = 0L;
        var tester = new ConnectionTester(transport, () => ticks += 100);
        return (new TranslationSettingsViewModel(settings, secrets, tester, traces ?? new MemoryRequestTraceStore()), settings, secrets, transport);
    }

    [Fact]
    public void Switching_to_deepseek_applies_preset()
    {
        var (vm, settings, _, _) = Create();
        vm.Provider = ChatProvider.OpenAiCompatible;
        vm.CommitBaseUrl("http://localhost:8080/v1");
        vm.Model = "custom";
        vm.BatchSize = 99;

        vm.Provider = ChatProvider.DeepSeek;

        var t = settings.Current.Translation;
        Assert.Equal(ChatProvider.DeepSeek, t.Provider);
        Assert.Equal("https://api.deepseek.com", t.BaseUrl);
        Assert.Equal("deepseek-flash", t.Model);
        Assert.Equal(1_000_000, t.ContextTokens);
        Assert.Equal(393_216, t.MaxOutputTokens);
        Assert.Equal("none", t.ReasoningEffort);
        Assert.Equal(99, t.BatchSize);
    }

    [Fact]
    public void Switching_to_compatible_resets_effort_to_default()
    {
        var (vm, settings, _, _) = Create();
        Assert.Equal("none", settings.Current.Translation.ReasoningEffort);

        vm.Provider = ChatProvider.OpenAiCompatible;

        Assert.Null(settings.Current.Translation.ReasoningEffort);
        Assert.Null(vm.ReasoningEffort);
    }

    [Fact]
    public void Effort_options_follow_provider()
    {
        var (vm, _, _, _) = Create();
        Assert.Equal(["跟随服务默认", "none", "low", "high", "max"], vm.EffortOptions.Select(o => o.Label).ToArray());

        vm.Provider = ChatProvider.OpenAiCompatible;
        Assert.Equal(["跟随服务默认", "none", "low", "medium", "high"], vm.EffortOptions.Select(o => o.Label).ToArray());
    }

    [Fact]
    public void Invalid_base_url_is_not_saved()
    {
        var (vm, settings, _, _) = Create();
        var before = settings.Current.Translation.BaseUrl;

        vm.CommitBaseUrl("api.x.com");

        Assert.Equal("请填写以 http:// 或 https:// 开头的完整地址", vm.BaseUrlError);
        Assert.Equal(before, settings.Current.Translation.BaseUrl);
    }

    [Fact]
    public void Save_key_writes_secret_only()
    {
        var (vm, settings, secrets, _) = Create();
        Assert.False(vm.HasKey);
        Assert.Equal("未配置", vm.KeyStatusText);

        vm.SaveKey("sk-secret-value-123");

        Assert.True(vm.HasKey);
        Assert.Equal("已配置", vm.KeyStatusText);
        Assert.Equal("sk-secret-value-123", secrets.Read(TranslationSecrets.ApiKey));
        Assert.DoesNotContain("sk-secret-value-123", JsonSerializer.Serialize(settings.Current));
    }

    [Fact]
    public void Clear_key_deletes_secret()
    {
        var (vm, _, secrets, _) = Create();
        vm.SaveKey("sk-secret-value-123");
        vm.ClearKey();

        Assert.False(vm.HasKey);
        Assert.Equal("未配置", vm.KeyStatusText);
        Assert.Null(secrets.Read(TranslationSecrets.ApiKey));
    }

    [Fact]
    public async Task Test_connection_shows_failure_text()
    {
        var (vm, _, _, transport) = Create();
        transport.EnqueueError(ChatErrorKind.InsufficientBalance, 402);

        await vm.TestConnectionAsync(TestContext.Current.CancellationToken);

        Assert.Equal("连接失败：配置错误：账户余额不足（HTTP 402）", vm.ConnectionResultText);
    }

    [Fact]
    public void Trace_size_text()
    {
        var traces = new MemoryRequestTraceStore();
        var (vm, _, _, _) = Create(traces);

        traces.TotalBytesValue = 0;
        Assert.Equal("暂无记录", vm.TraceSizeText);

        traces.TotalBytesValue = 524_288;
        Assert.Equal("共 512 KB", vm.TraceSizeText);

        traces.TotalBytesValue = 13_002_342;
        Assert.Equal("共 12.4 MB", vm.TraceSizeText);
    }
}
