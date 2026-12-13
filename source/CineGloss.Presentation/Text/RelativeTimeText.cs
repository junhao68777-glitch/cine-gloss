namespace CineGloss.Presentation.Text;

public static class RelativeTimeText
{
    public static string Format(DateTimeOffset then, DateTimeOffset now)
    {
        var age = now - then;
        if (age < TimeSpan.FromMinutes(1)) return "刚刚";
        if (age < TimeSpan.FromHours(1)) return $"{(int)age.TotalMinutes} 分钟前";
        if (age < TimeSpan.FromDays(1)) return $"{(int)age.TotalHours} 小时前";
        var local = then.ToOffset(now.Offset);
        return $"{local.Month}月{local.Day}日";
    }
}
