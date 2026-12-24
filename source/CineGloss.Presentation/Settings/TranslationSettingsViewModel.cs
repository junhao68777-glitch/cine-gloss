using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Presentation.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Settings;

public sealed partial class TranslationSettingsViewModel(
    ISettingsStore settings,
    ISecretStore secrets,
    ConnectionTester tester,
    IRequestTraceStore traces) : ObservableObject
{
    public string TraceSizeText => TranslationText.TraceSize(traces.TotalBytes());
    public string TraceDirectory => traces.RootDirectory;
    private string? baseUrlError;
    private bool isTesting;
    private string? connectionResultText;

    public IReadOnlyList<SettingOption<ChatProvider>> ProviderOptions { get; } = Array.AsReadOnly(new SettingOption<ChatProvider>[]
    {
        new(ChatProvider.DeepSeek, "DeepSeek"),
        new(ChatProvider.OpenAiCompatible, "兼容 OpenAI 的接口")
    });

    public ChatProvider Provider
    {
        get => settings.Current.Translation.Provider;
        set
        {
            if (value == Provider || !Enum.IsDefined(value))
                return;

            if (value == ChatProvider.DeepSeek)
            {
                UpdateTranslation(ModelProfile.DeepSeekPreset);
            }
            else
            {
                UpdateTranslation(t => t with { Provider = value, ReasoningEffort = null });
            }

            baseUrlError = null;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BaseUrl));
            OnPropertyChanged(nameof(BaseUrlError));
            OnPropertyChanged(nameof(Model));
            OnPropertyChanged(nameof(ModelSuggestions));
            OnPropertyChanged(nameof(ContextTokens));
            OnPropertyChanged(nameof(MaxOutputTokens));
            OnPropertyChanged(nameof(EffortOptions));
            OnPropertyChanged(nameof(ReasoningEffort));
        }
    }

    public string BaseUrl => settings.Current.Translation.BaseUrl;

    public string? BaseUrlError => baseUrlError;

    public void CommitBaseUrl(string text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            baseUrlError = "请填写以 http:// 或 https:// 开头的完整地址";
            OnPropertyChanged(nameof(BaseUrlError));
            return;
        }

        baseUrlError = null;
        UpdateTranslation(t => t with { BaseUrl = trimmed });
        OnPropertyChanged(nameof(BaseUrl));
        OnPropertyChanged(nameof(BaseUrlError));
    }

    public string Model
    {
        get => settings.Current.Translation.Model;
        set
        {
            var trimmed = (value ?? string.Empty).Trim();
            if (trimmed == Model)
                return;
            UpdateTranslation(t => t with { Model = trimmed });
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<string> ModelSuggestions => TranslationModelOptions.Suggestions(Provider);

    public int ContextTokens
    {
        get => settings.Current.Translation.ContextTokens;
        set
        {
            var clamped = Math.Max(4096, value);
            if (clamped == ContextTokens)
                return;
            UpdateTranslation(t => t with
            {
                ContextTokens = clamped,
                MaxOutputTokens = Math.Clamp(t.MaxOutputTokens, 256, clamped)
            });
            OnPropertyChanged();
            OnPropertyChanged(nameof(MaxOutputTokens));
        }
    }

    public int MaxOutputTokens
    {
        get => settings.Current.Translation.MaxOutputTokens;
        set
        {
            var clamped = Math.Clamp(value, 256, ContextTokens);
            if (clamped == MaxOutputTokens)
                return;
            UpdateTranslation(t => t with { MaxOutputTokens = clamped });
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<SettingOption<string?>> EffortOptions => TranslationModelOptions.Efforts(Provider);

    public string? ReasoningEffort
    {
        get => settings.Current.Translation.ReasoningEffort;
        set
        {
            var normalized = TranslationModelOptions.NormalizeEffort(Provider, value);
            if (normalized == ReasoningEffort)
                return;
            UpdateTranslation(t => t with { ReasoningEffort = normalized });
            OnPropertyChanged();
        }
    }

    public bool HasKey => !string.IsNullOrWhiteSpace(secrets.Read(TranslationSecrets.ApiKey));

    public string KeyStatusText => HasKey ? "已配置" : "未配置";

    public void SaveKey(string key)
    {
        var trimmed = (key ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed))
            return;
        secrets.Write(TranslationSecrets.ApiKey, trimmed);
        OnPropertyChanged(nameof(HasKey));
        OnPropertyChanged(nameof(KeyStatusText));
    }

    public void ClearKey()
    {
        secrets.Delete(TranslationSecrets.ApiKey);
        OnPropertyChanged(nameof(HasKey));
        OnPropertyChanged(nameof(KeyStatusText));
    }

    public int FirstBatchSize
    {
        get => settings.Current.Translation.FirstBatchSize;
        set
        {
            var clamped = Math.Clamp(value, 10, 150);
            if (clamped == FirstBatchSize)
                return;
            UpdateTranslation(t => t with { FirstBatchSize = clamped });
            OnPropertyChanged();
        }
    }

    public int BatchSize
    {
        get => settings.Current.Translation.BatchSize;
        set
        {
            var clamped = Math.Clamp(value, 20, 400);
            if (clamped == BatchSize)
                return;
            UpdateTranslation(t => t with { BatchSize = clamped });
            OnPropertyChanged();
        }
    }

    public int ContextCues
    {
        get => settings.Current.Translation.ContextCues;
        set
        {
            var clamped = Math.Clamp(value, 0, 30);
            if (clamped == ContextCues)
                return;
            UpdateTranslation(t => t with { ContextCues = clamped });
            OnPropertyChanged();
        }
    }

    public bool IsTesting
    {
        get => isTesting;
        private set => SetProperty(ref isTesting, value);
    }

    public string? ConnectionResultText
    {
        get => connectionResultText;
        private set => SetProperty(ref connectionResultText, value);
    }

    public async Task TestConnectionAsync(CancellationToken ct)
    {
        if (IsTesting)
            return;

        var profile = ModelProfile.TryCreate(settings.Current.Translation);
        if (profile is null)
        {
            ConnectionResultText = "连接失败：配置错误：请检查接口地址和模型名";
            return;
        }

        IsTesting = true;
        ConnectionResultText = null;
        try
        {
            var result = await tester.TestAsync(profile, ct);
            ConnectionResultText = TranslationText.ConnectionResult(result);
        }
        finally
        {
            IsTesting = false;
        }
    }

    public bool WebSearch
    {
        get => settings.Current.Translation.WebSearch;
        set
        {
            if (value != WebSearch && Provider == ChatProvider.DeepSeek)
                UpdateTranslation(t => t with { WebSearch = value });
        }
    }

    public bool WifiOnly
    {
        get => settings.Current.Translation.WifiOnly;
        set
        {
            if (value != WifiOnly)
            {
                UpdateTranslation(t => t with { WifiOnly = value });
                OnPropertyChanged();
            }
        }
    }

    private void UpdateTranslation(Func<TranslationSettings, TranslationSettings> change) =>
        settings.Update(current => current with { Translation = change(current.Translation) });
}
