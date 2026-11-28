using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Mpv;

namespace CineGloss.Infrastructure.Tests.Mpv;

public sealed class MpvTrackListParserTests
{
    [Fact]
    public void Parses_audio_tracks_with_channels_and_codec()
    {
        var tracks = MpvTrackListParser.Parse("""
            [{"id":1,"type":"video","codec":"h264","selected":true},
             {"id":1,"type":"audio","title":"5.1","lang":"en","codec":"ac3","demux-channel-count":6,"default":true,"selected":true},
             {"id":2,"type":"audio","codec":"dts","codec-profile":"DTS-HD MA","demux-channel-count":8},
             {"id":3,"type":"sub","title":"Forced","lang":"en","codec":"subrip","forced":true,"external":false,"src-id":6},
             {"id":4,"type":"sub","title":"clip.srt","codec":"subrip","external":true,"external-filename":"C:\\v\\clip.srt"}]
            """);
        var first = Assert.Single(tracks, t => t.Kind == MediaTrackKind.Audio && t.Id == "1");
        Assert.Equal(("5.1", "en", "ac3", 6, true, true),
            (first.Title, first.Language, first.Codec, first.ChannelCount, first.IsDefault, first.IsSelected));
        var second = Assert.Single(tracks, t => t.Kind == MediaTrackKind.Audio && t.Id == "2");
        Assert.Equal(("DTS-HD MA", (string?)null, false), (second.CodecProfile, second.Title, second.IsSelected));
        var embeddedSub = Assert.Single(tracks, t => t.Kind == MediaTrackKind.Subtitle && t.Id == "3");
        Assert.True(embeddedSub.IsForced);
        Assert.Equal(6, embeddedSub.SourceId);
        var extSub = Assert.Single(tracks, t => t.Kind == MediaTrackKind.Subtitle && t.Id == "4");
        Assert.True(extSub.IsExternal);
        Assert.Equal(@"C:\v\clip.srt", extSub.ExternalFileName);
    }

    [Fact]
    public void Unknown_track_types_are_skipped()
    {
        Assert.Empty(MpvTrackListParser.Parse("""[{"id":1,"type":"unknown"}]"""));
    }

    [Fact]
    public void Empty_or_null_json_gives_empty_list()
    {
        Assert.Empty(MpvTrackListParser.Parse(null));
        Assert.Empty(MpvTrackListParser.Parse(""));
        Assert.Empty(MpvTrackListParser.Parse("[]"));
    }
}
