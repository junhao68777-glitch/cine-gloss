namespace CineGloss.Presentation.Settings;

public sealed class AboutViewModel
{
    public const string SourceUrl = "https://github.com/junhao68777-glitch/cine-gloss";
    public const string ReleasesUrl = "https://github.com/junhao68777-glitch/cine-gloss/releases";
    public const string DataSourceText = "影视资料来自 TMDB；本产品与 TMDB 无隶属关系";

    public AboutViewModel(string informationalVersion)
    {
        var isDev = string.IsNullOrWhiteSpace(informationalVersion) ||
                    informationalVersion.StartsWith("0.0.0-dev", StringComparison.OrdinalIgnoreCase);
        VersionText = isDev ? "CineGloss 开发版" : $"CineGloss {informationalVersion}";
        UpdateRowText = isDev ? "开发版不检查更新" : string.Empty;
    }

    public string VersionText { get; }
    public string UpdateRowText { get; }
}
