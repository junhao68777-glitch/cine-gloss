namespace CineGloss.Presentation.Library;

public readonly record struct ShelfCard(double Start, double Width);

public static class ShelfPaging
{
    public static double Next(IReadOnlyList<ShelfCard> cards, double offset, double viewport, double margin, double maxOffset)
    {
        foreach (var card in cards)
        {
            var start = card.Start - margin;
            if (start > offset + 1 && card.Start + card.Width + margin > offset + viewport + 1)
                return Math.Min(start, maxOffset);
        }
        return maxOffset;
    }

    public static double Previous(IReadOnlyList<ShelfCard> cards, double offset, double viewport, double margin)
    {
        foreach (var card in cards)
        {
            if (card.Start - margin < offset - 1 || card.Start + card.Width + margin > offset + viewport + 1)
                continue;

            var lowerBound = card.Start + card.Width + margin - viewport;
            foreach (var previous in cards)
            {
                var start = previous.Start - margin;
                if (start >= lowerBound - 1)
                    return start < offset - 1 ? Math.Max(0, start) : FindPreviousStart(cards, offset, margin);
            }
        }
        return FindPreviousStart(cards, offset, margin);
    }

    private static double FindPreviousStart(IReadOnlyList<ShelfCard> cards, double offset, double margin)
    {
        for (var index = cards.Count - 1; index >= 0; index--)
        {
            var start = cards[index].Start - margin;
            if (start < offset - 1)
                return Math.Max(0, start);
        }
        return 0;
    }
}
