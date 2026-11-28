using CineGloss.Core.Abstractions;

namespace CineGloss.Presentation.Tests.Fakes;

internal sealed class MemorySubtitleChoices : ISubtitleChoiceRepository
{
    private readonly Dictionary<string, SubtitleChoice> _items = new(StringComparer.Ordinal);
    public SubtitleChoice? Find(string mediaId) => _items.GetValueOrDefault(mediaId);
    public void Save(SubtitleChoice choice) => _items[choice.MediaId] = choice;
}
