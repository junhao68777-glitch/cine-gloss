namespace CineGloss.Core.Playback;

public sealed record AudioDevice(string Name, string Description);

public interface IAudioDeviceCatalog
{
    IReadOnlyList<AudioDevice> List();
}
