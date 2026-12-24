using Android.App;
using Android.Content;
using Android.OS;
using CineGloss.App.Android.Home;
using CineGloss.App.Android.Playback;
using CineGloss.App.Android.Player;

namespace CineGloss.App.Android.Translation;

[Activity(Name = "com.cinegloss.app.TranslationEntryActivity", Exported = false,
    Theme = "@android:style/Theme.NoDisplay", NoHistory = true)]
public sealed class TranslationEntryActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (TranslationLink.TryRead(Intent, out var mediaId, out var trackId))
        {
            var hasPlayer = MainApplication.Services.Get<PlayerHost>().Current is not null;
            var target = hasPlayer ? typeof(PlayerActivity) : typeof(MainActivity);
            using var forward = TranslationLink.For(this, target, mediaId, trackId);
            StartActivity(forward);
        }
        Finish();
    }
}
