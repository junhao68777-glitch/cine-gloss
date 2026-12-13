namespace CineGloss.Core.MediaServers;

public enum AvailabilityKind { Available, MissingFile, ServerOffline, ServerExpired }

public sealed record MediaAvailability(AvailabilityKind Kind, string? ServerName = null)
{
    public static MediaAvailability Available { get; } = new(AvailabilityKind.Available);
}

public interface IMediaAvailability
{
    MediaAvailability Check(string path);
}
