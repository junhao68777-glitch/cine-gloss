using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Settings;

public enum TmdbTestState { Idle, Testing, Ready, Failed }

public sealed class TmdbSettingsViewModel(ISecretStore secrets, IMetadataService metadata) : ObservableObject
{
    private const string IdleText = "用这个 Key 请求一次 TMDB，检查是否可用";
    private const string TestingText = "正在测试…";

    private TmdbTestState testState = TmdbTestState.Idle;
    private string testText = IdleText;
    private int keyVersion;
    private int testSequence;

    public bool HasKey => !string.IsNullOrWhiteSpace(secrets.Read(MetadataSecrets.TmdbKey));

    public string KeyStatusText => HasKey ? "已配置" : "未配置";

    public TmdbTestState TestState
    {
        get => testState;
        private set => SetProperty(ref testState, value);
    }

    public string TestText
    {
        get => testText;
        private set => SetProperty(ref testText, value);
    }

    public void SaveKey(string key)
    {
        var trimmed = (key ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed))
            return;
        secrets.Write(MetadataSecrets.TmdbKey, trimmed);
        ResetAfterKeyChange();
        metadata.KeyChanged();
    }

    public void ClearKey()
    {
        secrets.Delete(MetadataSecrets.TmdbKey);
        ResetAfterKeyChange();
    }

    public async Task TestAsync(CancellationToken ct = default)
    {
        var version = keyVersion;
        var seq = ++testSequence;
        TestState = TmdbTestState.Testing;
        TestText = TestingText;

        string result;
        try
        {
            result = await metadata.TestConnectionAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            if (version == keyVersion && seq == testSequence)
            {
                TestState = TmdbTestState.Idle;
                TestText = IdleText;
            }
            throw;
        }

        if (version != keyVersion || seq != testSequence)
            return;

        if (string.Equals(result, "连接成功", StringComparison.Ordinal))
        {
            TestState = TmdbTestState.Ready;
            TestText = "可用";
        }
        else
        {
            TestState = TmdbTestState.Failed;
            TestText = string.IsNullOrWhiteSpace(result) ? "无法连接 TMDB" : result;
        }
    }

    private void ResetAfterKeyChange()
    {
        keyVersion++;
        testSequence++;
        OnPropertyChanged(nameof(HasKey));
        OnPropertyChanged(nameof(KeyStatusText));
        TestState = TmdbTestState.Idle;
        TestText = IdleText;
    }
}
