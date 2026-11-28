using CineGloss.Core.Abstractions;

namespace CineGloss.Presentation.Tests.Fakes;

internal sealed class RecordingLog : IAppLog
{
    public List<(string Event, string Fields)> Entries { get; } = [];
    public void Write(string eventName, string fields)
    {
        lock (Entries)
            Entries.Add((eventName, fields));
    }
}
