using System.ComponentModel;
using System.Globalization;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Pages.Settings;
using CineGloss.App.Android.Playback;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Translation.Export;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Player.Translation.Trace;
using Orientation = Android.Widget.Orientation;
using PopupMenuControl = CineGloss.App.Android.Ui.Controls.PopupMenu;

namespace CineGloss.App.Android.Player.Translate;

internal sealed class TranslatePanelView : LinearLayout
{
    private readonly PlayerTranslationSession session;
    private readonly PlayerSubtitles subtitles;
    private readonly ScrollView scroll;
    private readonly LinearLayout unconfiguredBanner;
    private readonly SummaryCard summaryCard;
    private readonly LinearLayout contextCard;
    private readonly ImageView contextChevron;
    private readonly TextView contextChip;
    private readonly LinearLayout contextBody;
    private readonly TextView contextSources;
    private readonly GlossaryWrapLayout glossaryWrap;
    private readonly TextView backgroundText;
    private readonly PillButton contextTraceButton;
    private readonly BatchRows batchRows;
    private readonly TextView emptyBatchText;
    private readonly LinearLayout queueList;
    private readonly TextView emptyQueueText;
    private readonly Dictionary<TranslationJobKey, QueueRowHolder> queueRows = [];
    private readonly PillButton mainButton;
    private readonly PlaybackIconButton moreButton;

    private SeriesContextRecord? renderedContext;
    private string? lastTrackId;
    private bool contextExpanded;
    private bool spoilerRevealed;
    private bool renderPending;
    private bool disposed;
    private bool askingSearchConsent;
    private PopupWindow? popup;
    private Ui.Controls.Dialog? activeDialog;

    public Func<ViewGroup?>? DialogHost { get; set; }
    public Func<double?>? PlayheadProvider { get; set; }
    public Action<string>? ToastRequested { get; set; }
    public Action? TranslationIndicatorChanged { get; set; }
    public event Action<TraceTarget>? TraceRequested;
    public event Action<ExportFile>? ExportRequested;
    public event Action? PermissionRequested;

    public bool HasActivePopup => popup is { IsShowing: true };
    public bool HasActiveDialog => activeDialog is not null;

    public TranslatePanelView(Context context, PlayerTranslationSession session, PlayerSubtitles subtitles, bool tablet) : base(context)
    {
        this.session = session;
        this.subtitles = subtitles;
        Orientation = Orientation.Vertical;

        scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
        var body = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var padH = Dp(14);
        body.SetPadding(padH, Dp(10), padH, Dp(16));

        // 1. Unconfigured banner
        unconfiguredBanner = new LinearLayout(context) { Orientation = Orientation.Horizontal, Visibility = ViewStates.Gone };
        unconfiguredBanner.SetGravity(GravityFlags.CenterVertical);
        var bannerBg = ControlHelpers.Shape(context, Color.Argb(38, 242, 176, 64), 12);
        bannerBg.SetStroke(Dp(1), Color.Argb(90, 242, 176, 64));
        unconfiguredBanner.Background = bannerBg;
        unconfiguredBanner.SetPadding(Dp(12), Dp(10), Dp(10), Dp(10));
        var bannerText = ControlHelpers.Text(context, "还没有配置 AI 接口，无法翻译", TextRole.ButtonSmall);
        bannerText.SetTextColor(Palette.Warning);
        unconfiguredBanner.AddView(bannerText, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
        {
            RightMargin = Dp(8)
        });
        var goSettingsBtn = new PillButton(context) { Label = "去设置", Tone = ButtonTone.Secondary, Compact = true };
        goSettingsBtn.Click += (_, _) => OpenAiSettings();
        unconfiguredBanner.AddView(goSettingsBtn);
        body.AddView(unconfiguredBanner, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            BottomMargin = Dp(10)
        });

