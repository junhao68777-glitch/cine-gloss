using CineGloss.Core.MediaServers;

namespace CineGloss.Presentation.Player.Subtitles;

public enum SubtitleFailureReason { None, Read, Content }

internal static class SubtitleFailureClassifier
{
    public static SubtitleFailureReason FromException(Exception exception) => exception switch
    {
        HttpRequestException or IOException or MediaServerException or TimeoutException or OperationCanceledException
            => SubtitleFailureReason.Read,
        _ => SubtitleFailureReason.Content
    };

    public static SubtitleFailureReason FromTypeName(string typeName) => typeName switch
    {
        nameof(HttpRequestException)
            or nameof(IOException)
            or nameof(EndOfStreamException)
            or nameof(System.Net.Sockets.SocketException)
            or nameof(MediaServerException)
            or nameof(TimeoutException)
            or nameof(OperationCanceledException)
            or nameof(TaskCanceledException) => SubtitleFailureReason.Read,
        _ => SubtitleFailureReason.Content
    };
}
