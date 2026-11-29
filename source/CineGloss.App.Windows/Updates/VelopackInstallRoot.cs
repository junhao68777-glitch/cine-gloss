using CineGloss.Infrastructure.Storage;
using Velopack.Locators;

namespace CineGloss.App.Windows.Updates;

internal static class VelopackInstallRoot
{
    /// <summary>The Velopack install or portable folder; null for development runs that Velopack did not install.</summary>
    public static InstallRoot? Get()
    {
        try
        {
            var locator = VelopackLocator.Current;
            if ((!locator.IsPortable && locator.CurrentlyInstalledVersion is null) ||
                string.IsNullOrEmpty(locator.RootAppDir))
                return null;
            return new InstallRoot(locator.RootAppDir, locator.IsPortable);
        }
        catch (Exception)
        {
            // A broken locator must not stop the app from starting; fall back to the v1.0 data folder.
            return null;
        }
    }
}
