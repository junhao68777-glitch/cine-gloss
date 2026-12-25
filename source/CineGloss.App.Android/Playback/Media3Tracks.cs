using System.Globalization;
using Android.Runtime;
using AndroidX.Media3.Common;
using AndroidX.Media3.ExoPlayer;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;

namespace CineGloss.App.Android.Playback;

internal static class Media3Tracks
{
    public static IReadOnlyList<MediaTrack> Read(Tracks? tracks)
    {
        var result = new List<MediaTrack>();
        if (tracks?.Groups is not { } groups)
            return result;

        var nextGroupIndex = 0;
        foreach (var groupObject in groups)
        {
            var groupIndex = nextGroupIndex++;
            if (groupObject is not Java.Lang.Object item || item.JavaCast<Tracks.Group>() is not { } group)
                continue;

            MediaTrackKind? kind = group.Type switch
            {
                C.TrackTypeAudio => MediaTrackKind.Audio,
                C.TrackTypeVideo => MediaTrackKind.Video,
                C.TrackTypeText => MediaTrackKind.Subtitle,
                _ => null
            };
            if (kind is null)
                continue;

            for (var trackIndex = 0; trackIndex < group.Length; trackIndex++)
            {
                if (group.GetTrackFormat(trackIndex) is not { } format)
                    continue;

                var codec = kind == MediaTrackKind.Audio
                    ? ContainerTracks.AudioCodecName(format.SampleMimeType)
                    : format.SampleMimeType;
                result.Add(new MediaTrack(FormattableString.Invariant($"{groupIndex}:{trackIndex}"),
                    kind.Value, format.Label, format.Language, codec, format.Codecs,
                    format.ChannelCount > 0 ? format.ChannelCount : null,
                    (format.SelectionFlags & C.SelectionFlagDefault) != 0,
                    (format.SelectionFlags & C.SelectionFlagForced) != 0, false, group.IsTrackSelected(trackIndex))
                {
                    SourceId = kind is MediaTrackKind.Audio or MediaTrackKind.Subtitle
                        ? MediaTrackOrder.ParseSourceId(format.Id)
                        : null
                });
            }
        }
        return MediaTrackOrder.AudioInFileOrder(result);
    }

    public static bool SelectAudio(IExoPlayer player, string id)
    {
        var separator = id.IndexOf(':');
        if (separator < 0 ||
            !int.TryParse(id.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out var groupIndex) ||
            !int.TryParse(id.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var trackIndex) ||
            GroupAt(player.CurrentTracks, groupIndex) is not { } group ||
            group.Type != C.TrackTypeAudio || trackIndex >= group.Length ||
            group.MediaTrackGroup is not { } trackGroup || player.TrackSelectionParameters?.BuildUpon() is not { } builder)
            return false;

        using (builder)
        using (var selection = new TrackSelectionOverride(trackGroup, trackIndex))
        {
            builder.SetOverrideForType(selection);
            player.TrackSelectionParameters = builder.Build();
        }
        return true;
    }

    public static bool SelectSubtitle(IExoPlayer player, string? id, bool visible)
    {
        if (player.TrackSelectionParameters?.BuildUpon() is not { } builder)
            return false;

        using (builder)
        {
            if (!visible || string.IsNullOrEmpty(id))
            {
                builder.SetTrackTypeDisabled(C.TrackTypeText, true);
                player.TrackSelectionParameters = builder.Build();
                return true;
            }

            var separator = id.IndexOf(':');
            if (separator < 0 ||
                !int.TryParse(id.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out var groupIndex) ||
                !int.TryParse(id.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var trackIndex) ||
                GroupAt(player.CurrentTracks, groupIndex) is not { } group ||
                group.Type != C.TrackTypeText || trackIndex >= group.Length ||
                group.MediaTrackGroup is not { } trackGroup)
                return false;

            using var selection = new TrackSelectionOverride(trackGroup, trackIndex);
            builder.SetTrackTypeDisabled(C.TrackTypeText, false);
            builder.SetOverrideForType(selection);
            player.TrackSelectionParameters = builder.Build();
            return true;
        }
    }

    private static Tracks.Group? GroupAt(Tracks? tracks, int index)
    {
        if (tracks?.Groups is not { } groups)
            return null;
        foreach (var group in groups)
            if (index-- == 0)
                return (group as Java.Lang.Object)?.JavaCast<Tracks.Group>();
        return null;
    }

    public static Format? SelectedVideo(Tracks? tracks)
    {
        if (tracks?.Groups is not { } groups)
            return null;

        foreach (var item in groups)
        {
            if (item is not Java.Lang.Object groupObject || groupObject.JavaCast<Tracks.Group>() is not { } group ||
                group.Type != C.TrackTypeVideo || !group.IsSelected)
                continue;

            for (var index = 0; index < group.Length; index++)
                if (group.IsTrackSelected(index))
                    return group.GetTrackFormat(index);
        }
        return null;
    }

    public static string? Primaries(ColorInfo? color) => color?.ColorSpace switch
    {
        C.ColorSpaceBt2020 => "bt.2020",
        C.ColorSpaceBt709 => "bt.709",
        _ => null
    };

    public static string? Transfer(ColorInfo? color) => color?.ColorTransfer switch
    {
        C.ColorTransferSt2084 => "pq",
        C.ColorTransferHlg => "hlg",
        C.ColorTransferSdr => "bt.1886",
        C.ColorTransferSrgb => "srgb",
        C.ColorTransferLinear => "linear",
        C.ColorTransferGamma22 => "gamma2.2",
        _ => null
    };
}
