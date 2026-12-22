using Android.Content;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.MediaServers;

namespace CineGloss.App.Android.Pages.Connect;

internal sealed record ServerConnectRequest(MediaServerInfo? Server = null, bool EditLibraries = false);

internal sealed class ConnectServerPage : FrameLayout
{
    private readonly ConnectServerViewModel model;
    private readonly Action close;
    private readonly ConnectPanel panel;
    private readonly LinearLayout header;
    private readonly TextView title;
    private readonly LinearLayout content;
    private readonly LinearLayout footer;
    private readonly IconButton back;
    private readonly PillButton primary;
    private readonly PillButton secondary;
    private readonly CancellationTokenSource lifetime = new();
    private LinearLayout? discoveredRows;
    private (ListRow Row, DiscoveredServer Server)[] availableServers = [];
    private TextField? address;
    private TextField? username;
    private TextField? credential;
    private bool closed;

    public ConnectServerPage(Context context, ConnectServerViewModel model, Action close) : base(context)
    {
        this.model = model;
        this.close = close;
        panel = new ConnectPanel(context) { Orientation = Orientation.Vertical, Clickable = true };
        header = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        back = new IconButton(context);
        back.Click += (_, _) => Back();
        header.AddView(back);
        title = ControlHelpers.Text(context, "连接媒体服务器", TextRole.SettingsSubTitle);
        header.AddView(title);
        panel.AddView(header);

        var scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
        content = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var inset = Dimens.Dp(context, Dimens.PhonePageMargin);
        content.SetPadding(inset, Dimens.Dp(context, Dimens.Space10), inset, inset);
        scroll.AddView(content);
        panel.AddView(scroll, new LinearLayout.LayoutParams(LayoutParams.MatchParent, 0, 1));

        footer = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        footer.SetPadding(inset, Dimens.Dp(context, Dimens.Space12), inset, Dimens.Dp(context, Dimens.Space22));
        secondary = new PillButton(context) { Tone = ButtonTone.Secondary };
        secondary.Click += (_, _) => Back();
        primary = new PillButton(context);
        primary.Click += async (_, _) => await AdvanceAsync();
        footer.AddView(secondary, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1)
        {
            MarginEnd = Dimens.Dp(context, Dimens.Space10)
        });
        footer.AddView(primary, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1));
        var divider = new View(context);
        divider.SetBackgroundColor(Palette.Divider);
        panel.AddView(divider, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, Dimens.Hairline)));
        panel.AddView(footer);
        AddView(panel, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent, GravityFlags.Center));
        FocusableInTouchMode = true;
        Clickable = true;
    }

    public async Task StartAsync(ServerConnectRequest request)
    {
        var token = lifetime.Token;
        try
        {
            if (request.Server is { } server)
            {
                if (request.EditLibraries)
                    await model.StartLibrariesAsync(server, token);
                else
                    await model.StartReloginAsync(server, token);
            }

            Render();
            if (request.Server is null)
            {
                await model.StartAsync(token);
                if (!closed)
                    RenderDiscoveredServers();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    public void LayoutFor(bool tablet, int availableHeight)
    {
        var context = Context!;
        SetBackgroundColor(tablet ? Palette.DialogScrim : Palette.Background);
        var panelWidth = tablet ? Dimens.Dp(context, Dimens.DialogWidth) : LayoutParams.MatchParent;
        if (tablet)
        {
            var shape = ControlHelpers.Shape(context, Palette.PanelBackground, Dimens.ControlRadius);
            shape.SetStroke(Dimens.Dp(context, Dimens.Hairline), Palette.Divider);
            panel.Background = shape;
        }
        else
        {
            panel.Background = null;
        }
        panel.ClipToOutline = tablet;
        back.Visibility = tablet ? ViewStates.Gone : ViewStates.Visible;
        TextStyles.Apply(title, tablet ? TextRole.ConnectTitle : TextRole.SettingsSubTitle);
        header.SetPadding(Dimens.Dp(context, tablet ? Dimens.Space24 : Dimens.Space8),
            tablet ? Dimens.Dp(context, Dimens.Space22) : 0, 0,
            Dimens.Dp(context, tablet ? Dimens.Space4 : Dimens.Space10));
        var inset = Dimens.Dp(context, tablet ? Dimens.Space24 : Dimens.PhonePageMargin);
        content.SetPadding(inset, Dimens.Dp(context, tablet ? Dimens.Space14 : Dimens.Space10), inset, Dimens.Dp(context, Dimens.Space20));
        panel.MaxHeight = tablet && availableHeight > 0 ? (int)(availableHeight * Dimens.ConnectDialogHeightRatio) : null;
        panel.LayoutParameters = new FrameLayout.LayoutParams(panelWidth,
            tablet ? LayoutParams.WrapContent : LayoutParams.MatchParent, GravityFlags.Center);
    }

    public void Back()
    {
        var previous = model.Step;
        if (model.Back())
        {
            if (model.Step != previous)
                Render();
            return;
        }
        Close();
        close();
    }

    public void Close()
    {
        if (closed)
            return;
        closed = true;
        lifetime.Cancel();
        lifetime.Dispose();
        HideKeyboard();
    }

    private void Render()
    {
        content.RemoveAllViews();
        address = username = credential = null;
        discoveredRows = null;
        availableServers = [];
        if (model.ShowsProgress && model.Step != ConnectStep.Done)
        {
            var indicator = new StepIndicator(Context!);
            indicator.SetStep((int)model.Step + 1);
            Add(indicator);
        }

        switch (model.Step)
        {
            case ConnectStep.Find: RenderFind(); break;
            case ConnectStep.Login: RenderLogin(); break;
            case ConnectStep.Libraries: RenderLibraries(); break;
            case ConnectStep.Done: RenderDone(); break;
        }

        var canGoBack = model.Step == ConnectStep.Libraries && model.ShowsProgress ||
            model.Step == ConnectStep.Login && !model.ReloginStartsHere;
        back.SetIcon(canGoBack ? Resource.Drawable.ic_back : Resource.Drawable.ic_x,
            canGoBack ? "上一步" : "关闭");
        secondary.Visibility = model.Step == ConnectStep.Done ? ViewStates.Gone : ViewStates.Visible;
        secondary.Label = canGoBack ? "上一步" : "取消";
        primary.SetLoading(false);
        primary.Label = model.Step switch
        {
            ConnectStep.Find => "下一步",
            ConnectStep.Login => "登录",
            ConnectStep.Libraries => "完成",
            _ => "好"
        };
        UpdateButtons();
    }

    private void RenderFind()
    {
        discoveredRows = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        Add(discoveredRows);
        var field = AddField("或手动输入地址", model.Address,
            InputTypes.ClassText | InputTypes.TextVariationUri, "例如 http://192.168.1.10:8096");
        address = field;
        field.Input.TextChanged += (_, _) =>
        {
            model.Address = field.Input.Text ?? string.Empty;
            field.SetError(null);
            UpdateDiscoveredSelection();
            UpdateButtons();
        };
        field.Input.FocusChange += (_, e) =>
        {
            if (e.HasFocus)
                model.SelectedDiscovered = null;
            UpdateDiscoveredSelection();
            UpdateButtons();
        };
        address.SetError(model.AddressError);
        RenderDiscoveredServers();
    }

    private void RenderDiscoveredServers()
    {
        if (discoveredRows is null)
            return;
        discoveredRows.RemoveAllViews();
        discoveredRows.Visibility = model.Discovered.Count == 0 ? ViewStates.Gone : ViewStates.Visible;
        discoveredRows.AddView(ControlHelpers.Text(Context!, "在局域网里找到的服务器", TextRole.Overline));
        availableServers = model.Discovered.Select(server =>
        {
            var row = new ListRow(Context!) { Clickable = true, Focusable = true };
            row.SetContent($"{server.Name} · {server.Kind}", server.Address);
            row.SetLeadingIcon(Resource.Drawable.ic_server, "媒体服务器");
            row.Click += (_, _) =>
            {
                HideKeyboard();
                address?.Input.ClearFocus();
                model.SelectedDiscovered = server;
                UpdateDiscoveredSelection();
                UpdateButtons();
            };
            discoveredRows.AddView(row);
            return (row, server);
        }).ToArray();
        UpdateDiscoveredSelection();
    }

    private void UpdateDiscoveredSelection()
    {
        foreach (var (row, server) in availableServers)
        {
            row.Selected = server == model.SelectedDiscovered;
            row.Background = ControlHelpers.Shape(Context!, row.Selected ? Palette.FillSelected : Palette.Fill, Dimens.ListRadius);
        }
    }

    private void RenderLogin()
    {
        if (model.Endpoint is { } endpoint)
        {
            var found = new Banner(Context!);
            found.SetStatus($"已找到“{endpoint.Name}”，是 {endpoint.Kind} 服务器", Palette.Success);
            Add(found);
        }
        username = AddField("用户名", model.UserName, InputTypes.ClassText);
        var field = AddField("密码", string.Empty, InputTypes.ClassText | InputTypes.TextVariationPassword);
        credential = field;
        field.Input.SaveEnabled = false;
        field.Input.TextChanged += (_, _) => field.SetError(null);
        field.SetError(model.PasswordError);
        Add(ControlHelpers.Text(Context!, "密码不保存，只保存登录凭证，加密保存在这台设备上。", TextRole.Caption));
    }

    private void RenderLibraries()
    {
        Add(ControlHelpers.Text(Context!, "要加入 CineGloss 的媒体库", TextRole.Overline));
        foreach (var item in model.Libraries)
        {
            var toggle = new Toggle(Context!);
            toggle.SetChecked(item.IsSelected);
            toggle.CheckedChanged += (_, value) =>
            {
                item.IsSelected = value;
                UpdateButtons();
            };
            var row = new ListRow(Context!) { Clickable = true, Focusable = true };
            var kind = item.Value.Kind == MediaKind.Movie ? "电影库" : "剧集库";
            row.SetContent(item.Value.Name, $"{kind} · {item.Value.ItemCount} 部");
            row.SetTrailing(toggle);
            row.Click += (_, _) => toggle.SetChecked(!item.IsSelected);
            Add(row);
        }
        Add(ControlHelpers.Text(Context!, "只列出电影库和剧集库，音乐、照片库不显示。以后可以在设置 → 媒体库里改。", TextRole.Caption));
    }

    private void RenderDone()
    {
        var result = new EmptyState(Context!);
        result.SetContent(model.ShowsProgress ? $"已连接“{model.Endpoint?.Name}”" : "已保存媒体库", model.DoneText);
        Add(result);
    }

    private async Task AdvanceAsync()
    {
        var token = lifetime.Token;
        var previous = model.Step;
        if (previous == ConnectStep.Done)
        {
            Back();
            return;
        }

        primary.SetLoading(true);
        secondary.SetButtonEnabled(false);
        back.Enabled = false;
        var enteredCredential = credential;
        try
        {
            switch (previous)
            {
                case ConnectStep.Find:
                    await model.NextAsync(token);
                    break;
                case ConnectStep.Login:
                    model.UserName = username!.Input.Text ?? string.Empty;
                    await model.LoginAsync(enteredCredential!.Input.Text ?? string.Empty, token);
                    enteredCredential.Input.Text = string.Empty;
                    break;
                case ConnectStep.Libraries:
                    await model.FinishAsync(token);
                    break;
            }
            if (closed)
                return;
            if (model.Step != previous)
            {
                HideKeyboard();
                RequestFocus();
                Render();
            }
            else
            {
                address?.SetError(model.AddressError);
                credential?.SetError(model.PasswordError);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (!closed)
            {
                primary.SetLoading(false);
                secondary.SetButtonEnabled(true);
                back.Enabled = true;
                UpdateButtons();
            }
        }
    }

    private TextField AddField(string label, string value, InputTypes type, string? hint = null)
    {
        var context = Context!;
        content.AddView(ControlHelpers.Text(context, label, TextRole.Overline),
            new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, Dimens.Space18),
                BottomMargin = Dimens.Dp(context, Dimens.Space6)
            });
        var field = new TextField(context) { FieldName = label };
        field.Input.Hint = hint;
        field.Input.ContentDescription = label;
        field.Input.InputType = type;
        TextStyles.Apply(field.Input, TextRole.Input);
        field.Input.Text = value;
        content.AddView(field, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        return field;
    }

    private void HideKeyboard()
    {
        if (WindowToken is { } token && Context?.GetSystemService(Context.InputMethodService) is InputMethodManager keyboard)
            keyboard.HideSoftInputFromWindow(token, HideSoftInputFlags.None);
    }

    private void Add(View view) => content.AddView(view, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
    {
        BottomMargin = Dimens.Dp(Context!, Dimens.Space10)
    });

    private sealed class ConnectPanel(Context context) : LinearLayout(context)
    {
        public int? MaxHeight { get; set; }

        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            if (MaxHeight is { } limit)
                heightMeasureSpec = MeasureSpec.MakeMeasureSpec(Math.Min(limit, MeasureSpec.GetSize(heightMeasureSpec)),
                    MeasureSpecMode.AtMost);
            base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
        }
    }

    private void UpdateButtons() => primary.SetButtonEnabled(!model.IsBusy && (model.Step switch
    {
        ConnectStep.Find => model.SelectedDiscovered is not null || !string.IsNullOrWhiteSpace(model.Address),
        ConnectStep.Libraries => model.CanFinish,
        _ => true
    }));
}
