namespace CineGloss.Presentation.Player.Translation.Trace;

public static class PathText
{
    public static string EllipsizeMiddle(string path, int maxChars)
    {
        if (string.IsNullOrEmpty(path) || maxChars <= 0 || path.Length <= maxChars)
            return path ?? "";
        if (maxChars == 1)
            return "…";
        var head = (maxChars - 1) / 2;
        var tail = maxChars - 1 - head;
        return string.Concat(path.AsSpan(0, head), "…", path.AsSpan(path.Length - tail));
    }
}
