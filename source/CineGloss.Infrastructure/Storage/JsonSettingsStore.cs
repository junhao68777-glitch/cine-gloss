using System.Text.Json;
using System.Text.Json.Serialization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;

namespace CineGloss.Infrastructure.Storage;

public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly object gate = new();
    private readonly string file;
    private AppSettings current;

    public JsonSettingsStore(string settingsFile)
    {
        file = Path.GetFullPath(settingsFile);
        current = Load();
    }

    public AppSettings Current
    {
        get { lock (gate) return current; }
    }

    public event EventHandler? Changed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        lock (gate)
        {
            var next = Normalize(change(current));
            var temporaryFile = file + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(temporaryFile, JsonSerializer.Serialize(next, Options));
            File.Move(temporaryFile, file, overwrite: true);
            current = next;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private AppSettings Load()
    {
        if (!File.Exists(file))
            return new AppSettings();

        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file), Options)
                ?? throw new JsonException("Settings must be a JSON object.");
            return Normalize(settings);
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            File.Copy(file, file + ".bad", overwrite: true);
            return new AppSettings();
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        var playback = settings.Playback ?? new PlaybackSettings();
        if (playback.WatchedThresholdPercent is not (3 or 5 or 10))
            playback = playback with { WatchedThresholdPercent = 3 };

        var subtitle = settings.Subtitle ?? new SubtitleSettings();
        if (!Enum.IsDefined(subtitle.DisplayMode))
            subtitle = subtitle with { DisplayMode = SubtitleDisplayMode.Original };
        if (!Enum.IsDefined(subtitle.OriginalSize))
            subtitle = subtitle with { OriginalSize = SubtitleTextSize.Medium };
        if (!Enum.IsDefined(subtitle.TranslationSize))
            subtitle = subtitle with { TranslationSize = SubtitleTextSize.Medium };
        if (!Enum.IsDefined(subtitle.BottomOffset))
            subtitle = subtitle with { BottomOffset = SubtitleBottomOffset.Standard };

        var lookup = settings.Lookup ?? new LookupSettings();
        return settings with { Playback = playback, Subtitle = subtitle, Lookup = lookup };
    }
}
