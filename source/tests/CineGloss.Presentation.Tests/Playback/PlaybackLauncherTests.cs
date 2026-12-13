using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Playback;

public sealed class PlaybackLauncherTests
{
    [Fact]
    public void Offline_server_returns_unavailable_with_name()
    {
        var store = new MemoryHistory();
        var launcher = new PlaybackLauncher(new TestSources(), store, store, new OfflineServer());
        var result = Assert.IsType<LaunchResult.Unavailable>(launcher.Prepare("cinegloss-server://server/video"));
        Assert.Equal(new MediaAvailability(AvailabilityKind.ServerOffline, "NAS"), result.Availability);
    }

    private sealed class OfflineServer : IMediaAvailability
    {
        public MediaAvailability Check(string path) => new(AvailabilityKind.ServerOffline, "NAS");
    }

    [Fact]
    public void Missing_file_is_reported()
    {
        var store = new MemoryHistory();
        Assert.IsType<LaunchResult.MissingFile>(new PlaybackLauncher(new TestSources(false), store, store).Prepare("missing.mkv"));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(false, 30)]
    [InlineData(true, null)]
    public void Unfinished_history_resumes(bool? completed, int? minutes)
    {
        const string path = "sample.mkv";
        var store = new MemoryHistory();
        var sources = new TestSources();
        if (completed is { } done)
            store.Save(new(path, DateTimeOffset.UnixEpoch, TimeSpan.FromMinutes(30), TimeSpan.FromHours(1), done));
        var session = Assert.IsType<LaunchResult.Ready>(new PlaybackLauncher(sources, store, store).Prepare(path)).Session;
        Assert.Equal(minutes is { } start ? TimeSpan.FromMinutes(start) : null, session.StartAt);
        Assert.Equal("sample", ((IMediaItemRepository)store).Find(session.MediaId)?.Title);
    }

    [Fact]
    public void From_start_ignores_resume_position()
    {
        const string path = "sample.mkv";
        var store = new MemoryHistory();
        var sources = new TestSources();
        store.Save(new(path, DateTimeOffset.UnixEpoch, TimeSpan.FromMinutes(30), TimeSpan.FromHours(1), false));

        var session = Assert.IsType<LaunchResult.Ready>(new PlaybackLauncher(sources, store, store).Prepare(path, fromStart: true)).Session;

        Assert.Null(session.StartAt);
    }
}
