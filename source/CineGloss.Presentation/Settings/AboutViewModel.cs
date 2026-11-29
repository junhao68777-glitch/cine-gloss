using CineGloss.Core.Abstractions;

namespace CineGloss.Presentation.Settings;

public sealed class AboutViewModel
{
    public const string SourceUrl = "https://github.com/junhao68777-glitch/cine-gloss";
    public const string ReleasesUrl = "https://github.com/junhao68777-glitch/cine-gloss/releases";
    public const string DataSourceText = "影视资料来自 TMDB；本产品与 TMDB 无隶属关系";

    public AboutViewModel(string informationalVersion, IAppUpdater updater)
    {
        ArgumentNullException.ThrowIfNull(updater);
        IsPortable = updater.Support == UpdateSupport.Portable;
        var isDev = string.IsNullOrWhiteSpace(informationalVersion) ||
                    informationalVersion.StartsWith("0.0.0-dev", StringComparison.OrdinalIgnoreCase);

        VersionText = updater.Support switch
        {
            UpdateSupport.Installed => $"CineGloss {updater.CurrentVersion ?? informationalVersion}",
            UpdateSupport.Portable => $"CineGloss {updater.CurrentVersion ?? informationalVersion}（便携版）",
            _ => isDev ? "CineGloss 开发版" : $"CineGloss {informationalVersion}"
        };

        UpdateRowText = updater.Support switch
        {
            UpdateSupport.Installed => string.Empty,
            UpdateSupport.Portable => "便携版不自动更新，请到 GitHub 发布页下载新版本",
            _ => "开发版不检查更新"
        };
    }

    public bool IsPortable { get; }
    public string VersionText { get; }
    public string UpdateRowText { get; }
}
