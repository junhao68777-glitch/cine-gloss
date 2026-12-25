using System.Globalization;
using CineGloss.Core.Library;

namespace CineGloss.Presentation.Library;

/// <summary>One cell of the detail page's "资料" block (UX-BRW-12). Several names are joined by line breaks.</summary>
public sealed record FactItem(string Label, string Value);

/// <summary>One round cast card: name, character (kept in English) and the cached photo, if any.</summary>
public sealed record CastItem(string Name, string? Character, string? PhotoPath);

/// <summary>Builds the "资料" cells from TMDB data; cells with no data are left out.</summary>
public static class TitleFacts
{
    public static IReadOnlyList<FactItem> Build(LibraryTitleDetail detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        var facts = new List<FactItem>(8);
        var isTv = detail.Summary.Kind == MediaKind.Tv;

        if (isTv)
            AddNames(facts, "主创", detail.Creators);
        else
            AddNames(facts, "导演", detail.Directors);
        if (!isTv)
            AddNames(facts, "编剧", detail.Writers);
        AddNames(facts, "配乐", detail.Composers);

        if (FormatDate(detail.Summary.ReleaseDate) is { } date)
            facts.Add(new(isTv ? "首播" : "上映", date));
        if (isTv)
        {
            if (detail.SeasonCount is > 0 and var seasons)
                facts.Add(new("季数", string.Create(CultureInfo.InvariantCulture, $"{seasons} 季")));
        }
        else if (detail.RuntimeMinutes is > 0 and var minutes)
        {
            facts.Add(new("片长", string.Create(CultureInfo.InvariantCulture, $"{minutes} 分钟")));
        }

        if (!string.IsNullOrWhiteSpace(detail.Certification))
        {
            var region = RegionName(detail.CertificationRegion);
            facts.Add(new("分级", region is null ? detail.Certification : $"{detail.Certification}（{region}）"));
        }

        if (detail.Countries.Count > 0)
            facts.Add(new("出品", string.Join("、", detail.Countries.Select(code => RegionName(code) ?? code))));

        if (detail.Summary.Rating is { } rating)
        {
            var score = rating.ToString("0.0#", CultureInfo.InvariantCulture);
            facts.Add(new(detail.IsServerSource ? "评分" : "TMDB 评分", detail.VoteCount is > 0 and var votes
                ? string.Create(CultureInfo.InvariantCulture, $"{score} · {votes:N0} 人评分")
                : score));
        }

        return facts;
    }

    /// <summary>"2013-07-11" → "2013 年 7 月 11 日"; a bare year or month is kept as far as it goes.</summary>
    public static string? FormatDate(string? isoDate)
    {
        if (string.IsNullOrWhiteSpace(isoDate))
            return null;
        if (DateOnly.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            return string.Create(CultureInfo.InvariantCulture, $"{day.Year} 年 {day.Month} 月 {day.Day} 日");
        return isoDate.Length >= 4 && int.TryParse(isoDate.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            ? string.Create(CultureInfo.InvariantCulture, $"{year} 年")
            : null;
    }

    /// <summary>Chinese name for common ISO 3166-1 codes; null for unknown codes, so callers can fall back to the code.</summary>
    public static string? RegionName(string? code) => code?.ToUpperInvariant() switch
    {
        "US" => "美国",
        "GB" => "英国",
        "CN" => "中国大陆",
        "HK" => "中国香港",
        "TW" => "中国台湾",
        "JP" => "日本",
        "KR" => "韩国",
        "FR" => "法国",
        "DE" => "德国",
        "IT" => "意大利",
        "ES" => "西班牙",
        "CA" => "加拿大",
        "AU" => "澳大利亚",
        "NZ" => "新西兰",
        "IE" => "爱尔兰",
        "IN" => "印度",
        "RU" => "俄罗斯",
        "MX" => "墨西哥",
        "BR" => "巴西",
        "SE" => "瑞典",
        "DK" => "丹麦",
        "NO" => "挪威",
        "FI" => "芬兰",
        "NL" => "荷兰",
        "BE" => "比利时",
        "CH" => "瑞士",
        "AT" => "奥地利",
        "PL" => "波兰",
        "CZ" => "捷克",
        "HU" => "匈牙利",
        "IS" => "冰岛",
        "ZA" => "南非",
        "TH" => "泰国",
        "SG" => "新加坡",
        "MA" => "摩洛哥",
        "MT" => "马耳他",
        "HR" => "克罗地亚",
        _ => null
    };

    private static void AddNames(List<FactItem> facts, string label, IReadOnlyList<string> names)
    {
        if (names.Count > 0)
            facts.Add(new(label, string.Join("\n", names)));
    }
}
