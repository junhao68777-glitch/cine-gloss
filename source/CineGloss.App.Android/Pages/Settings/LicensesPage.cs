using System.Text;
using Android.Content;
using Android.Content.Res;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Pages.Settings;

/// <summary>
/// The license texts packaged under assets/licenses, readable offline.
/// They add up to some 300 KB, so each paragraph is its own list row.
/// </summary>
internal sealed class LicensesPage : FrameLayout
{
    private const string Folder = "licenses";
    // A paragraph without blank lines, as in the runtime notices, is cut so that no row gets huge.
    private const int MaxRowLength = 2000;
    private readonly RecyclerView list;

    public LicensesPage(Context context) : base(context)
    {
        list = new RecyclerView(context) { VerticalScrollBarEnabled = true };
        list.SetLayoutManager(new LinearLayoutManager(context));
        AddView(list, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        var assets = Context!.Assets!;
        try
        {
            var rows = await Task.Run(() => Read(assets));
            list.SetAdapter(new Adapter(rows));
        }
        catch (Exception error) when (error is IOException or Java.IO.IOException)
        {
            var message = ControlHelpers.Text(Context!, "无法读取许可文件", TextRole.Body);
            message.SetTextColor(Palette.SecondaryText);
            AddView(message);
        }
    }

    private static List<Row> Read(AssetManager assets)
    {
        var rows = new List<Row>();
        foreach (var name in ReadText(assets, "index.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            rows.Add(new Row(name, IsTitle: true));
            foreach (var paragraph in ReadText(assets, name).Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
                AddParagraph(rows, paragraph.Trim('\n'));
        }
        return rows;
    }

    private static void AddParagraph(List<Row> rows, string paragraph)
    {
        if (paragraph.Trim().Length == 0)
            return;
        var row = new StringBuilder();
        foreach (var line in paragraph.Split('\n'))
        {
            if (row.Length > 0 && row.Length + line.Length > MaxRowLength)
            {
                rows.Add(new Row(row.ToString(), IsTitle: false));
                row.Clear();
            }
            if (row.Length > 0)
                row.Append('\n');
            row.Append(line);
        }
        rows.Add(new Row(row.ToString(), IsTitle: false));
    }

    private static string ReadText(AssetManager assets, string name)
    {
        using var stream = assets.Open($"{Folder}/{name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r", string.Empty);
    }

    private sealed record Row(string Text, bool IsTitle);

    private sealed class Adapter(IReadOnlyList<Row> rows) : RecyclerView.Adapter
    {
        public override int ItemCount => rows.Count;

        public override int GetItemViewType(int position) => rows[position].IsTitle ? 1 : 0;

        public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
        {
            var context = parent.Context!;
            var title = viewType == 1;
            var text = ControlHelpers.Text(context, string.Empty, title ? TextRole.SettingsGroupName : TextRole.Caption);
            text.LayoutParameters = new RecyclerView.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, title ? Dimens.Space20 : 0),
                BottomMargin = Dimens.Dp(context, Dimens.Space10)
            };
            text.SetTextIsSelectable(true);
            return new Holder(text);
        }

        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position) =>
            ((TextView)holder.ItemView).Text = rows[position].Text;

        // A recycled TextView loses its text selection unless it is re-enabled once attached again.
        public override void OnViewAttachedToWindow(Java.Lang.Object holder)
        {
            base.OnViewAttachedToWindow(holder);
            if (holder is Holder { ItemView: { } view })
            {
                view.Enabled = false;
                view.Enabled = true;
            }
        }
    }

    private sealed class Holder(View view) : RecyclerView.ViewHolder(view);
}
