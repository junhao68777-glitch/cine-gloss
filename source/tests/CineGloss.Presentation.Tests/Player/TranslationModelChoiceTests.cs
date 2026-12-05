using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class TranslationModelChoiceTests
{
    private sealed class FakeCatalog : IModelCatalog
    {
        public int Calls { get; private set; }
        public Exception? Error { get; set; }
        public IReadOnlyList<string> Models { get; set; } = ["deepseek-flash", "deepseek-r9"];

        public Task<IReadOnlyList<string>> ListModelsAsync(ModelProfile profile, CancellationToken ct)
        {
            Calls++;
            return Error is null ? Task.FromResult(Models) : Task.FromException<IReadOnlyList<string>>(Error);
        }
    }

    private static (TranslationModelChoice Choice, TranslationQueue Queue, MemorySettings Settings, FakeCatalog Catalog, FakeChatTransport Transport) Create()
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var transport = new FakeChatTransport();
        var queue = new TranslationQueue(
            transport, new MemoryTranslationStore(), () => null, settings, secrets,
            new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5);
        var catalog = new FakeCatalog();
        return (new TranslationModelChoice(settings, queue, catalog, new ImmediateDispatcher()), queue, settings, catalog, transport);
    }

    private static Cue[] MakeCues(int count) =>
        Enumerable.Range(0, count).Select(i => new Cue(i, TimeSpan.FromSeconds(i * 2), TimeSpan.FromSeconds(i * 2 + 1), $"Line {i}", null)).ToArray();

    [Fact]
    public void Writes_model_and_effort_to_shared_settings()
    {
        var (choice, queue, settings, _, _) = Create();
        using var ownedQueue = queue;
        using var ownedChoice = choice;

        choice.SetModel("  deepseek-v4-pro ");
        choice.SetEffort("high");
        choice.SetEffort("medium");

        Assert.Equal("deepseek-v4-pro", settings.Current.Translation.Model);
        Assert.Null(settings.Current.Translation.ReasoningEffort);
        Assert.False(choice.IsLocked);
        Assert.Equal(TranslationModelChoice.IdleHint, choice.HintText);
    }

    [Fact]
    public void Raises_model_change_only_when_model_or_effort_changes()
    {
        var (choice, queue, settings, _, _) = Create();
        using var ownedQueue = queue;
        using var ownedChoice = choice;
        var raised = new List<string?>();
        choice.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        settings.Update(s => s with { Translation = s.Translation with { BatchSize = s.Translation.BatchSize + 10 } });
        Assert.Empty(raised);

        choice.SetEffort("high");
        Assert.Contains(nameof(TranslationModelChoice.ReasoningEffort), raised);
    }

    [Fact]
    public void Blank_model_text_is_ignored()
    {
        var (choice, queue, settings, _, _) = Create();
        using var ownedQueue = queue;
        using var ownedChoice = choice;
        var before = settings.Current.Translation.Model;

        choice.SetModel("   ");

        Assert.Equal(before, settings.Current.Translation.Model);
    }

    [Fact]
    public async Task Fetched_models_join_the_options_once_per_address()
    {
        var (choice, queue, settings, catalog, _) = Create();
        using var ownedQueue = queue;
        using var ownedChoice = choice;

        await choice.LoadModelsAsync(TestContext.Current.CancellationToken);
        await choice.LoadModelsAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, catalog.Calls);
        Assert.Equal($"从服务读取到 {catalog.Models.Count} 个模型 · 也可以直接输入", choice.ModelMenuNote);
        Assert.Contains("deepseek-r9", choice.ModelOptions);
        Assert.Equal(settings.Current.Translation.Model, choice.ModelOptions[0]);
        Assert.Equal(choice.ModelOptions.Count, choice.ModelOptions.Distinct().Count());

        settings.Update(s => s with { Translation = s.Translation with { BaseUrl = "https://example.test/v1" } });
        Assert.DoesNotContain("deepseek-r9", choice.ModelOptions);
        Assert.Null(choice.ModelMenuNote);
    }

    [Fact]
    public async Task Failed_fetch_shows_hint_and_retries_next_time()
    {
        var (choice, queue, _, catalog, _) = Create();
        using var ownedQueue = queue;
        using var ownedChoice = choice;
        catalog.Error = new ChatTransportException(ChatErrorKind.Network, null, null);

        await choice.LoadModelsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(TranslationModelChoice.LoadFailedHint, choice.HintText);
        Assert.Equal(TranslationModelChoice.LoadFailedHint, choice.ModelMenuNote);

        catalog.Error = null;
        await choice.LoadModelsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, catalog.Calls);
        Assert.Equal(TranslationModelChoice.IdleHint, choice.HintText);
    }

    [Fact]
    public async Task Locked_while_a_job_is_active()
    {
        var (choice, queue, settings, _, transport) = Create();
        using var ownedQueue = queue;
        using var ownedChoice = choice;
        transport.EnqueueHang();
        var locked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        choice.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TranslationModelChoice.IsLocked) && choice.IsLocked)
                locked.TrySetResult();
        };

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
        await locked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var model = settings.Current.Translation.Model;
        choice.SetModel("other-model");
        choice.SetEffort("max");

        Assert.Equal(TranslationModelChoice.LockedHint, choice.HintText);
        Assert.Equal(model, settings.Current.Translation.Model);
        Assert.NotEqual("max", settings.Current.Translation.ReasoningEffort);
    }
}
