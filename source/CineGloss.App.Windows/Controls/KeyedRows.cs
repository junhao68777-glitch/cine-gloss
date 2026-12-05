using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// Keeps one row element per key inside a panel and updates rows in place, so controls such as
/// <see cref="ProgressBar"/> are not recreated (and do not restart from zero) on every refresh.
/// </summary>
internal sealed class KeyedRows<TKey, TItem, TRow>(
    Panel host,
    Func<TItem, TKey> keyOf,
    Func<TItem, TRow> create,
    Action<TRow, TItem> update,
    Func<TRow, UIElement> elementOf) where TKey : notnull
{
    private readonly List<TKey> order = [];
    private readonly Dictionary<TKey, TRow> rows = new();

    public void Show(IReadOnlyList<TItem> items)
    {
        var keys = new List<TKey>(items.Count);
        foreach (var item in items)
            keys.Add(keyOf(item));

        if (!keys.SequenceEqual(order))
        {
            host.Children.Clear();
            var kept = new Dictionary<TKey, TRow>();
            for (var i = 0; i < items.Count; i++)
            {
                if (kept.ContainsKey(keys[i]))
                    continue;
                var row = rows.TryGetValue(keys[i], out var existing) ? existing : create(items[i]);
                kept[keys[i]] = row;
                host.Children.Add(elementOf(row));
            }
            rows.Clear();
            foreach (var pair in kept)
                rows[pair.Key] = pair.Value;
            order.Clear();
            order.AddRange(kept.Keys);
        }

        foreach (var item in items)
            update(rows[keyOf(item)], item);
    }

    public void Clear()
    {
        host.Children.Clear();
        rows.Clear();
        order.Clear();
    }
}
