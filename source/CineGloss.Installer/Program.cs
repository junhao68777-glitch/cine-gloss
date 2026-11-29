using System.Windows;
using CineGloss.Installer.Core;
using Microsoft.Win32;

namespace CineGloss.Installer;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var arguments = InstallerArguments.Parse(args);
        if (arguments is null)
            return SilentInstall.BadArguments;
        var context = InstallerContext.Create(arguments);
        if (arguments.Silent)
            return SilentInstall.RunAsync(context).GetAwaiter().GetResult();

        var dark = IsDarkTheme();
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        foreach (var name in new[] { dark ? "Dark" : "Light", "Controls" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Themes/{name}.xaml", UriKind.Absolute),
            });
        return app.Run(new MainWindow(context, dark));
    }

    /// <summary>Windows "app mode"; light when the value cannot be read. <c>CINEGLOSS_INSTALLER_THEME</c> overrides it for screenshots.</summary>
    private static bool IsDarkTheme()
    {
        var forced = Environment.GetEnvironmentVariable("CINEGLOSS_INSTALLER_THEME");
        if (forced is "light" or "dark")
            return forced == "dark";
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
    }
}
