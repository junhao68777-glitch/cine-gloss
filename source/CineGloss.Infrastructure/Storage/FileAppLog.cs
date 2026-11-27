using System.Globalization;
using CineGloss.Core.Abstractions;

namespace CineGloss.Infrastructure.Storage;

public sealed class FileAppLog : IAppLog
{
    private readonly object gate = new();
    private readonly string directory;
    private readonly IClock clock;
    private DateOnly lastPruned;

    public FileAppLog(string logsDirectory, IClock clock)
    {
        directory = Directory.CreateDirectory(logsDirectory).FullName;
        this.clock = clock;
        Prune(DateOnly.FromDateTime(clock.UtcNow.LocalDateTime));
    }

    public void Write(string eventName, string fields)
    {
        lock (gate)
        {
            var timestamp = clock.UtcNow.ToLocalTime();
            var date = DateOnly.FromDateTime(timestamp.DateTime);
            if (date != lastPruned)
                Prune(date);

            var path = Path.Combine(directory, FormattableString.Invariant($"cinegloss-{date:yyyyMMdd}.log"));
            var data = $"{eventName} {fields}".Replace('\r', ' ').Replace('\n', ' ');
            var line = FormattableString.Invariant($"{timestamp:yyyy-MM-ddTHH:mm:ss.fffzzz} {data}{Environment.NewLine}");
            File.AppendAllText(path, line);
        }
    }

    private void Prune(DateOnly date)
    {
        const string prefix = "cinegloss-";
        var cutoff = date.AddDays(-7);
        foreach (var path in Directory.EnumerateFiles(directory, "cinegloss-*.log"))
        {
            var dateText = Path.GetFileNameWithoutExtension(path).AsSpan(prefix.Length);
            if (DateOnly.TryParseExact(dateText, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fileDate)
                && fileDate < cutoff)
                File.Delete(path);
        }

        lastPruned = date;
    }
}
