using System.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.Presentation.Player.Lookup;

public enum LexiconAvailability { Ready, Preparing, Missing }

public sealed partial class PlayerLookup : ObservableObject, IDisposable
{
    private const int MaxCachedLines = 16;

    private ILexicon? lexicon;
    private readonly ISettingsStore settings;
    private readonly IPlaybackEngine engine;
    private readonly Func<int, CueResult?>? resultFor;
    private readonly Func<IReadOnlyList<GlossaryEntry>>? currentGlossary;
    private readonly ITimer openTimer;
    private readonly ITimer closeTimer;
    private readonly Dictionary<int, CachedLine> cache = [];
    private readonly Queue<int> cacheOrder = [];

    private IReadOnlyList<SubtitleLine> currentLines = [];
    private SubtitleLine? referenceLine;
    private string? currentTrackId;
    private (int CueIndex, int UnitIndex)? currentCardTarget;
    private (int CueIndex, int UnitIndex)? pendingTarget;
    private (int CueIndex, int UnitIndex)? hoveredTarget;
    private bool overCard;
    private bool closeTimerRunning;
    private bool isPaused;
    private bool autoPause;
    private bool markKaoyan;
    private bool markCet6;
    private bool disposed;

    [ObservableProperty] public partial LookupCard? Card { get; private set; }

    /// <summary>The unit under the pointer, highlighted before its card opens.</summary>
    [ObservableProperty] public partial WordSpan? HoveredSpan { get; private set; }

    public PlayerLookup(
        ILexicon? lexicon,
        ISettingsStore settings,
        IPlaybackEngine engine,
        ITimerFactory timers,
        Func<int, CueResult?>? resultFor = null,
        Func<IReadOnlyList<GlossaryEntry>>? currentGlossary = null,
        bool lexiconPending = false)
    {
        this.lexicon = lexicon;
        Availability = lexicon is not null
            ? LexiconAvailability.Ready
            : lexiconPending ? LexiconAvailability.Preparing : LexiconAvailability.Missing;
        this.settings = settings;
        this.engine = engine;
        this.resultFor = resultFor;
        this.currentGlossary = currentGlossary;
        var lookupSettings = settings.Current.Lookup;
        autoPause = lookupSettings.AutoPause;
        markKaoyan = lookupSettings.MarkKaoyan;
        markCet6 = lookupSettings.MarkCet6;
        settings.Changed += OnSettingsChanged;

        openTimer = timers.Create(TimeSpan.FromMilliseconds(100), repeating: false);
        openTimer.Tick += OnOpenTick;
        closeTimer = timers.Create(TimeSpan.FromMilliseconds(250), repeating: false);
        closeTimer.Tick += OnCloseTick;
    }

    public LexiconAvailability Availability { get; private set; }
    public string? UnavailableText { get; private set; }
    public bool IsAvailable => lexicon is not null;
    public bool IsPausedByLookup { get; private set; }
    public long CardOpeningTimestamp { get; private set; }
    public event EventHandler? MarksChanged;

    public void SetLexicon(ILexicon? value, string? unavailableText = null)
    {
        if (disposed)
            return;
        lexicon = value;
        UnavailableText = value is null ? unavailableText : null;
        Availability = value is not null ? LexiconAvailability.Ready : LexiconAvailability.Missing;
        cache.Clear();
        cacheOrder.Clear();
        if (value is null)
        {
            openTimer.Stop();
            pendingTarget = null;
            SetHovered(null);
            overCard = false;
            CloseCard();
        }
        MarksChanged?.Invoke(this, EventArgs.Empty);
    }

    public LineLookup? ForLine(SubtitleLine line)
    {
        if (lexicon is null || line.Words is null)
            return null;

        if (cache.TryGetValue(line.CueIndex, out var cached))
        {
            if (cached.Lookup is not null)
                return cached.Lookup;

            var refreshed = new LineLookup(cached.Analysis, BuildMarks(cached.Analysis, cached.WordCount));
            cache[line.CueIndex] = cached with { Lookup = refreshed };
            return refreshed;
        }

        var analysis = lexicon.Analyze(line.Words);
        var wordCount = 0;
        foreach (var seg in line.Words)
        {
            if (seg.Kind == TextSegmentKind.Word)
                wordCount++;
        }
        var result = new LineLookup(analysis, BuildMarks(analysis, wordCount));

        cache[line.CueIndex] = new CachedLine(analysis, wordCount, result);
        cacheOrder.Enqueue(line.CueIndex);
        while (cache.Count > MaxCachedLines)
        {
            var oldest = cacheOrder.Dequeue();
            cache.Remove(oldest);
        }

        return result;
    }

