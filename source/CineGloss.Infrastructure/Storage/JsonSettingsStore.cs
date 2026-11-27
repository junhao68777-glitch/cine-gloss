using System.Text.Json;
using CineGloss.Core.Abstractions;

namespace CineGloss.Infrastructure.Storage;

public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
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

        return settings with { Playback = playback };
    }
}
