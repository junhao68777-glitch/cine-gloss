namespace CineGloss.Presentation.Player.Translation.Trace;

public static class JsonHighlighter
{
    public static CodeLine Line(string text)
    {
        if (string.IsNullOrEmpty(text))
            return new CodeLine([]);

        var spans = new List<CodeSpan>();
        var i = 0;
        var len = text.Length;

        while (i < len)
        {
            var ch = text[i];

            if (char.IsWhiteSpace(ch))
            {
                var start = i;
                while (i < len && char.IsWhiteSpace(text[i]))
                    i++;
                spans.Add(new CodeSpan(text[start..i], CodeKind.Plain));
                continue;
            }

            if (ch == '"')
            {
                var start = i;
                i++;
                while (i < len)
                {
                    if (text[i] == '\\' && i + 1 < len)
                    {
                        i += 2;
                        continue;
                    }
                    if (text[i] == '"')
                    {
                        i++;
                        break;
                    }
                    i++;
                }

                var look = i;
                while (look < len && char.IsWhiteSpace(text[look]))
                    look++;
                var kind = look < len && text[look] == ':' ? CodeKind.Key : CodeKind.String;
                spans.Add(new CodeSpan(text[start..i], kind));
                continue;
            }

            if (ch is '{' or '}' or '[' or ']' or ':' or ',')
            {
                spans.Add(new CodeSpan(text[i..(i + 1)], CodeKind.Punct));
                i++;
                continue;
            }

            if (ch == '-' || char.IsAsciiDigit(ch))
            {
                var start = i;
                i++;
                while (i < len && (char.IsAsciiDigit(text[i]) || text[i] is '.' or 'e' or 'E' or '+' or '-'))
                    i++;
                spans.Add(new CodeSpan(text[start..i], CodeKind.Number));
                continue;
            }

            if (MatchLiteral(text, i, "true"))
            {
                spans.Add(new CodeSpan("true", CodeKind.Literal));
                i += 4;
                continue;
            }
            if (MatchLiteral(text, i, "false"))
            {
                spans.Add(new CodeSpan("false", CodeKind.Literal));
                i += 5;
                continue;
            }
            if (MatchLiteral(text, i, "null"))
            {
                spans.Add(new CodeSpan("null", CodeKind.Literal));
                i += 4;
                continue;
            }

            var plainStart = i;
            i++;
            while (i < len && !char.IsWhiteSpace(text[i]) && text[i] is not ('"' or '{' or '}' or '[' or ']' or ':' or ','))
                i++;
            spans.Add(new CodeSpan(text[plainStart..i], CodeKind.Plain));
        }

        return new CodeLine(spans);
    }

    private static bool MatchLiteral(string text, int index, string literal)
    {
        if (index + literal.Length > text.Length)
            return false;
        if (!text.AsSpan(index, literal.Length).SequenceEqual(literal))
            return false;
        var after = index + literal.Length;
        return after == text.Length || !char.IsLetterOrDigit(text[after]) && text[after] != '_';
    }
}
