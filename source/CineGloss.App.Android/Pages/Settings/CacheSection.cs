using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Pages.Settings;

/// <summary>Translated videos, one row per subtitle track. Database work stays off the UI thread.</summary>
internal sealed class CacheSection : LinearLayout
{
    // One read or delete at a time, also across a page rebuilt while a delete is still running.
    private static readonly SemaphoreSlim Work = new(1, 1);

    private readonly CacheSettingsViewModel model;
    private readonly TranslationStatusCache statuses;
    private readonly TranslationQueue queue;
    private readonly IUiDispatcher dispatcher;
    private readonly ITimerFactory timers;
    private readonly Action<CacheSection, CacheDeletePrompt> confirm;
    private ReloadThrottle? throttle;
    private (string Summary, CacheVideoItem[] Items)? shown;
    private bool attached;
    private bool preparing;

    public CacheSection(Context context, CacheSettingsViewModel model, TranslationStatusCache statuses,
        TranslationQueue queue, IUiDispatcher dispatcher, ITimerFactory timers,
        Action<CacheSection, CacheDeletePrompt> confirm) : base(context)
    {
        this.model = model;
        this.statuses = statuses;
        this.queue = queue;
        this.dispatcher = dispatcher;
        this.timers = timers;
        this.confirm = confirm;
        Orientation = Orientation.Vertical;
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        attached = true;
        throttle = new ReloadThrottle(timers, TimeSpan.FromSeconds(1), () => _ = ReloadAsync());
        queue.Changed += OnQueueChanged;
        _ = ReloadAsync();
    }

    protected override void OnDetachedFromWindow()
    {
        attached = false;
        queue.Changed -= OnQueueChanged;
        throttle?.Dispose();
        throttle = null;
        base.OnDetachedFromWindow();
    }

    /// <summary>Returns the reason when nothing was deleted. Finishes even if the page is left meanwhile.</summary>
    public async Task<string?> DeleteAsync(CacheDeletePrompt prompt, bool deleteGlossary)
    {
        await Work.WaitAsync();
        try
        {
            var error = await Task.Run(() => model.DeleteAsync(prompt, deleteGlossary, CancellationToken.None));
            if (error is null)
                statuses.Clear();
            return error;
        }
        finally
        {
            Work.Release();
            Render();
        }
    }

    private void OnQueueChanged(object? sender, TranslationChanged e) => dispatcher.Post(() => throttle?.Request());

    private async Task ReloadAsync()
    {
        await Work.WaitAsync();
        try
        {
            await Task.Run(model.Reload);
        }
        finally
        {
            Work.Release();
        }
        Render();
    }

    private async void Prepare(TranslationJobKey key)
    {
        if (preparing)
            return;
        preparing = true;
        CacheDeletePrompt? prompt;
        await Work.WaitAsync();
        try
        {
            prompt = await Task.Run(() => model.PrepareDelete(key));
        }
        finally
        {
            Work.Release();
            preparing = false;
        }
        if (!attached)
            return;
        if (prompt is null)
            await ReloadAsync();
        else
            confirm(this, prompt);
    }

    private void Render()
    {
        if (!attached)
            return;
        var items = model.Items.ToArray();
        if (shown is { } last && last.Summary == model.SummaryText && last.Items.SequenceEqual(items))
            return;
        shown = (model.SummaryText, items);
        var context = Context!;
        RemoveAllViews();
        var summary = ControlHelpers.Text(context, model.SummaryText, TextRole.FaintCaption);
        TextStyles.ApplyFont(summary, items.Length == 0 ? 14 : 13, 400);
        summary.SetPadding(Dimens.Dp(context, Dimens.Space4), 0, 0, Dimens.Dp(context, Dimens.Space12));
        AddView(summary);
        if (items.Length == 0)
            return;

        var group = new SettingsGroup(context);
        foreach (var item in items)
        {
            var delete = new PillButton(context) { Label = "删除缓存", Tone = ButtonTone.Secondary, Compact = true };
            delete.Click += (_, _) => Prepare(item.Key);
            group.AddRow(item.Title, item.StatusText, delete, null);
        }
        AddView(group, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }
}
