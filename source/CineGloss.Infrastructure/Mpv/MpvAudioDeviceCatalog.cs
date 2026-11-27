using System.Runtime.InteropServices;
using System.Text.Json;
using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

public sealed class MpvAudioDeviceCatalog : IAudioDeviceCatalog
{
    public IReadOnlyList<AudioDevice> List()
    {
        var handle = MpvNative.Create();
        if (handle == 0)
            throw new InvalidOperationException("Could not create libmpv audio catalog.");

        try
        {
            MpvException.Check(MpvNative.SetOptionString(handle, "vo", "null"));
            MpvException.Check(MpvNative.SetOptionString(handle, "ao", "null"));
            MpvException.Check(MpvNative.SetOptionString(handle, "idle", "yes"));
            MpvException.Check(MpvNative.Initialize(handle));
            var value = MpvNative.GetPropertyString(handle, "audio-device-list");
            try { return Parse(Marshal.PtrToStringUTF8(value)); }
            finally { MpvNative.Free(value); }
        }
        finally { MpvNative.TerminateDestroy(handle); }
    }

    private static IReadOnlyList<AudioDevice> Parse(string? json)
    {
        List<AudioDevice> devices = [new("auto", "Default")];
        if (json is null)
            return devices;

        using var document = JsonDocument.Parse(json);
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var name = MpvTrackListParser.ReadString(item, "name");
            var description = MpvTrackListParser.ReadString(item, "description");
            if (name == "auto" && description is not null)
                devices[0] = new(name, description);
            else if (name?.StartsWith("wasapi/", StringComparison.Ordinal) == true)
                devices.Add(new(name, description ?? "WASAPI"));
        }
        return devices;
    }
}
