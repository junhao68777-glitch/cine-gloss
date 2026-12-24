using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Views;
using Android.Window;
using CineGloss.App.Android.Shell;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Pages.Settings;

[Activity(Name = "com.cinegloss.app.AiSettingsActivity", Exported = false,
    Theme = "@android:style/Theme.Material.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.UiMode |
        ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden)]
public sealed class AiSettingsActivity : Activity
{
    private SettingsPage page = null!;
    private BackCallback back = null!;

    private bool IsTablet => (Resources?.Configuration?.SmallestScreenWidthDp ?? 0) >= Dimens.TabletBreakpoint;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        RequestedOrientation = IsTablet ? ScreenOrientation.Unspecified : ScreenOrientation.Portrait;
        SystemBars.Configure(Window!);

        page = new SettingsPage(this, MainApplication.Services, IsTablet, _ => { }, group: "ai", exit: Finish);
        page.SetBackgroundColor(Palette.Background);
        page.SetOnApplyWindowInsetsListener(new InsetsListener());
        SetContentView(page);

        back = new BackCallback(() =>
        {
            if (!page.HandleBack())
                Finish();
        });
        OnBackInvokedDispatcher!.RegisterOnBackInvokedCallback(0, back);
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        RequestedOrientation = IsTablet ? ScreenOrientation.Unspecified : ScreenOrientation.Portrait;
        page.SetTabletLayout(IsTablet);
    }

    protected override void OnDestroy()
    {
        OnBackInvokedDispatcher!.UnregisterOnBackInvokedCallback(back);
        back.Dispose();
        base.OnDestroy();
    }

    private sealed class BackCallback(Action action) : Java.Lang.Object, IOnBackInvokedCallback
    {
        public void OnBackInvoked() => action();
    }

    private sealed class InsetsListener : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
        {
            var bars = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
            v.SetPadding(bars.Left, bars.Top, bars.Right, bars.Bottom);
            return insets;
        }
    }
}