    public bool OpenAt(WordRef word)
    {
        if (disposed || !IsAvailable || ResolveTarget(word) is not { } target)
            return false;

        openTimer.Stop();
        pendingTarget = null;
        SetHovered(target);
        OpenCard(target, Stopwatch.GetTimestamp());
        return true;
    }

    public bool IsCardFor(WordRef word) => Card is not null && ResolveTarget(word) is { } target && target == currentCardTarget;

    public void PointerAt(WordRef? word)
    {
        if (!IsAvailable || disposed)
            return;

        var target = ResolveTarget(word);
        if (target == hoveredTarget)
            return;

        SetHovered(target);

        openTimer.Stop();
        pendingTarget = null;
        if (target is { } next && target != currentCardTarget)
        {
            if (Card is not null)
            {
                // A card is already open: switching words should feel instant.
                OpenCard(next, Stopwatch.GetTimestamp());
                return;
            }
            pendingTarget = target;
            openTimer.Start();
        }

        if (Card is not null)
        {
            if (target == currentCardTarget || overCard)
            {
                closeTimer.Stop();
                closeTimerRunning = false;
            }
            else if (!closeTimerRunning)
            {
                closeTimer.Start();
                closeTimerRunning = true;
            }
        }
    }

    public void PointerOverCard(bool over)
    {
        if (disposed || over == overCard)
            return;

        overCard = over;
        if (Card is null)
            return;

        if (over)
        {
            closeTimer.Stop();
            closeTimerRunning = false;
        }
        else if (hoveredTarget != currentCardTarget)
        {
            closeTimer.Stop();
            closeTimer.Start();
            closeTimerRunning = true;
        }
    }

    public void OnLinesChanged(IReadOnlyList<SubtitleLine> lines, string? trackId = null)
    {
        var changed = ApplyTrackId(trackId);
        currentLines = lines;
        if (!changed)
            CloseCardIfLineGone();
    }

    public void OnReferenceLineChanged(SubtitleLine? line, string? trackId = null)
    {
        var changed = ApplyTrackId(trackId);
        referenceLine = line;
        if (!changed)
            CloseCardIfLineGone();
    }

    private bool ApplyTrackId(string? trackId)
    {
        if (string.Equals(currentTrackId, trackId, StringComparison.Ordinal))
            return false;

        currentTrackId = trackId;
        currentLines = [];
        referenceLine = null;
        cache.Clear();
        cacheOrder.Clear();
        openTimer.Stop();
        pendingTarget = null;
        SetHovered(null);
        overCard = false;
        CloseCard();
        return true;
    }

    private void CloseCardIfLineGone()
    {
        if (Card is not null && currentCardTarget is { } ct && FindLine(ct.CueIndex) is null)
            CloseCard();
    }

    private SubtitleLine? FindLine(int cueIndex)
    {
        foreach (var line in currentLines)
        {
            if (line.CueIndex == cueIndex && line.Words is not null)
                return line;
        }
        if (referenceLine is { } refLine && refLine.CueIndex == cueIndex && refLine.Words is not null)
            return refLine;
        return null;
    }

    public void OnPausedChanged(bool paused) => isPaused = paused;

    public void NotifyManualPlayToggle() => IsPausedByLookup = false;

    public void OnTranslationsChanged()
    {
        if (disposed || Card is null || currentCardTarget is not { } t)
            return;
        if (FindLine(t.CueIndex) is { } line)
        {
            var lineLookup = ForLine(line);
            if (lineLookup is not null && t.UnitIndex < lineLookup.Analysis.Units.Count)
                Card = BuildCard(line, lineLookup.Analysis, t.UnitIndex);
        }
    }

