namespace CineGloss.Core.Abstractions;

public sealed record SubtitleChoice(string MediaId, string TrackId, bool UseOriginalAssStyle);

public interface ISubtitleChoiceRepository
{
    SubtitleChoice? Find(string mediaId);
    void Save(SubtitleChoice choice);
}
