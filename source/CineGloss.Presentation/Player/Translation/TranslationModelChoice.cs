using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Player.Translation;

/// <summary>
/// Model and reasoning-effort picker on the translation panel. It edits the same settings as the settings page;
/// while any translation job is active the choice is locked so one episode is never translated by two configurations.
/// </summary>
public sealed partial class TranslationModelChoice : ObservableObject, IDisposable
{
    public const string LockedHint = "翻译进行中，停止后才能更换";
    public const string IdleHint = "与设置页同一份设置，下次开始翻译时生效";
    public const string LoadingHint = "正在获取模型列表…";
    public const string LoadFailedHint = "没取到模型列表，可直接输入模型名";

    private readonly ISettingsStore settings;
    private readonly TranslationQueue queue;
    private readonly IModelCatalog catalog;
    private readonly IUiDispatcher dispatcher;
    private IReadOnlyList<string> fetched = [];
    private string? fetchedFor;
    private bool loading;
    private bool loadFailed;
    private bool disposed;
    private bool lastLocked;
    private (ChatProvider, string, string, string?) lastShown;

    public TranslationModelChoice(ISettingsStore settings, TranslationQueue queue, IModelCatalog catalog, IUiDispatcher dispatcher)
    {
        this.settings = settings;
        this.queue = queue;
        this.catalog = catalog;
        this.dispatcher = dispatcher;
        lastLocked = IsLocked;
        lastShown = (Current.Provider, Current.BaseUrl, Current.Model, Current.ReasoningEffort);
        settings.Changed += OnSettingsChanged;
        queue.Changed += OnQueueChanged;
    }

    private TranslationSettings Current => settings.Current.Translation;

    public string Model => Current.Model;

    public IReadOnlyList<string> ModelOptions
    {
        get
        {
            var list = new List<string>();
            void Add(string value)
            {
                if (!string.IsNullOrWhiteSpace(value) && !list.Contains(value, StringComparer.Ordinal))
                    list.Add(value);
            }
            Add(Current.Model);
            foreach (var s in TranslationModelOptions.Suggestions(Current.Provider))
                Add(s);
            if (fetchedFor == CatalogKey())
            {
                foreach (var s in fetched)
                    Add(s);
            }
            return list;
        }
    }

    public IReadOnlyList<SettingOption<string?>> EffortOptions => TranslationModelOptions.Efforts(Current.Provider);

    public string? ReasoningEffort => Current.ReasoningEffort;

    public bool IsLocked => queue.ActiveJobs.Count > 0;

    public string HintText => IsLocked ? LockedHint
        : loading ? LoadingHint
        : loadFailed ? LoadFailedHint
        : IdleHint;

    public string? ModelMenuNote => loading ? LoadingHint
        : loadFailed ? LoadFailedHint
        : fetchedFor == CatalogKey() ? $"从服务读取到 {fetched.Count} 个模型 · 也可以直接输入"
        : null;

    public void SetModel(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (IsLocked || trimmed.Length == 0 || trimmed == Model)
            return;
        settings.Update(s => s with { Translation = s.Translation with { Model = trimmed } });
    }

    public void SetEffort(string? value)
    {
        var normalized = TranslationModelOptions.NormalizeEffort(Current.Provider, value);
        if (IsLocked || normalized == ReasoningEffort)
            return;
        settings.Update(s => s with { Translation = s.Translation with { ReasoningEffort = normalized } });
    }

    /// <summary>Fetches the service's model list once per provider and address; a failed fetch is retried on the next call.</summary>
    public async Task LoadModelsAsync(CancellationToken ct)
    {
        var key = CatalogKey();
        if (loading || fetchedFor == key || ModelProfile.TryCreate(Current) is not { } profile)
            return;

        loading = true;
        loadFailed = false;
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(ModelMenuNote));
        try
        {
            var models = await catalog.ListModelsAsync(profile, ct);
            if (disposed)
                return;
            fetched = models;
            fetchedFor = key;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            loadFailed = true;
        }
        finally
        {
            loading = false;
        }

        if (!disposed)
        {
            OnPropertyChanged(nameof(ModelOptions));
            OnPropertyChanged(nameof(HintText));
            OnPropertyChanged(nameof(ModelMenuNote));
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        settings.Changed -= OnSettingsChanged;
        queue.Changed -= OnQueueChanged;
    }

    private string CatalogKey() => $"{Current.Provider}|{Current.BaseUrl}";

    private void OnSettingsChanged(object? sender, EventArgs e) => dispatcher.Post(() =>
    {
        if (disposed)
            return;
        var shown = (Current.Provider, Current.BaseUrl, Current.Model, Current.ReasoningEffort);
        if (shown == lastShown)
            return;
        lastShown = shown;
        OnPropertyChanged(nameof(Model));
        OnPropertyChanged(nameof(ModelOptions));
        OnPropertyChanged(nameof(EffortOptions));
        OnPropertyChanged(nameof(ReasoningEffort));
        OnPropertyChanged(nameof(ModelMenuNote));
    });

    private void OnQueueChanged(object? sender, TranslationChanged e) => dispatcher.Post(() =>
    {
        if (disposed || IsLocked == lastLocked)
            return;
        lastLocked = IsLocked;
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(HintText));
    });
}
