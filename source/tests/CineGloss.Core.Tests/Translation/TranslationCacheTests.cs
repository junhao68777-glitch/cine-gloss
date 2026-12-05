using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class TranslationCacheTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Current_ready_wins()
    {
        var store = new MemoryTranslationStore();
        var oldRev = store.CreateBuilding("src", "fp-old", "key-old", null, 2, T0, null);
        store.SaveResults(oldRev.Id, [new(0, "旧0", []), new(1, "旧1", [])]);
        store.Promote(oldRev.Id);

        var curRev = store.CreateBuilding("src", "fp-cur", "key-cur", null, 2, T0.AddMinutes(1), null);
        store.SaveResults(curRev.Id, [new(0, "新0", []), new(1, "新1", [])]);
        store.Promote(curRev.Id);

        var display = new TranslationCache(store).Resolve("src", "key-cur");
        Assert.Equal(DisplaySource.CurrentReady, display.Source);
        Assert.Equal("新0", display.Results[0].Translation);
    }

    [Fact]
    public void Old_config_ready_is_shown_with_flag()
    {
        var store = new MemoryTranslationStore();
        var oldRev = store.CreateBuilding("src", "fp-old", "key-old", null, 2, T0, null);
        store.SaveResults(oldRev.Id, [new(0, "旧0", []), new(1, "旧1", [])]);
        store.Promote(oldRev.Id);

        var display = new TranslationCache(store).Resolve("src", "key-cur");
        Assert.Equal(DisplaySource.OldConfig, display.Source);
        Assert.Equal(oldRev.Id, display.Revision?.Id);
        Assert.Equal("旧0", display.Results[0].Translation);
    }

    [Fact]
    public void Partial_building_is_shown()
    {
        var store = new MemoryTranslationStore();
        var rev = store.CreateBuilding("src", "fp-cur", "key-cur", null, 10, T0, null);
        store.SaveResults(rev.Id, [new(0, "零", []), new(1, "一", []), new(2, "二", [])]);

        var display = new TranslationCache(store).Resolve("src", "key-cur");
        Assert.Equal(DisplaySource.Partial, display.Source);
        Assert.Equal(3, display.Results.Count);
    }

    [Fact]
    public void Other_key_building_is_not_shown()
    {
        var store = new MemoryTranslationStore();
        var rev = store.CreateBuilding("src", "fp-other", "key-other", null, 10, T0, null);
        store.SaveResults(rev.Id, [new(0, "零", [])]);

        var display = new TranslationCache(store).Resolve("src", "key-cur");
        Assert.Equal(DisplaySource.None, display.Source);
        Assert.Empty(display.Results);
    }

    [Fact]
    public void Glossary_change_does_not_hide_results()
    {
        var store = new MemoryTranslationStore();
        var rev = store.CreateBuilding("src", "fp-cur", "key-cur", new GlossaryLock("tv:show", 1), 2, T0, null);
        store.SaveResults(rev.Id, [new(0, "译文", [])]);

        var display = new TranslationCache(store).Resolve("src", "key-cur");
        Assert.Equal(DisplaySource.Partial, display.Source);
        Assert.Equal(new GlossaryLock("tv:show", 1), display.Revision?.Glossary);
        Assert.Equal("译文", display.Results[0].Translation);
    }

    [Fact]
    public void Status_values()
    {
        var store = new MemoryTranslationStore();
        var cache = new TranslationCache(store);

        Assert.Equal((VideoTranslationState.NotTranslated, 0, 100), cache.StatusOf("src", "key-cur", 100));

        var building = store.CreateBuilding("src", "fp-cur", "key-cur", null, 100, T0, null);
        store.SaveResults(building.Id, Enumerable.Range(0, 50).Select(i => new CueResult(i, $"t{i}", [])).ToArray());
        Assert.Equal((VideoTranslationState.Partial, 50, 100), cache.StatusOf("src", "key-cur", 100));

        var oldReady = store.CreateBuilding("src", "fp-old", "key-old", null, 100, T0.AddMinutes(1), null);
        store.SaveResults(oldReady.Id, Enumerable.Range(0, 100).Select(i => new CueResult(i, $"o{i}", [])).ToArray());
        store.Promote(oldReady.Id);
        Assert.Equal((VideoTranslationState.Translated, 100, 100), cache.StatusOf("src", "key-cur", 100));
    }
}
