using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using Xunit;

namespace CineGloss.Core.Tests.MediaServers;

public sealed class MediaServerRulesTests
{
    [Fact]
    public void Merge_prefers_local_title_and_absorbs_server_titles()
    {
        var candidates = new[] { new TitleCandidate(5, false), new TitleCandidate(3, true), new TitleCandidate(7, true) };
        Assert.Equal(5L, TitleMergePlanner.ChooseExisting(candidates));
        Assert.Equal(3L, TitleMergePlanner.ChooseExisting([candidates[1], candidates[2]]));
        Assert.Equal(new long[] { 3, 7 }, TitleMergePlanner.TitlesToAbsorb(5, candidates));
    }

    [Fact]
    public void Server_group_key_uses_server_and_item_without_tmdb()
    {
        Assert.Equal("srv:s1:i1", TitleMergePlanner.ServerGroupKey(MediaKind.Tv, null, "s1", "i1"));
        Assert.Equal("tmdb:movie:12", TitleMergePlanner.ServerGroupKey(MediaKind.Movie, 12, "s1", "i1"));
    }

    [Fact]
    public void Progress_resolver_ignores_own_push_within_one_minute()
    {
        var pushed = DateTimeOffset.UtcNow;
        var local = new WatchRecord("m1", pushed.AddHours(-1), TimeSpan.FromMinutes(5), null, false);
        var remote = new ServerUserData(3000000000, false, pushed.AddSeconds(30));
        Assert.Equal(RemoteDecision.KeepLocal, ProgressConflictResolver.Resolve(local, pushed, null, remote));
    }

    [Theory]
    [InlineData(-86400, RemoteDecision.KeepLocal)]
    [InlineData(0, RemoteDecision.KeepLocal)]
    [InlineData(60, RemoteDecision.KeepLocal)]
    [InlineData(61, RemoteDecision.TakeRemote)]
    public void Deleted_record_returns_only_after_being_watched_again(int secondsAfterDeletion, RemoteDecision expected)
    {
        var deleted = new DateTimeOffset(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);
        var remote = new ServerUserData(3000000000, false, deleted.AddSeconds(secondsAfterDeletion));
        Assert.Equal(expected, ProgressConflictResolver.Resolve(null, null, deleted, remote));
        Assert.Equal(RemoteDecision.TakeRemote, ProgressConflictResolver.Resolve(null, null, null, remote));
    }

    [Fact]
    public void Pending_progress_is_discarded_when_server_is_newer()
    {
        var recorded = DateTimeOffset.UtcNow;
        var pending = new PendingProgress("m1", "i1", "source", TimeSpan.FromMinutes(1), false, recorded);
        Assert.Equal(PendingDecision.Discard,
            ProgressConflictResolver.ResolvePending(pending, new ServerUserData(0, false, recorded.AddSeconds(1))));
        Assert.Equal(PendingDecision.Replay, ProgressConflictResolver.ResolvePending(pending, null));
    }

    [Fact]
    public void Newer_remote_progress_preserves_position_and_timestamp()
    {
        var now = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
        var position = TimeSpan.FromMinutes(5);
        var duration = TimeSpan.FromMinutes(45);
        var local = new WatchRecord("m1", now.AddMinutes(-1), TimeSpan.Zero, duration, false);
        var data = new ServerUserData(position.Ticks, true, now);
        Assert.Equal(RemoteDecision.TakeRemote, ProgressConflictResolver.Resolve(local, null, null, data));
        Assert.Equal(RemoteDecision.KeepLocal, ProgressConflictResolver.Resolve(local with { LastWatchedUtc = now }, null, null, data));
        Assert.Equal(new WatchRecord("m1", now, position, duration, true), ProgressConflictResolver.ToRecord("m1", data, duration));
    }

    [Fact]
    public void Picker_falls_back_to_online_server()
    {
        var copies = new[]
        {
            new PlaybackCopy("local", @"D:\missing.mkv", null, true),
            new PlaybackCopy("remote", "cinegloss-server://s/i", 2, false)
        };
        var statuses = new Dictionary<long, ServerStatus> { [2] = new(2, "s", "NAS", ServerKind.Jellyfin, ServerState.Online) };
        var result = PlaybackCopyPicker.Pick(copies, null, _ => false, id => statuses.GetValueOrDefault(id));
        Assert.Equal("remote", result.Copy?.MediaId);
        Assert.True(result.LocalFellBack);
    }

    [Fact]
    public void Picker_uses_preference_and_reports_unavailable_sources()
    {
        var local = new PlaybackCopy("local", @"D:\video.mkv", null, false);
        var remote = new PlaybackCopy("remote", "cinegloss-server://s/i", 2, false);
        var status = new ServerStatus(2, "s", "NAS", ServerKind.Emby, ServerState.Online);
        Assert.Equal(local, PlaybackCopyPicker.Pick([local, remote], null, _ => true, _ => status).Copy);
        Assert.Equal(remote, PlaybackCopyPicker.Pick([local, remote], "2", _ => true, _ => status).Copy);
        Assert.Equal(new MediaAvailability(AvailabilityKind.ServerOffline, "NAS"),
            PlaybackCopyPicker.Pick([remote], null, _ => false, _ => status with { State = ServerState.Offline }).Reason);
        Assert.Equal(AvailabilityKind.MissingFile,
            PlaybackCopyPicker.Pick([local], null, _ => false, _ => null).Reason.Kind);
    }

    [Fact]
    public void Tech_mapper_counts_only_english_text_subtitles()
    {
        var source = new ServerMediaSource("source", "mkv", null,
        [
            new(0, "Video", "hevc", null, null, false, false, 3840, 2160, null, "DOVIWithHDR10", null, null),
            new(1, "Audio", "eac3", null, null, false, false, null, null, null, null, 6, null),
            new(2, "Subtitle", "srt", "eng", null, true, false, null, null, null, null, null, null),
            new(3, "Subtitle", "pgssub", "eng", null, true, false, null, null, null, null, null, null),
            new(4, "Subtitle", "srt", "chi", null, true, false, null, null, null, null, null, null)
        ]);
        var tech = ServerTechMapper.ToTech(source, 600000000);
        Assert.Equal(VideoDynamicRange.DolbyVision, tech.DynamicRange);
        Assert.Equal("eac3", tech.AudioCodec);
        Assert.Equal(6, tech.AudioChannels);
        Assert.Equal(1, tech.EnglishSubtitleTracks);
        Assert.Equal(TimeSpan.FromMinutes(1), tech.Duration);
        Assert.Equal(VideoDynamicRange.Hdr10, ServerTechMapper.ToRange("HDR 10", null));
    }

    [Fact]
    public void Server_item_path_round_trips()
    {
        var path = ServerItemPath.Format("Server", "item/1");
        Assert.True(ServerItemPath.TryParse(path, out var server, out var item));
        Assert.Equal("Server", server);
        Assert.Equal("item/1", item);
        Assert.False(ServerItemPath.TryParse(@"D:\a.mkv", out _, out _));
        Assert.False(ServerItemPath.TryParse("cinegloss-server://server/", out _, out _));
    }
}
