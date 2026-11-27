namespace CineGloss.Core.Abstractions;

public interface ISettingsStore
{
    AppSettings Current { get; }
    void Update(Func<AppSettings, AppSettings> change);
    event EventHandler? Changed;
}