        // 2. Summary card (track, reference, status, percent, progress, 4 tiles, model, effort)
        summaryCard = new SummaryCard(context, wideTiles: false);
        summaryCard.TrackBlock.Click += (_, _) => ShowTrackMenu();
        summaryCard.ReferenceBlock.Click += (_, _) => ShowReferenceMenu();
        summaryCard.ModelBlock.Click += (_, _) => ShowModelMenu();
        summaryCard.EffortBlock.Click += (_, _) => ShowEffortMenu();
        body.AddView(summaryCard, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            BottomMargin = Dp(12)
        });

        // 3. Collapsible series context card
        contextCard = new LinearLayout(context) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone };
        contextCard.Background = ControlHelpers.Shape(context, Palette.Fill, 14);
        contextCard.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));

        var ctxHeader = new LinearLayout(context) { Orientation = Orientation.Horizontal, Clickable = true, Focusable = true };
        ctxHeader.SetGravity(GravityFlags.CenterVertical);
        ctxHeader.SetMinimumHeight(Dp(36));
        contextChevron = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        contextChevron.SetImageResource(Resource.Drawable.ic_chev);
        contextChevron.SetColorFilter(Palette.SecondaryText);
        ctxHeader.AddView(contextChevron, new LayoutParams(Dp(16), Dp(16)) { RightMargin = Dp(6) });
        var ctxTitle = ControlHelpers.Text(context, "剧集背景与人名对照表", TextRole.BodyStrong);
        TextStyles.ApplyFont(ctxTitle, 14, 700);
        ctxTitle.SetTextColor(Palette.White);
        ctxHeader.AddView(ctxTitle, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        contextChip = new TextView(context);
        TextStyles.ApplyFont(contextChip, 11.5f, 600);
        contextChip.SetPadding(Dp(8), Dp(3), Dp(8), Dp(3));
        ctxHeader.AddView(contextChip);
        ctxHeader.Click += (_, _) =>
        {
            contextExpanded = !contextExpanded;
            contextChevron.Rotation = contextExpanded ? 90f : 0f;
            if (contextExpanded)
                session.Panel.RefreshContextTrace();
            RenderContext();
        };
        contextCard.AddView(ctxHeader);

        contextBody = new LinearLayout(context) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone };
        contextSources = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(contextSources, 11.5f, 400);
        contextBody.AddView(contextSources, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(8)
        });
        glossaryWrap = new GlossaryWrapLayout(context, Dp(6), Dp(6));
        contextBody.AddView(glossaryWrap, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(8)
        });
        backgroundText = new TextView(context) { Clickable = true, Focusable = true, Visibility = ViewStates.Gone };
        TextStyles.ApplyFont(backgroundText, 12.5f, 400);
        backgroundText.SetLineSpacing(0, 1.35f);
        backgroundText.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
        backgroundText.Background = ControlHelpers.Shape(context, Palette.FillSecondary, 10);
        backgroundText.Click += (_, _) =>
        {
            spoilerRevealed = !spoilerRevealed;
            RenderSpoiler();
        };
        contextBody.AddView(backgroundText, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(8)
        });
        contextTraceButton = new PillButton(context)
        {
            Label = "查看请求与回复",
            Tone = ButtonTone.Secondary,
            Compact = true,
            Visibility = ViewStates.Gone
        };
        contextTraceButton.Click += (_, _) =>
        {
            if (session.Panel.ContextTraceId is { } id)
                TraceRequested?.Invoke(new TraceTarget([id]));
        };
        contextBody.AddView(contextTraceButton, new LayoutParams(ViewGroup.LayoutParams.WrapContent, Dp(34))
        {
            TopMargin = Dp(10)
        });
        contextCard.AddView(contextBody);
        body.AddView(contextCard, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            BottomMargin = Dp(14)
        });

        // 4. Batches
        batchRows = new BatchRows(context, filter => session.Panel.Filter = filter);
        batchRows.TraceRequested += target => TraceRequested?.Invoke(target);
        batchRows.RetryRequested += label =>
        {
            PermissionRequested?.Invoke();
            session.Panel.RetryBatch(label);
        };
        body.AddView(batchRows, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        emptyBatchText = ControlHelpers.Text(context, "没有符合筛选条件的批次", TextRole.FaintCaption);
        emptyBatchText.SetPadding(Dp(4), Dp(8), Dp(4), Dp(8));
        emptyBatchText.Visibility = ViewStates.Gone;
        body.AddView(emptyBatchText);

        // 5. Background tasks card
        var queueCard = new LinearLayout(context) { Orientation = Orientation.Vertical };
        queueCard.Background = ControlHelpers.Shape(context, Palette.Fill, 14);
        queueCard.SetPadding(Dp(14), Dp(12), Dp(14), Dp(12));
        var queueHeader = ControlHelpers.Text(context, "后台任务", TextRole.BodyStrong);
        TextStyles.ApplyFont(queueHeader, 15, 700);
        queueHeader.SetTextColor(Palette.White);
        queueCard.AddView(queueHeader);
        var queueHint = ControlHelpers.Text(context, "退出播放页、锁屏或切到别的应用后继续翻译；从最近任务里划掉时停止，下次启动不自动继续", TextRole.FaintCaption);
        TextStyles.ApplyFont(queueHint, 11.5f, 400);
        queueCard.AddView(queueHint, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(3), BottomMargin = Dp(10)
        });
        emptyQueueText = ControlHelpers.Text(context, "当前没有后台翻译任务", TextRole.FaintCaption);
        queueCard.AddView(emptyQueueText);
        queueList = new LinearLayout(context) { Orientation = Orientation.Vertical };
        queueCard.AddView(queueList);
        body.AddView(queueCard, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(16)
        });

        scroll.AddView(body, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        AddView(scroll, new LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));

        // Fixed bottom bar
        var barDivider = new View(context);
        barDivider.SetBackgroundColor(Palette.Divider);
        AddView(barDivider, new LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(Dimens.Hairline)));

        var bottomBar = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        bottomBar.SetGravity(GravityFlags.CenterVertical);
        bottomBar.SetBackgroundColor(Palette.PanelBackground);
        bottomBar.SetPadding(padH, Dp(10), Dp(8), Dp(tablet ? 12 : 16));

        mainButton = new PillButton(context) { Label = "开始翻译", Tone = ButtonTone.Primary };
        mainButton.Click += async (_, _) => await OnMainActionClickAsync();
        bottomBar.AddView(mainButton, new LayoutParams(0, Dp(44), 1f));

        moreButton = new PlaybackIconButton(context, 44, 22);
        moreButton.Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.CardRadius);
        moreButton.SetIcon(Resource.Drawable.ic_more, "更多");
        moreButton.Click += (_, _) => ShowMoreMenu();
        bottomBar.AddView(moreButton, new LayoutParams(Dp(44), Dp(44)) { LeftMargin = Dp(8) });

        AddView(bottomBar, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        session.Panel.PropertyChanged += OnDependencyChanged;
        session.ModelChoice.PropertyChanged += OnDependencyChanged;
        session.Reference.Changed += OnReferenceChanged;
        subtitles.PropertyChanged += OnDependencyChanged;

        Render();
    }

    public void Refresh()
    {
        if (disposed)
            return;
        session.Panel.Refresh();
        ScheduleRender();
    }

    public void UpdatePlayhead()
    {
        if (disposed)
            return;
        ScheduleRender();
    }

    public bool DismissOverlay()
    {
        if (activeDialog is { } dialog)
        {
            CloseDialog(dialog);
            return true;
        }
        if (popup is { IsShowing: true } window)
        {
            window.Dismiss();
            return true;
        }
        return false;
    }

    public void Release()
    {
        if (disposed)
            return;
        disposed = true;
        DismissOverlay();
        session.Panel.PropertyChanged -= OnDependencyChanged;
        session.ModelChoice.PropertyChanged -= OnDependencyChanged;
        session.Reference.Changed -= OnReferenceChanged;
        subtitles.PropertyChanged -= OnDependencyChanged;
    }

    private void OnReferenceChanged(object? sender, EventArgs e) => ScheduleRender();

    private void OnDependencyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender == subtitles && e.PropertyName is not (nameof(PlayerSubtitles.TrackItems)
                or nameof(PlayerSubtitles.Status) or nameof(PlayerSubtitles.IsDisplayOnly)))
            return;
        if (sender == session.Panel && e.PropertyName is nameof(TranslationPanelViewModel.ControlButtonText)
                or nameof(TranslationPanelViewModel.Dot))
            TranslationIndicatorChanged?.Invoke();
        ScheduleRender();
    }

    private void ScheduleRender()
    {
        if (disposed || renderPending)
            return;
        renderPending = true;
        Post(() =>
        {
            renderPending = false;
            if (!disposed)
                Render();
        });
    }

    private void Render()
    {
        var panel = session.Panel;
        unconfiguredBanner.Visibility = panel.ShowNotConfigured ? ViewStates.Visible : ViewStates.Gone;

        var tracks = subtitles.TrackItems.Where(t => t.IsEnabled && !t.IsDisplayOnly).ToList();
        var selectedTrack = tracks.FirstOrDefault(t => t.IsSelected);
        var trackValue = selectedTrack?.Label ?? subtitles switch
        {
            { Status: SubtitleLoadStatus.Loading } => "正在读取字幕…",
            { IsDisplayOnly: true } => "当前显示中文字幕",
            _ => "没有可用的英文字幕轨"
        };
        var trackIsAuto = selectedTrack?.Badge?.Contains("自动", StringComparison.Ordinal) == true;

        summaryCard.Update(
            panel,
            session.Reference,
            session.ModelChoice,
            trackValue,
            trackCanOpen: tracks.Count > 1 || (subtitles.IsDisplayOnly && tracks.Count > 0),
            trackIsAuto,
            PlayheadProvider?.Invoke());

        var currentTrackId = session.Translations.Key?.TrackId;
        if (!string.Equals(lastTrackId, currentTrackId, StringComparison.Ordinal))
        {
            if (lastTrackId is not null)
                batchRows.CollapseAll();
            lastTrackId = currentTrackId;
        }

        RenderContext();
        batchRows.Update(panel.Rows, panel.MainAction == MainActionKind.Stop);
        emptyBatchText.Visibility = panel.Rows.Count == 0 ? ViewStates.Visible : ViewStates.Gone;
        RenderQueue(panel.Queue);

        mainButton.Label = panel.MainButtonText;
        mainButton.Enabled = panel.IsMainEnabled;
        mainButton.Alpha = panel.IsMainEnabled ? 1f : 0.4f;
        mainButton.Tone = panel.MainAction switch
        {
            MainActionKind.Stop => ButtonTone.Danger,
            MainActionKind.Translated => ButtonTone.Secondary,
            _ => ButtonTone.Accent
        };
        var canMore = panel.CanRetranslate || panel.CanExport;
        moreButton.Enabled = canMore;
        moreButton.Alpha = canMore ? 1f : 0.35f;
        TranslationIndicatorChanged?.Invoke();
    }

    private void RenderContext()
    {
        var panel = session.Panel;
        contextCard.Visibility = panel.ContextStatus is null ? ViewStates.Gone : ViewStates.Visible;
        if (panel.ContextStatus is null)
            return;

        var count = panel.ContextRecord?.Glossary.Count ?? 0;
        contextChip.Text = panel.ContextStatus == "已生成" && count > 0 ? $"已生成 · {count} 项" : panel.ContextStatus;
        var (fg, bg) = panel.ContextStatus switch
        {
            "已生成" => (Palette.Success, Color.Argb(38, 60, 207, 127)),
            "生成中" => (Palette.Accent, Palette.AccentSoft),
            "失败，已跳过" => (Palette.DangerText, Palette.DangerSurface),
            _ => (Palette.SecondaryText, Palette.FillSecondary)
        };
        contextChip.SetTextColor(fg);
        contextChip.Background = ControlHelpers.Shape(Context!, bg, 999);
        contextSources.Text = panel.ContextSourcesText ?? string.Empty;
        contextBody.Visibility = contextExpanded && panel.ContextRecord is not null ? ViewStates.Visible : ViewStates.Gone;
        contextTraceButton.Visibility = contextExpanded && panel.ContextTraceId.HasValue ? ViewStates.Visible : ViewStates.Gone;

        if (ReferenceEquals(renderedContext, panel.ContextRecord))
            return;

        renderedContext = panel.ContextRecord;
        spoilerRevealed = false;
        glossaryWrap.RemoveAllViews();
        if (renderedContext is { Glossary.Count: > 0 } record)
        {
            glossaryWrap.Visibility = ViewStates.Visible;
            foreach (var entry in record.Glossary.Take(6))
            {
                var chip = new TextView(Context!) { Text = $"{entry.Source}  {entry.Target}" };
                TextStyles.ApplyFont(chip, 11.5f, 500);
                chip.SetTextColor(Palette.Text);
                chip.Background = ControlHelpers.Shape(Context!, Palette.FillSecondary, 8);
                chip.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));
                glossaryWrap.AddView(chip);
            }
            if (record.Glossary.Count > 6)
            {
                var more = ControlHelpers.Text(Context!, $"还有 {record.Glossary.Count - 6} 项", TextRole.FaintCaption);
                more.SetPadding(Dp(4), Dp(4), Dp(4), Dp(4));
                glossaryWrap.AddView(more);
            }
        }
        else
        {
            glossaryWrap.Visibility = ViewStates.Gone;
        }
        RenderSpoiler();
    }

    private void RenderSpoiler()
    {
        var background = renderedContext?.Background;
        if (string.IsNullOrWhiteSpace(background))
        {
            backgroundText.Visibility = ViewStates.Gone;
            return;
        }

        backgroundText.Visibility = ViewStates.Visible;
        backgroundText.Text = background;
        if (spoilerRevealed)
        {
            backgroundText.SetTextColor(Palette.SecondaryText);
            backgroundText.SetRenderEffect(null);
            backgroundText.ContentDescription = "隐藏剧情背景";
        }
        else
        {
            backgroundText.SetTextColor(Palette.FaintText);
            var radius = Dimens.DpF(Context!, 6);
            backgroundText.SetRenderEffect(RenderEffect.CreateBlurEffect(radius, radius, Shader.TileMode.Decal!));
            backgroundText.ContentDescription = "剧情背景（可能剧透，点一下显示）";
        }
    }

    private void RenderQueue(IReadOnlyList<QueueRowItem> items)
    {
        emptyQueueText.Visibility = items.Count == 0 ? ViewStates.Visible : ViewStates.Gone;
        var activeKeys = new HashSet<TranslationJobKey>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            activeKeys.Add(item.Key);
            if (!queueRows.TryGetValue(item.Key, out var holder))
            {
                holder = new QueueRowHolder(Context!);
                queueRows[item.Key] = holder;
            }
            holder.Bind(item);
            if (queueList.IndexOfChild(holder.Root) != i)
            {
                if (holder.Root.Parent is ViewGroup parent)
                    parent.RemoveView(holder.Root);
                queueList.AddView(holder.Root, Math.Min(i, queueList.ChildCount),
                    new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                    {
                        TopMargin = i > 0 ? Dp(10) : 0
                    });
            }
        }
        for (var i = queueList.ChildCount - 1; i >= 0; i--)
        {
            if (queueList.GetChildAt(i) is View child && child.Tag is QueueRowKeyTag tag && !activeKeys.Contains(tag.Key))
            {
                queueList.RemoveViewAt(i);
                queueRows.Remove(tag.Key);
            }
        }
    }

    private async Task OnMainActionClickAsync()
    {
        var panel = session.Panel;
        if (panel.CreateMainRequest() is { } request)
        {
            bool? searchDecision = null;
            if (panel.NeedsSearchConsent(request) && request.Series is { } series)
            {
                searchDecision = await AskSearchConsentAsync(series);
                if (disposed)
                    return;
            }
            PermissionRequested?.Invoke();
            var hint = await session.StartAsync(request, searchDecision);
            if (!disposed && !string.IsNullOrEmpty(hint))
                ToastRequested?.Invoke(hint);
        }
        else if (panel.MainAction == MainActionKind.RetryFailed)
        {
            PermissionRequested?.Invoke();
            if (panel.ExecuteMain() is { } retryToast && !string.IsNullOrEmpty(retryToast))
                ToastRequested?.Invoke(retryToast);
        }
        else if (panel.ExecuteMain() is { } toast && !string.IsNullOrEmpty(toast))
        {
            ToastRequested?.Invoke(toast);
        }
    }

    private Task<bool?> AskSearchConsentAsync(SeriesRequest series)
    {
        if (askingSearchConsent || DialogHost?.Invoke() is not { } host)
            return Task.FromResult<bool?>(false);

        askingSearchConsent = true;
        var tcs = new TaskCompletionSource<bool?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var year = series.Year?.ToString(CultureInfo.InvariantCulture) ?? "无";
        var season = series.Season?.ToString(CultureInfo.InvariantCulture) ?? "无";

        var dialog = new Ui.Controls.Dialog(Context!);
        dialog.SetContent(
            "联网搜索剧集资料",
            $"将向 DeepSeek 搜索服务发送：剧名“{series.Title}”、年份“{year}”、季号“{season}”，用来查找官方中文译名。不会发送字幕内容和文件路径。");

        var denyBtn = new PillButton(Context!) { Label = "这次不搜索", Tone = ButtonTone.Secondary };
        denyBtn.Click += (_, _) =>
        {
            askingSearchConsent = false;
            CloseDialog(dialog);
            tcs.TrySetResult(false);
        };
        var allowBtn = new PillButton(Context!) { Label = "允许并记住", Tone = ButtonTone.Accent };
        allowBtn.Click += (_, _) =>
        {
            askingSearchConsent = false;
            CloseDialog(dialog);
            tcs.TrySetResult(true);
        };
        dialog.AddAction(denyBtn);
        dialog.AddAction(allowBtn);
        ShowDialog(host, dialog);
        return tcs.Task;
    }

    private void ConfirmRetranslate()
    {
        if (!session.Panel.CanRetranslate || DialogHost?.Invoke() is not { } host)
            return;

        var dialog = new Ui.Controls.Dialog(Context!);
        dialog.SetContent("重新翻译", session.Panel.RetranslateConfirmText);

        var cancelBtn = new PillButton(Context!) { Label = "取消", Tone = ButtonTone.Secondary };
        cancelBtn.Click += (_, _) => CloseDialog(dialog);
        var okBtn = new PillButton(Context!) { Label = "重新翻译", Tone = ButtonTone.Danger };
        okBtn.Click += async (_, _) =>
        {
            CloseDialog(dialog);
            if (session.Panel.CreateRetranslateRequest() is { } req)
            {
                PermissionRequested?.Invoke();
                var hint = await session.StartAsync(req, searchDecision: null);
                if (!disposed && !string.IsNullOrEmpty(hint))
                    ToastRequested?.Invoke(hint);
            }
        };
        dialog.AddAction(cancelBtn);
        dialog.AddAction(okBtn);
        ShowDialog(host, dialog);
    }

    private void ShowDialog(ViewGroup host, Ui.Controls.Dialog dialog)
    {
        if (activeDialog is not null)
            CloseDialog(activeDialog);
        activeDialog = dialog;
        dialog.Elevation = Dp(24);
        host.AddView(dialog, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        dialog.BringToFront();
    }

    private void CloseDialog(Ui.Controls.Dialog dialog)
    {
        if (dialog.Parent is ViewGroup parent)
            parent.RemoveView(dialog);
        if (ReferenceEquals(activeDialog, dialog))
            activeDialog = null;
        askingSearchConsent = false;
    }

    private void ShowTrackMenu()
    {
        var tracks = subtitles.TrackItems.Where(t => t.IsEnabled && !t.IsDisplayOnly).ToList();
        if (tracks.Count == 0)
            return;
        var labels = tracks.Select(t => string.IsNullOrEmpty(t.Badge) ? t.Label : $"{t.Label} · {t.Badge}").ToList();
        var selected = tracks.FindIndex(t => t.IsSelected);
        ShowPopupList(summaryCard.TrackBlock, labels, Math.Max(0, selected), index =>
        {
            if (subtitles.SelectTrack(tracks[index].Id) is { } hint && !string.IsNullOrEmpty(hint))
                ToastRequested?.Invoke(hint);
        });
    }

    private void ShowReferenceMenu()
    {
        var reference = session.Reference;
        if (!reference.CanOpen || reference.IsLocked || reference.Items.Count == 0)
            return;
        var labels = reference.Items.Select(i => string.IsNullOrEmpty(i.Aside) ? i.Label : $"{i.Label} · {i.Aside}").ToList();
        ShowPopupList(summaryCard.ReferenceBlock, labels, Math.Max(0, reference.SelectedIndex), index =>
        {
            if (reference.Select(reference.Items[index].TrackId) is { } hint && !string.IsNullOrEmpty(hint))
                ToastRequested?.Invoke(hint);
        });
    }

    private void ShowModelMenu()
    {
        var choice = session.ModelChoice;
        if (choice.IsLocked)
            return;
        popup?.Dismiss();
        _ = choice.LoadModelsAsync(CancellationToken.None);
        popup = ModelMenu.Show(summaryCard.ModelBlock, choice.ModelOptions, choice.Model, choice.ModelMenuNote, choice.SetModel);
        popup.DismissEvent += (_, _) => popup = null;
    }

    private void ShowEffortMenu()
    {
        var choice = session.ModelChoice;
        if (choice.IsLocked)
            return;
        var options = choice.EffortOptions;
        var labels = options.Select(o => o.Label).ToList();
        var selected = 0;
        for (var i = 0; i < options.Count; i++)
        {
            if (options[i].Value == choice.ReasoningEffort)
            {
                selected = i;
                break;
            }
        }
        ShowPopupList(summaryCard.EffortBlock, labels, selected, index => choice.SetEffort(options[index].Value));
    }

    private void ShowMoreMenu()
    {
        var panel = session.Panel;
        if (!panel.CanRetranslate && !panel.CanExport)
            return;

        PopupMenuEntry[] entries =
        [
            new("重新翻译这条字幕轨", Enabled: panel.CanRetranslate),
            new("导出双语字幕（srt）", Enabled: panel.CanExport, SeparatorBefore: true),
            new("导出双语字幕（ass）", Enabled: panel.CanExport)
        ];
        ShowPopupEntries(moreButton, entries, -1, index =>
        {
            if (index == 0)
            {
                ConfirmRetranslate();
                return;
            }
            var ext = index == 1 ? "srt" : "ass";
            if (panel.Export(ext) is { } file)
                ExportRequested?.Invoke(file);
        }, above: true, separatorCount: 1);
    }

    private void ShowPopupList(View anchor, IReadOnlyList<string> labels, int selected, Action<int> onPick, bool above = false)
    {
        if (labels.Count == 0)
            return;
        var entries = labels.Select(l => new PopupMenuEntry(l)).ToArray();
        ShowPopupEntries(anchor, entries, selected, onPick, above, separatorCount: 0);
    }

    private void ShowPopupEntries(View anchor, IReadOnlyList<PopupMenuEntry> entries, int selected, Action<int> onPick, bool above, int separatorCount)
    {
        if (entries.Count == 0)
            return;
        popup?.Dismiss();

        var menu = new PopupMenuControl(Context!);
        menu.SetEntries(entries, selected);
        var menuScroll = new ScrollView(Context!) { FillViewport = true, VerticalScrollBarEnabled = false };
        menuScroll.AddView(menu);

        var maxWidth = Context!.Resources?.DisplayMetrics?.WidthPixels ?? Dp(360);
        var width = Math.Clamp(Math.Max(anchor.Width, Dp(220)), Dp(200), Math.Max(Dp(200), maxWidth - Dp(24)));
        var maxHeight = (Context.Resources?.DisplayMetrics?.HeightPixels ?? Dp(640)) / 2;
        var height = Math.Min(maxHeight, Dp(12 + 48 * entries.Count + 9 * separatorCount));

        var window = new PopupWindow(menuScroll, width, height, true)
        {
            OutsideTouchable = true,
            Elevation = Dp(12)
        };
        window.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));
        window.DismissEvent += (_, _) => popup = null;
        menu.ItemSelected += (_, index) =>
        {
            onPick(index);
            window.Dismiss();
        };
        popup = window;

        var pos = new int[2];
        anchor.GetLocationInWindow(pos);
        var x = Math.Clamp(pos[0] + anchor.Width - width, Dp(12), Math.Max(Dp(12), maxWidth - width - Dp(12)));
        var screenH = Context.Resources?.DisplayMetrics?.HeightPixels ?? Dp(800);
        var y = above ? pos[1] - height - Dp(6) : pos[1] + anchor.Height + Dp(4);
        y = Math.Clamp(y, Dp(12), Math.Max(Dp(12), screenH - height - Dp(12)));
        window.ShowAtLocation(anchor, GravityFlags.Top | GravityFlags.Left, x, y);
    }

    private void OpenAiSettings()
    {
        var intent = new Intent(Context!, typeof(AiSettingsActivity));
        Context!.StartActivity(intent);
    }

    private int Dp(float value) => Dimens.Dp(Context!, value);

    private sealed class QueueRowKeyTag(TranslationJobKey key) : Java.Lang.Object
    {
        public TranslationJobKey Key { get; } = key;
    }

    private sealed class QueueRowHolder
    {
        private readonly TextView title;
        private readonly TextView track;
        private readonly TextView status;
        private readonly View fill;
        private double maxProgress;

        public LinearLayout Root { get; }

        public QueueRowHolder(Context context)
        {
            Root = new LinearLayout(context) { Orientation = Orientation.Vertical };
            var top = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            top.SetGravity(GravityFlags.CenterVertical);
            title = ControlHelpers.Text(context, string.Empty, TextRole.BodyStrong);
            TextStyles.ApplyFont(title, 13, 600);
            title.SetSingleLine(true);
            title.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
            top.AddView(title, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
            track = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
            TextStyles.ApplyFont(track, 11, 400);
            top.AddView(track, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
            {
                LeftMargin = Dimens.Dp(context, 6)
            });
            status = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
            TextStyles.ApplyFont(status, 11.5f, 500);
            status.SetTextColor(Palette.SecondaryText);
            top.AddView(status, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
            {
                LeftMargin = Dimens.Dp(context, 8)
            });
            Root.AddView(top);

            var barTrack = new FrameLayout(context)
            {
                Background = ControlHelpers.Shape(context, Palette.FillSecondary, 999)
            };
            fill = new View(context)
            {
                Background = ControlHelpers.Shape(context, Palette.Accent, 999)
            };
            barTrack.AddView(fill, new FrameLayout.LayoutParams(0, Dimens.Dp(context, 4)));
            Root.AddView(barTrack, new LayoutParams(ViewGroup.LayoutParams.MatchParent, Dimens.Dp(context, 4))
            {
                TopMargin = Dimens.Dp(context, 6)
            });
        }

        public void Bind(QueueRowItem item)
        {
            Root.Tag = new QueueRowKeyTag(item.Key);
            title.Text = item.Title;
            track.Text = item.TrackLabel;
            status.Text = $"{item.StatusText} · {(int)Math.Round(item.Progress * 100)}%";
            maxProgress = Math.Max(maxProgress, Math.Clamp(item.Progress, 0, 1));
            fill.Post(() =>
            {
                if (fill.Parent is View parent && parent.Width > 0 && fill.LayoutParameters is FrameLayout.LayoutParams lp)
                {
                    lp.Width = (int)Math.Round(parent.Width * maxProgress);
                    fill.LayoutParameters = lp;
                }
            });
        }
    }

    private sealed class GlossaryWrapLayout(Context context, int hGap, int vGap) : ViewGroup(context)
    {
        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            var maxWidth = MeasureSpec.GetSize(widthMeasureSpec);
            var x = 0;
            var y = 0;
            var rowHeight = 0;
            var childSpec = MeasureSpec.MakeMeasureSpec(maxWidth, MeasureSpecMode.AtMost);
            var hSpec = MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified);

            for (var i = 0; i < ChildCount; i++)
            {
                var child = GetChildAt(i);
                if (child is null || child.Visibility == ViewStates.Gone)
                    continue;
                child.Measure(childSpec, hSpec);
                var cw = child.MeasuredWidth;
                var ch = child.MeasuredHeight;
                if (x > 0 && x + cw > maxWidth)
                {
                    x = 0;
                    y += rowHeight + vGap;
                    rowHeight = 0;
                }
                x += cw + hGap;
                rowHeight = Math.Max(rowHeight, ch);
            }
            SetMeasuredDimension(maxWidth, y + rowHeight);
        }

        protected override void OnLayout(bool changed, int l, int t, int r, int b)
        {
            var maxWidth = r - l;
            var x = 0;
            var y = 0;
            var rowHeight = 0;

            for (var i = 0; i < ChildCount; i++)
            {
                var child = GetChildAt(i);
                if (child is null || child.Visibility == ViewStates.Gone)
                    continue;
                var cw = child.MeasuredWidth;
                var ch = child.MeasuredHeight;
                if (x > 0 && x + cw > maxWidth)
                {
                    x = 0;
                    y += rowHeight + vGap;
                    rowHeight = 0;
                }
                child.Layout(x, y, x + cw, y + ch);
                x += cw + hGap;
                rowHeight = Math.Max(rowHeight, ch);
            }
        }
    }
}
