namespace CineGloss.Core.Abstractions;

public enum ReferenceChoiceMode { Track, None }

public sealed record ReferenceChoice(string MediaId, ReferenceChoiceMode Mode, string TrackId);

public interface IReferenceChoiceRepository
{
    ReferenceChoice? Find(string mediaId);
    void Save(ReferenceChoice choice);
}
