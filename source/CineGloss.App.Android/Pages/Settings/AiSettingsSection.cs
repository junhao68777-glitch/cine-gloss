using System.Globalization;
using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Translation;
using CineGloss.Presentation.Settings;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class AiSettingsSection : LinearLayout
{
    private readonly TranslationSettingsViewModel model;
    private readonly InputDialog inputDialog;
    private readonly CancellationTokenSource lifetime = new();
    private bool batchExpanded;

    public AiSettingsSection(Context context, TranslationSettingsViewModel model) : base(context)
    {
        this.model = model;
        inputDialog = new InputDialog(context);
        Orientation = Orientation.Vertical;
        Render();
    }

    public bool HandleBack()
    {
        if (!inputDialog.IsShowing)
            return false;
        inputDialog.Dismiss();
        return true;
    }

    protected override void OnDetachedFromWindow()
    {
        inputDialog.Dismiss();
        lifetime.Cancel();
        base.OnDetachedFromWindow();
    }

    private void Render()
    {
        RemoveAllViews();
        var context = Context!;

        // 接口
        AddSectionHeader("接口");
        var apiGroup = new SettingsGroup(context);

        var providerIndex = FindIndex(model.ProviderOptions, o => o.Value == model.Provider);
        apiGroup.AddChoiceRow("服务", null, model.ProviderOptions.Select(o => o.Label).ToArray(), providerIndex, i =>
        {
            model.Provider = model.ProviderOptions[i].Value;
            Render();
        });

        apiGroup.AddValueArrowRow("接口地址", null, FormatHost(model.BaseUrl), () =>
        {
            inputDialog.Show(
                "接口地址",
                model.BaseUrl,
                "https://api.deepseek.com",
                InputKind.Url,
                save: _ => Render(),
                validate: text =>
                {
                    model.CommitBaseUrl(text);
                    return model.BaseUrlError;
                });
        });

        if (model.HasKey)
        {
            apiGroup.AddValueArrowRow(
                "API Key",
                "加密保存在这台设备上，卸载后清除",
                "已配置",
                () => inputDialog.Show(
                    "API Key",
                    string.Empty,
                    "粘贴或输入 API Key",
                    InputKind.Secret,
                    save: key =>
                    {
                        model.SaveKey(key);
                        Render();
                    },
                    clear: () =>
                    {
                        model.ClearKey();
                        Render();
                    },
                    note: "加密保存在这台设备上，卸载后清除。保存后不再显示明文。"),
                Palette.Success);
        }
        else
        {
            var fillBtn = new PillButton(context) { Label = "填写", Tone = ButtonTone.Primary, Compact = true };
            void OpenKeyDialog() => inputDialog.Show(
                "API Key",
                string.Empty,
                "粘贴或输入 API Key",
                InputKind.Secret,
                save: key =>
                {
                    model.SaveKey(key);
                    Render();
                },
                note: "加密保存在这台设备上，卸载后清除。保存后不再显示明文。");
            fillBtn.Click += (_, _) => OpenKeyDialog();
            apiGroup.AddRow("API Key", "加密保存在这台设备上，卸载后清除", fillBtn, OpenKeyDialog);
        }

        var testBtn = new PillButton(context) { Label = "测试", Tone = ButtonTone.Secondary, Compact = true };
        testBtn.SetLoading(model.IsTesting);
        testBtn.Click += async (_, _) =>
        {
            testBtn.SetLoading(true);
            try
            {
                await model.TestConnectionAsync(lifetime.Token);
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (IsAttachedToWindow)
                    Render();
            }
        };
        apiGroup.AddRow("测试连接", "发一条很短的请求，检查地址、Key 和模型是否可用", testBtn, null);

        if (!string.IsNullOrEmpty(model.ConnectionResultText))
        {
            var resultView = ControlHelpers.Text(context, model.ConnectionResultText, TextRole.FaintCaption);
            var isOk = model.ConnectionResultText.StartsWith("连接成功", StringComparison.Ordinal);
            resultView.SetTextColor(isOk ? Palette.Success : Palette.Warning);
            var hPad = Dimens.Dp(context, Dimens.Space16);
            resultView.SetPadding(hPad, 0, hPad, Dimens.Dp(context, Dimens.Space12));
            apiGroup.AddView(resultView);
        }

        AddGroup(apiGroup);

        // 模型
        AddSectionHeader("模型");
        var modelGroup = new SettingsGroup(context);

        var modelTrigger = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        modelTrigger.SetGravity(GravityFlags.CenterVertical);
        var modelLabel = ControlHelpers.Text(context, model.Model, TextRole.ButtonSmall);
        modelLabel.SetTextColor(Palette.SecondaryText);
        var modelArrow = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        modelArrow.SetImageResource(Resource.Drawable.ic_down);
        modelArrow.SetColorFilter(Palette.SecondaryText);
        modelTrigger.AddView(modelLabel);
        modelTrigger.AddView(modelArrow, new LayoutParams(Dimens.Dp(context, 16), Dimens.Dp(context, 16))
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space6)
        });
        modelGroup.AddRow("模型", "与“翻译”页的“模型”是同一份设置", modelTrigger, () =>
        {
            var options = new List<string>();
            if (!string.IsNullOrWhiteSpace(model.Model))
                options.Add(model.Model);
            foreach (var suggestion in model.ModelSuggestions)
            {
                if (!options.Contains(suggestion, StringComparer.Ordinal))
                    options.Add(suggestion);
            }
            ModelMenu.Show(modelTrigger, options, model.Model, "也可以直接输入模型名", picked =>
            {
                model.Model = picked;
                Render();
            });
        });

        var effortOptions = model.EffortOptions;
        var effortIndex = FindIndex(effortOptions, o => o.Value == model.ReasoningEffort);
        modelGroup.AddChoiceRow(
            "思考强度",
            "原样发送给服务；none 最快也最省",
            effortOptions.Select(o => o.Label).ToArray(),
            effortIndex,
            i =>
            {
                model.ReasoningEffort = effortOptions[i].Value;
                Render();
            });

        modelGroup.AddValueArrowRow(
            "上下文长度",
            "选 DeepSeek 时自动填好",
            model.ContextTokens.ToString("N0", CultureInfo.InvariantCulture),
            () => inputDialog.Show(
                "上下文长度",
                model.ContextTokens.ToString(CultureInfo.InvariantCulture),
                "1000000",
                InputKind.Number,
                save: text =>
                {
                    if (int.TryParse(text.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                        model.ContextTokens = parsed;
                    Render();
                }));

        modelGroup.AddValueArrowRow(
            "最大输出",
            null,
            model.MaxOutputTokens.ToString("N0", CultureInfo.InvariantCulture),
            () => inputDialog.Show(
                "最大输出",
                model.MaxOutputTokens.ToString(CultureInfo.InvariantCulture),
                "393216",
                InputKind.Number,
                save: text =>
                {
                    if (int.TryParse(text.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                        model.MaxOutputTokens = parsed;
                    Render();
                }));

        AddGroup(modelGroup);

        // 网络
        AddSectionHeader("网络");
        var netGroup = new SettingsGroup(context);
        netGroup.AddToggleRow("只在 Wi-Fi 下翻译", "使用移动数据时暂停，连回 Wi-Fi 后自动继续", model.WifiOnly, next =>
        {
            model.WifiOnly = next;
        });
        AddGroup(netGroup);

        // 剧集背景
        AddSectionHeader("剧集背景");
        var ctxGroup = new SettingsGroup(context);
        var isDeepSeek = model.Provider == ChatProvider.DeepSeek;
        ctxGroup.Alpha = isDeepSeek ? 1f : 0.5f;
        var webToggle = new Toggle(context) { Enabled = isDeepSeek };
        webToggle.SetChecked(isDeepSeek && model.WebSearch);
        if (isDeepSeek)
            webToggle.CheckedChanged += (_, next) => model.WebSearch = next;
        ctxGroup.AddRow(
            "联网搜索剧集资料",
            isDeepSeek ? "只发送剧名、年份和季号，使用同一个 Key；第一次搜索前会先询问" : "只在服务为 DeepSeek 时可用",
            webToggle,
            isDeepSeek ? () => webToggle.SetChecked(!webToggle.IsChecked) : null);
        AddGroup(ctxGroup);

        // 批次（默认折叠）
        AddSectionHeader("批次");
        var batchGroup = new SettingsGroup(context);
        var toggleRowTrailing = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        toggleRowTrailing.SetGravity(GravityFlags.CenterVertical);
        var expandLabel = ControlHelpers.Text(context, batchExpanded ? "收起" : "展开", TextRole.ButtonSmall);
        expandLabel.SetTextColor(Palette.SecondaryText);
        var expandIcon = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        expandIcon.SetImageResource(batchExpanded ? Resource.Drawable.ic_down : Resource.Drawable.ic_chev);
        expandIcon.SetColorFilter(Palette.SecondaryText);
        toggleRowTrailing.AddView(expandLabel);
        toggleRowTrailing.AddView(expandIcon, new LayoutParams(Dimens.Dp(context, 16), Dimens.Dp(context, 16))
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space6)
        });
        batchGroup.AddRow("高级设置", "默认值适合大多数情况", toggleRowTrailing, () =>
        {
            batchExpanded = !batchExpanded;
            Render();
        });

        if (batchExpanded)
        {
            batchGroup.AddValueArrowRow("第一批条数", "范围 10–150", model.FirstBatchSize.ToString(CultureInfo.InvariantCulture), () =>
                inputDialog.Show("第一批条数", model.FirstBatchSize.ToString(CultureInfo.InvariantCulture), "40", InputKind.Number, text =>
                {
                    if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                        model.FirstBatchSize = parsed;
                    Render();
                }));
            batchGroup.AddValueArrowRow("之后每批最多条数", "范围 20–400", model.BatchSize.ToString(CultureInfo.InvariantCulture), () =>
                inputDialog.Show("之后每批最多条数", model.BatchSize.ToString(CultureInfo.InvariantCulture), "150", InputKind.Number, text =>
                {
                    if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                        model.BatchSize = parsed;
                    Render();
                }));
            batchGroup.AddValueArrowRow("前后各带的上下文条数", "范围 0–30", model.ContextCues.ToString(CultureInfo.InvariantCulture), () =>
                inputDialog.Show("前后各带的上下文条数", model.ContextCues.ToString(CultureInfo.InvariantCulture), "10", InputKind.Number, text =>
                {
                    if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                        model.ContextCues = parsed;
                    Render();
                }));
        }
        AddGroup(batchGroup);

        // 请求记录
        AddSectionHeader("请求记录");
        var traceGroup = new SettingsGroup(context);
        var sizeView = ControlHelpers.Text(context, model.TraceSizeText, TextRole.FaintCaption);
        traceGroup.AddRow(
            "每批的请求和回复",
            "保存在这台设备上，用于“翻译”页的“查看请求与回复”；不含 API Key，删除这一集的译文时一起删除",
            sizeView,
            null);
        AddGroup(traceGroup);
    }

    private void AddSectionHeader(string title) =>
        AddView(SettingsGroup.CreateSectionHeader(Context!, title));

    private void AddGroup(SettingsGroup group) =>
        AddView(group, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

    private static int FindIndex<T>(IReadOnlyList<T> items, Func<T, bool> match)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (match(items[i]))
                return i;
        }
        return 0;
    }

    private static string FormatHost(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host))
            return uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
        return url;
    }
}
