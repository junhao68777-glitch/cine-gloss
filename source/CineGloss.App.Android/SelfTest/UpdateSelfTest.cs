#if CINEGLOSS_SELFTEST
using CineGloss.Core.Abstractions;
using CineGloss.Core.Updates;
using CineGloss.Presentation.Settings;

namespace CineGloss.App.Android.SelfTest;

/// <summary>Stands in for the release list so that the update notice can be shown without publishing anything.</summary>
internal sealed class UpdateSelfTest(IReleaseFeed real) : IReleaseFeed
{
    private const string NewVersion = "1.1.0";
    private volatile string source = "real";

    public static async Task ApplyCommandAsync(AppServices services, string action, CancellationToken ct)
    {
        if (action is not ("new" or "latest" or "fail" or "real"))
            return;
        services.Get<UpdateSelfTest>().source = action;
        services.Get<IAppLog>().Write("update.selftest", $"source={action}");
        if (action != "real")
            await services.Get<ReleaseUpdateViewModel>().CheckQuietlyAsync(ct);
    }

    public Task<IReadOnlyList<ReleaseInfo>> GetAsync(CancellationToken ct) => source switch
    {
        "new" => Task.FromResult<IReadOnlyList<ReleaseInfo>>([Release()]),
        "latest" => Task.FromResult<IReadOnlyList<ReleaseInfo>>([]),
        "fail" => Task.FromException<IReadOnlyList<ReleaseInfo>>(new HttpRequestException("Self-test update failure")),
        _ => real.GetAsync(ct)
    };

    private static ReleaseInfo Release()
    {
        var tag = $"android-v{NewVersion}";
        var name = $"CineGloss-android-{NewVersion}.apk";
        var url = $"{AboutViewModel.SourceUrl}/releases/download/{tag}/{name}";
        return new ReleaseInfo(tag, IsDraft: false, IsPrerelease: false, [new ReleaseAsset(name, url)]);
    }
}
#endif
