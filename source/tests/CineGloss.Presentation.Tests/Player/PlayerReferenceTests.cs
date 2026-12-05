using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Reference;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Tests.Fakes;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerReferenceTests : IDisposable
{
    private const string Media = "m1";
    private readonly MemoryChoices choices = new();
    private readonly FakeChatTransport transport = new();
    private readonly MemoryTranslationStore store = new();
    private readonly TranslationQueue queue;
    private readonly PlayerTranslations translations;
    private readonly PlayerReference reference;
    private readonly LoadedSubtitleTrack english = Track("mkv:2", "eng", "English", "Go now.");
    private readonly LoadedSubtitleTrack simplified = Track("mkv:3", "chi", "简体中文", "走吧。");
    private readonly LoadedSubtitleTrack traditional = Track("mkv:4", "chi", "繁體中文", "走吧，我們得快些。");

    public PlayerReferenceTests()
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var dispatcher = new ImmediateDispatcher();
        queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(),
            new RecordingLog(), () => 0.5);
        translations = new PlayerTranslations(Media, queue, dispatcher);
        reference = new PlayerReference(Media, choices, queue, translations, dispatcher);
    }

    [Fact]
    public void Auto_selects_simplified_and_lists_menu()
    {
        Show(english, simplified, traditional);

        Assert.Equal(["简体中文 · 内封 · 20 条", "繁體中文 · 内封 · 20 条", "不使用参考"], reference.Items.Select(item => item.Label));
        Assert.Equal(["简体 · 自动选择", "繁体", "按原来的方式翻译"], reference.Items.Select(item => item.Aside));
        Assert.True(reference.Items[^1].SeparatorBefore);
        Assert.Equal("简体中文 · 内封 · 20 条 · 自动选择", reference.BoxText);
        Assert.Equal(ReferenceText.NoteNormal, reference.NoteText);
        Assert.Equal("简体中文 · 内封", Assert.IsType<ReferenceState.Ready>(reference.State).Reference.TrackLabel);
    }

    [Fact]
    public void Select_saves_choice_and_returns_toast()
    {
        Show(english, simplified, traditional);

        Assert.Equal("参考译文：繁體中文，下次开始翻译时生效", reference.Select(traditional.Track.Id));
        Assert.Equal(new ReferenceChoice(Media, ReferenceChoiceMode.Track, traditional.Track.Id), choices.Find(Media));
        Assert.Equal(ReferenceText.NoteNormal + ReferenceText.NoteTraditionalSuffix, reference.NoteText);
        Assert.Equal("不使用参考，下次开始翻译时生效", reference.Select(null));
        Assert.Equal(new ReferenceState.Unavailable(ReferenceSkipReason.UserDisabled), reference.State);
        Assert.Equal(ReferenceText.NoteOff, reference.NoteText);
        Assert.Equal(ReferenceText.Disable, reference.BoxText);
    }

    [Fact]
    public void Translated_track_toast_mentions_retranslate()
    {
        var revision = store.CreateBuilding(english.SourceHash, "old", "old-key", null, english.Cues.Count, DateTimeOffset.UnixEpoch, null);
        store.Promote(revision.Id);
        Show(english, simplified, traditional);

        Assert.Equal("换了参考译文：点“重新翻译”才会按新参考翻译", reference.Select(traditional.Track.Id));
        Assert.Equal("已改为不使用参考：点“重新翻译”才会按新设置翻译", reference.Select(null));
    }

    [Fact]
    public void No_chinese_track_cannot_open()
    {
        Show(english);

        Assert.False(reference.CanOpen);
        Assert.Equal(ReferenceText.NoChinese, reference.BoxText);
        Assert.Equal(ReferenceText.NoteOff, reference.NoteText);
        Assert.Equal(new ReferenceState.Unavailable(ReferenceSkipReason.NoChineseTrack), reference.State);
    }

    [Theory]
    [InlineData(Media, true)]
    [InlineData("other", false)]
    public void Locked_while_media_has_active_job(string jobMedia, bool locked)
    {
        Show(english, simplified, traditional);
        transport.EnqueueHang();
        queue.Start(new TranslationJobRequest(jobMedia, "Episode", "other-track", english.Cues, "other-hash", 0, false));

        Assert.Equal(locked, reference.IsLocked);
        if (locked)
        {
            Assert.Null(reference.Select(null));
            Assert.Null(choices.Find(Media));
            Assert.Equal(TranslationModelChoice.LockedHint, reference.NoteText);
        }
    }

    [Fact]
    public void Timing_mismatch_shows_warning()
    {
        var shifted = simplified with { Cues = simplified.Cues.Select(cue => cue with
        {
            Start = cue.Start + TimeSpan.FromHours(1),
            End = cue.End + TimeSpan.FromHours(1),
        }).ToArray() };
        Show(english, shifted);

        Assert.Equal(new ReferenceState.Unavailable(ReferenceSkipReason.TimingMismatch), reference.State);
        Assert.True(reference.NoteIsWarning);
        Assert.Equal(ReferenceText.NoteTimingMismatch, reference.NoteText);
    }

    [Fact]
    public void Read_failure_shows_warning()
    {
        translations.SetTrack(english);
        reference.SetSource(new SubtitleLoadResult([english.Track, simplified.Track],
            new Dictionary<string, LoadedSubtitleTrack> { [english.Track.Id] = english }, [simplified.Track.Id]), english);

        Assert.Equal("简体中文 · 内封 · 读取失败", reference.Items[0].Label);
        Assert.Equal(ReferenceText.NoteReadFailed, reference.NoteText);
        Assert.True(reference.NoteIsWarning);
    }

    [Fact]
    public void Remembered_missing_track_falls_back_to_auto()
    {
        var missing = new ReferenceChoice(Media, ReferenceChoiceMode.Track, "file:gone.srt");
        choices.Save(missing);
        Show(english, simplified, traditional);

        Assert.Equal(simplified.Track.Id, reference.Items[reference.SelectedIndex].TrackId);
        Assert.Equal(missing, choices.Find(Media));
    }

    private void Show(params LoadedSubtitleTrack[] tracks)
    {
        translations.SetTrack(english);
        reference.SetSource(new SubtitleLoadResult(tracks.Select(track => track.Track).ToArray(),
            tracks.ToDictionary(track => track.Track.Id), []), english);
    }

    private static LoadedSubtitleTrack Track(string id, string language, string title, string text)
    {
        var track = new SubtitleTrack(id, language, title, false, SubtitleFormat.Srt);
        var cues = Enumerable.Range(0, 20).Select(i => new Cue(i, TimeSpan.FromSeconds(3 * i + 1),
            TimeSpan.FromSeconds(3 * i + 2), text, null)).ToArray();
        return new LoadedSubtitleTrack(track, cues, SourceHash.Compute(cues));
    }

    public void Dispose()
    {
        reference.Dispose();
        translations.Dispose();
        queue.Dispose();
    }

    private sealed class MemoryChoices : IReferenceChoiceRepository
    {
        private readonly Dictionary<string, ReferenceChoice> values = [];
        public ReferenceChoice? Find(string mediaId) => values.GetValueOrDefault(mediaId);
        public void Save(ReferenceChoice choice) => values[choice.MediaId] = choice;
    }
}
