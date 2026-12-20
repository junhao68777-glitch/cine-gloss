using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;
#if CINEGLOSS_SELFTEST
using CineGloss.App.Android.SelfTest;
#endif

namespace CineGloss.App.Android.Home;

[Activity(Name = "com.cinegloss.app.MainActivity", MainLauncher = true, Exported = true,
    LaunchMode = LaunchMode.SingleTask, Theme = "@android:style/Theme.Material.NoActionBar")]
public sealed class MainActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        var home = new HomeLayout(this)
        {
            Orientation = Orientation.Vertical
        };
        home.SetBackgroundColor(Color.Rgb(10, 10, 13));
        home.SetGravity(GravityFlags.Center);
        home.AddView(CreateText("CineGloss"));
        home.AddView(CreateText(AppVersion.Informational));
        SetContentView(home);

#if CINEGLOSS_SELFTEST
        _ = AppSelfTest.RunAsync(MainApplication.Services);
#endif
    }

    private TextView CreateText(string text)
    {
        var view = new TextView(this) { Text = text };
        view.SetTextColor(Color.White);
        return view;
    }

    private sealed class HomeLayout(Context context) : LinearLayout(context)
    {
        public override WindowInsets? OnApplyWindowInsets(WindowInsets? insets)
        {
            if (insets is null)
                return base.OnApplyWindowInsets(insets);

            var contentInsets = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
            SetPadding(contentInsets.Left, contentInsets.Top, contentInsets.Right, contentInsets.Bottom);
            return insets;
        }
    }
}
