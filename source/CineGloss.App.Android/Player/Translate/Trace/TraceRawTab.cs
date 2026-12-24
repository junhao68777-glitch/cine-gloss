using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player.Translation.Trace;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate.Trace;

internal sealed class TraceRawTab : LinearLayout
{
    private readonly LinearLayout requestPane;
    private readonly LinearLayout responsePane;
    private readonly TextView requestSizeText;
    private readonly TextView responseLabelText;
    private readonly SegmentedControl requestSwitch;
    private readonly SegmentedControl responseSwitch;
    private readonly CodeBlockView requestCode;
    private readonly CodeBlockView responseCode;
    private readonly Action<bool> onExpandUser;
    private readonly Action<bool> onShowStream;
    private readonly Action onCopyRequest;
    private readonly Action onCopyResponse;
    private bool syncing;
    private bool sideBySide;

    public TraceRawTab(
        Context context,
        Action<bool> onExpandUser,
        Action<bool> onShowStream,
        Action onCopyRequest,
        Action onCopyResponse) : base(context)
    {
        this.onExpandUser = onExpandUser;
        this.onShowStream = onShowStream;
        this.onCopyRequest = onCopyRequest;
        this.onCopyResponse = onCopyResponse;

        (requestPane, requestSizeText, requestSwitch, requestCode) = BuildPane(
            context, "请求", ["user 展开", "原样（字符串）"],
            idx => { if (!syncing) this.onExpandUser(idx == 0); },
            () => this.onCopyRequest());

        (responsePane, responseLabelText, responseSwitch, responseCode) = BuildPane(
            context, "回复", ["合并后的 JSON", "原始流"],
            idx => { if (!syncing) this.onShowStream(idx == 1); },
            () => this.onCopyResponse());

        ApplyLayout();
    }

    public void SetSideBySide(bool value)
    {
        if (sideBySide == value && ChildCount > 0)
            return;
        sideBySide = value;
        ApplyLayout();
    }

    private void ApplyLayout()
    {
        RemoveAllViews();
        if (sideBySide)
        {
            Orientation = Orientation.Horizontal;
            AddView(requestPane, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(14) });
            AddView(responsePane, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        }
        else
        {
            Orientation = Orientation.Vertical;
            AddView(requestPane, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            AddView(responsePane, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dp(16)
            });
        }
    }

    public void BindRequest(RequestTraceViewModel vm)
    {
        requestSizeText.Text = string.IsNullOrEmpty(vm.RequestSize) ? "请求" : vm.RequestSize;
        syncing = true;
        try { requestSwitch.SetSelectedIndex(vm.ExpandUser ? 0 : 1); }
        finally { syncing = false; }
        requestCode.SetLines(vm.RequestLines);
    }

    public void BindResponse(RequestTraceViewModel vm)
    {
        responseLabelText.Text = string.IsNullOrEmpty(vm.ResponseLabel) ? "回复" : vm.ResponseLabel;
        syncing = true;
        try { responseSwitch.SetSelectedIndex(vm.ShowStream ? 1 : 0); }
        finally { syncing = false; }
        responseCode.SetLines(vm.ResponseLines);
    }

    private (LinearLayout Pane, TextView Label, SegmentedControl Switch, CodeBlockView Code) BuildPane(
        Context context,
        string defaultTitle,
        IReadOnlyList<string> options,
        Action<int> onSwitch,
        Action onCopy)
    {
        var pane = new LinearLayout(context) { Orientation = Orientation.Vertical };
        pane.SetClipChildren(true);
        pane.SetClipToPadding(true);
        var head = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        head.SetGravity(GravityFlags.CenterVertical);
        var label = ControlHelpers.Text(context, defaultTitle, TextRole.BodyStrong);
        TextStyles.ApplyFont(label, 13.5f, 700);
        label.SetTextColor(Palette.White);
        head.AddView(label, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

        var copyBtn = new PillButton(context) { Label = "复制", Tone = ButtonTone.Secondary, Compact = true };
        copyBtn.SetIcon(Resource.Drawable.ic_copy);
        copyBtn.Click += (_, _) => onCopy();
        head.AddView(copyBtn, new LayoutParams(ViewGroup.LayoutParams.WrapContent, Dp(34)));
        pane.AddView(head);

        var modeSwitch = new SegmentedControl(context);
        modeSwitch.SetOptions(options, 0);
        modeSwitch.SelectionChanged += (_, idx) => onSwitch(idx);
        pane.AddView(modeSwitch, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(8), BottomMargin = Dp(8)
        });

        var code = new CodeBlockView(context);
        pane.AddView(code, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        return (pane, label, modeSwitch, code);
    }

    private int Dp(float value) => Dimens.Dp(Context!, value);
}