    public bool CloseCard()
    {
        if (Card is null)
            return false;

        openTimer.Stop();
        pendingTarget = null;
        closeTimer.Stop();
        closeTimerRunning = false;
        currentCardTarget = null;
        Card = null;

        if (IsPausedByLookup)
        {
            IsPausedByLookup = false;
            engine.SetPaused(false);
        }

        return true;
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        settings.Changed -= OnSettingsChanged;
        openTimer.Tick -= OnOpenTick;
        openTimer.Dispose();
        closeTimer.Tick -= OnCloseTick;
        closeTimer.Dispose();
    }

    private void SetHovered((int CueIndex, int UnitIndex)? target)
    {
        hoveredTarget = target;
        HoveredSpan = target is { } t ? SpanOf(t) : null;
    }

    private WordSpan? SpanOf((int CueIndex, int UnitIndex) t)
    {
        if (FindLine(t.CueIndex) is not { } line)
            return null;
        if (ForLine(line)?.Analysis.Units is { } units && t.UnitIndex < units.Count)
            return new WordSpan(t.CueIndex, units[t.UnitIndex].FirstWord, units[t.UnitIndex].LastWord);
        return null;
    }

    private (int CueIndex, int UnitIndex)? ResolveTarget(WordRef? word)
    {
        if (word is not { } wr || FindLine(wr.CueIndex) is not { } line)
            return null;

        var lookup = ForLine(line);
        if (lookup?.Analysis.UnitIndexOfWord(wr.WordIndex) is { } unitIndex)
            return (wr.CueIndex, unitIndex);
        return null;
    }

    private void OnOpenTick(object? sender, EventArgs e)
    {
        var startedAt = Stopwatch.GetTimestamp();
        openTimer.Stop();
        var target = pendingTarget;
        pendingTarget = null;
        if (target is { } t)
            OpenCard(t, startedAt);
    }

    private void OpenCard((int CueIndex, int UnitIndex) t, long startedAt)
    {
        if (FindLine(t.CueIndex) is not { } line)
            return;

        var lineLookup = ForLine(line);
        if (lineLookup is null || t.UnitIndex >= lineLookup.Analysis.Units.Count)
            return;

        var card = BuildCard(line, lineLookup.Analysis, t.UnitIndex);
        closeTimer.Stop();
        closeTimerRunning = false;
        currentCardTarget = t;
        CardOpeningTimestamp = startedAt;
        Card = card;

        if (card.PausesPlayback && autoPause && !isPaused && !IsPausedByLookup)
        {
            IsPausedByLookup = true;
            engine.SetPaused(true);
        }
    }

    private LookupCard BuildCard(SubtitleLine line, SentenceAnalysis analysis, int unitIndex)
    {
        CueGlossContext? glossContext = null;
        if (line.Words is not null && resultFor?.Invoke(line.CueIndex) is { } cueResult)
            glossContext = new CueGlossContext(cueResult.Glosses, line.Words, lexicon)
            {
                Glossary = currentGlossary?.Invoke() ?? []
            };
        return LookupCardBuilder.Build(line.CueIndex, analysis, unitIndex, glossContext);
    }

    private void OnCloseTick(object? sender, EventArgs e)
    {
        closeTimer.Stop();
        closeTimerRunning = false;
        CloseCard();
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var lookupSettings = settings.Current.Lookup;
        autoPause = lookupSettings.AutoPause;
        if (lookupSettings.MarkKaoyan == markKaoyan && lookupSettings.MarkCet6 == markCet6)
            return;

        markKaoyan = lookupSettings.MarkKaoyan;
        markCet6 = lookupSettings.MarkCet6;
        foreach (var key in cache.Keys.ToArray())
            cache[key] = cache[key] with { Lookup = null };
        MarksChanged?.Invoke(this, EventArgs.Empty);
    }

    private ExamMark[] BuildMarks(SentenceAnalysis analysis, int wordCount)
    {
        if (wordCount == 0)
            return [];

        var marks = new ExamMark[wordCount];
        foreach (var unit in analysis.Units)
        {
            var mark = ExamRules.MarkOf(unit.Lookup, markKaoyan, markCet6);
            if (mark == ExamMark.None)
                continue;
            var last = Math.Min(unit.LastWord, wordCount - 1);
            for (var i = Math.Max(0, unit.FirstWord); i <= last; i++)
                marks[i] = mark;
        }
        return marks;
    }

    private sealed record CachedLine(SentenceAnalysis Analysis, int WordCount, LineLookup? Lookup);
}
