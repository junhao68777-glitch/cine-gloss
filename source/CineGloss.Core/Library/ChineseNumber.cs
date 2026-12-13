using System.Globalization;

namespace CineGloss.Core.Library;

public static class ChineseNumber
{
    public static int? Parse(string text)
    {
        if (text.Length is < 1 or > 3)
            return null;
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            return number;

        var ten = text.IndexOf('十');
        if (ten < 0)
            return text.Length == 1 ? Digit(text[0]) : null;
        if (ten > 1 || text.Length > ten + 2)
            return null;

        int? tens = ten == 0 ? 1 : Digit(text[0]);
        int? units = ten == text.Length - 1 ? 0 : Digit(text[ten + 1]);
        return tens * 10 + units;
    }

    private static int? Digit(char character) => character switch
    {
        '一' => 1,
        '二' or '两' => 2,
        '三' => 3,
        '四' => 4,
        '五' => 5,
        '六' => 6,
        '七' => 7,
        '八' => 8,
        '九' => 9,
        _ => null,
    };
}
