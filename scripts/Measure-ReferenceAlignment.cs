#:project ../source/CineGloss.Infrastructure/CineGloss.Infrastructure.csproj
#:property Nullable=enable
#:property ImplicitUsings=enable
#:property PublishAot=false

// 参考译文（TRN-24）小试验第 1 步：用项目自己的字幕读取器提取一集的英文轨和中文轨，
// 按 architecture-translation-reference.md 第 4、7.1 节的初值估算整体偏移、对应情况和窗口大小。
// 用法：dotnet run scripts/Measure-ReferenceAlignment.cs -- <视频路径> <输出目录> [英文轨ID] [中文轨ID...]
// 不给轨道 ID 时只列出字幕轨。输出目录放在项目 tmp/ 下。

using System.Globalization;
using System.Text;
using System.Text.Json;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Requests;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Subtitles;

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: <video> <outDir> [englishTrackId] [chineseTrackId...]");
    return 2;
}

var videoPath = args[0];
var outDir = Directory.CreateDirectory(args[1]).FullName;
var source = new LocalSubtitleSource(new LocalFileVideoSource(videoPath));
var tracks = await source.ListTracksAsync(CancellationToken.None);

Console.WriteLine($"tracks: {tracks.Count}");
foreach (var t in tracks)
    Console.WriteLine($"  {t.Id,-10} lang={t.Language ?? "-",-6} forced={(t.IsForced ? 1 : 0)} fmt={t.Format,-8} title={t.Title}");

if (args.Length < 4)
    return 0;

var enId = args[2];
var zhIds = args.Skip(3).ToArray();
var read = await source.ReadCuesAsync([enId, .. zhIds], null, CancellationToken.None);
foreach (var (id, err) in read.Failures)
    Console.WriteLine($"read failure {id}: {err}");

var en = read.Cues[enId];
var enSent = en.Where(c => !TranslationItems.IsPassthrough(c.Text)).ToArray();
Dump(Path.Combine(outDir, $"en-{Safe(enId)}.txt"), en.Select(c => (c.Index, c.Start, c.End, c.Text)));
Console.WriteLine($"\nenglish {enId}: {en.Count} cues, {enSent.Length} sent to the model");

var report = new List<object>();
foreach (var zhId in zhIds)
{
    var zhRaw = read.Cues[zhId];
    var zh = Prepare(zhRaw);
    Dump(Path.Combine(outDir, $"zh-{Safe(zhId)}.txt"), zh.Select(c => (c.Rid, c.Start, c.End, c.Text)));

    var (offset, ratio) = EstimateOffset(enSent, zh);
    var shifted = zh.Select(c => c with { Start = c.Start + offset, End = c.End + offset }).ToArray();

    // 每条英文按 200 毫秒重叠对应几条参考句
    var refCounts = enSent.Select(c => Overlapping(shifted, c.Start, c.End, TimeSpan.FromMilliseconds(200)).Count()).ToArray();
    // 每条参考句被几条英文引用（一句中文对多条英文）
    var usedBy = new Dictionary<int, int>();
    foreach (var c in enSent)
        foreach (var r in Overlapping(shifted, c.Start, c.End, TimeSpan.FromMilliseconds(200)))
            usedBy[r.Rid] = usedBy.GetValueOrDefault(r.Rid) + 1;
    var orphanRefs = shifted.Count(r => !usedBy.ContainsKey(r.Rid));
    Dump(Path.Combine(outDir, $"orphans-{Safe(zhId)}.txt"), shifted.Where(r => !usedBy.ContainsKey(r.Rid)).Select(r => (r.Rid, r.Start, r.End, r.Text)));

    // 窗口：按 40 条和 150 条切批，统计窗口里的参考句数和字数
    string WindowStats(int batch)
    {
        var counts = new List<int>();
        var chars = new List<int>();
        var capped = 0;
        for (var i = 0; i < enSent.Length; i += batch)
        {
            var part = enSent.Skip(i).Take(batch).ToArray();
            var from = part[0].Start - TimeSpan.FromSeconds(5);
            var to = part[^1].End + TimeSpan.FromSeconds(5);
            var w = shifted.Where(r => r.End > from && r.Start < to).ToArray();
            if (w.Length > Math.Max(10, part.Length * 3)) capped++;
            counts.Add(w.Length);
            chars.Add(w.Sum(r => r.Text.Length));
        }
        return $"batch {batch}: windows={counts.Count} refs/window avg={counts.Average():F1} max={counts.Max()} chars/window avg={chars.Average():F0} capped={capped}";
    }

    var refCharsPerCue = enSent.Sum(c => Overlapping(shifted, c.Start, c.End, TimeSpan.FromMilliseconds(200)).Sum(r => r.Text.Length)) / (double)enSent.Length;

    Console.WriteLine($"\nchinese {zhId}: raw {zhRaw.Count} cues, prepared {zh.Count}");
    Console.WriteLine($"  kind guess: {GuessKind(zhRaw)}");
    Console.WriteLine($"  offset {offset.TotalMilliseconds:F0} ms, match ratio {ratio:P1} (at zero offset {MatchRatio(enSent, zh, TimeSpan.Zero):P1})");
    foreach (var minMs in new[] { 100, 200, 400 })
    {
        var c0 = enSent.Count(c => !Overlapping(zh, c.Start, c.End, TimeSpan.FromMilliseconds(minMs)).Any());
        var cs = enSent.Count(c => !Overlapping(shifted, c.Start, c.End, TimeSpan.FromMilliseconds(minMs)).Any());
        Console.WriteLine($"  overlap >= {minMs} ms: english cues without ref at zero offset {c0}, after shift {cs}");
    }
    Console.WriteLine($"  english cues with 0 / 1 / 2 / 3+ refs: {Pct(refCounts, n => n == 0)} / {Pct(refCounts, n => n == 1)} / {Pct(refCounts, n => n == 2)} / {Pct(refCounts, n => n >= 3)}");
    Console.WriteLine($"  refs used by 0 / 1 / 2+ english cues: {orphanRefs} / {usedBy.Count(kv => kv.Value == 1)} / {usedBy.Count(kv => kv.Value >= 2)}");
    Console.WriteLine($"  avg ref chars per english cue: {refCharsPerCue:F1}");
    Console.WriteLine($"  {WindowStats(40)}");
    Console.WriteLine($"  {WindowStats(150)}");

    // 同一参考轨人为平移 +2.5 秒、-7 秒，检查能否找回偏移；再和一条无关的轨（英文轨倒序时间）对比
    foreach (var shiftSec in new[] { 2.5, -7.0 })
    {
        var s = TimeSpan.FromSeconds(shiftSec);
        var moved = zh.Select(c => c with { Start = c.Start + s, End = c.End + s }).ToArray();
        var (o2, r2) = EstimateOffset(enSent, moved);
        Console.WriteLine($"  synthetic shift {shiftSec:+0.0;-0.0}s -> estimated {o2.TotalSeconds:+0.00;-0.00}s (expected {(offset - s).TotalSeconds:+0.00;-0.00}s), ratio {r2:P1}");
    }
    var duration = en[^1].End;
    var reversed = zh.Select(c => c with { Start = duration - c.End, End = duration - c.Start }).OrderBy(c => c.Start).ToArray();
    var (o3, r3) = EstimateOffset(enSent, reversed);
    Console.WriteLine($"  unrelated (time-reversed) track -> offset {o3.TotalSeconds:F2}s, ratio {r3:P1}");

    // 抽样：按时间对照的前 40 条，写到文件给人看
    var sample = new StringBuilder();
    foreach (var c in enSent.Skip(200).Take(60))
    {
        sample.AppendLine($"#{c.Index} [{Fmt(c.Start)}-{Fmt(c.End)}] {c.Text.Replace("\n", " / ")}");
        foreach (var r in Overlapping(shifted, c.Start, c.End, TimeSpan.FromMilliseconds(200)))
            sample.AppendLine($"    rid {r.Rid} [{Fmt(r.Start)}-{Fmt(r.End)}] {r.Text.Replace("\n", " / ")}");
    }
    File.WriteAllText(Path.Combine(outDir, $"pairs-{Safe(zhId)}.txt"), sample.ToString());

    report.Add(new { zhId, raw = zhRaw.Count, prepared = zh.Count, offsetMs = offset.TotalMilliseconds, ratio, refCounts = new[] { refCounts.Count(n => n == 0), refCounts.Count(n => n == 1), refCounts.Count(n => n == 2), refCounts.Count(n => n >= 3) }, orphanRefs, refCharsPerCue });
}

File.WriteAllText(Path.Combine(outDir, "alignment.json"), JsonSerializer.Serialize(new { video = Path.GetFileName(videoPath), enId, english = en.Count, sent = enSent.Length, report }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
Console.WriteLine($"\nwritten to {outDir}");
return 0;

// ---- 第 3 节预处理（简化版：只去样式和纯拉丁字母行） ----
static List<RefCue> Prepare(IReadOnlyList<Cue> cues)
{
    var result = new List<RefCue>();
    foreach (var c in cues)
    {
        var lines = CueText.ForDisplay(c.Text).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)
            .Where(HasCjk).ToArray();
        if (lines.Length > 0)
            result.Add(new RefCue(c.Index, c.Start, c.End, string.Join("\n", lines)));
    }
    return result;
}

// ---- 第 4 节偏移估算 ----
static (TimeSpan Offset, double Ratio) EstimateOffset(IReadOnlyList<Cue> en, IReadOnlyList<RefCue> zh)
{
    var bins = new Dictionary<long, List<long>>();
    var window = TimeSpan.FromSeconds(10).Ticks;
    var bin = TimeSpan.FromMilliseconds(100).Ticks;
    var starts = zh.Select(r => r.Start.Ticks).ToArray();
    foreach (var c in en)
    {
        var lo = LowerBound(starts, c.Start.Ticks - window);
        for (var i = lo; i < starts.Length && starts[i] <= c.Start.Ticks + window; i++)
        {
            var d = starts[i] - c.Start.Ticks; // 参考比英文晚多少
            var k = (long)Math.Floor(d / (double)bin);
            if (!bins.TryGetValue(k, out var list)) bins[k] = list = [];
            list.Add(d);
        }
    }
    if (bins.Count == 0) return (TimeSpan.Zero, 0);
    var best = bins.MaxBy(kv => kv.Value.Count).Key;
    var diffs = new[] { best - 1, best, best + 1 }.SelectMany(k => bins.GetValueOrDefault(k) ?? []).Order().ToArray();
    var offset = -TimeSpan.FromTicks(diffs[diffs.Length / 2]); // 把参考平移到英文的时间轴
    if (Math.Abs(offset.TotalMilliseconds) < 100) offset = TimeSpan.Zero;

    return (offset, MatchRatio(en, zh, offset));
}

static double MatchRatio(IReadOnlyList<Cue> en, IReadOnlyList<RefCue> zh, TimeSpan offset)
{
    var shifted = zh.Select(r => r with { Start = r.Start + offset, End = r.End + offset }).ToArray();
    var matched = 0;
    foreach (var c in en)
    {
        var ok = shifted.Any(r => Math.Abs((r.Start - c.Start).TotalMilliseconds) <= 300
            || OverlapTicks(r.Start, r.End, c.Start, c.End) >= Math.Min((r.End - r.Start).Ticks, (c.End - c.Start).Ticks) / 2.0);
        if (ok) matched++;
    }
    return matched / (double)en.Count;
}

static IEnumerable<RefCue> Overlapping(IReadOnlyList<RefCue> refs, TimeSpan start, TimeSpan end, TimeSpan min) =>
    refs.Where(r => OverlapTicks(r.Start, r.End, start, end) >= min.Ticks);

static long OverlapTicks(TimeSpan a0, TimeSpan a1, TimeSpan b0, TimeSpan b1) =>
    Math.Max(0, Math.Min(a1.Ticks, b1.Ticks) - Math.Max(a0.Ticks, b0.Ticks));

static int LowerBound(long[] a, long v)
{
    int lo = 0, hi = a.Length;
    while (lo < hi) { var m = (lo + hi) / 2; if (a[m] < v) lo = m + 1; else hi = m; }
    return lo;
}

static bool HasCjk(string s) => s.Any(ch => ch >= '一' && ch <= '鿿');

static string GuessKind(IReadOnlyList<Cue> cues)
{
    const string trad = "們這說來會為個裡麼對時們過還開問聽讓於從與愛應當無點國見覺後經長門";
    const string simp = "们这说来会为个里么对时们过还开问听让于从与爱应当无点国见觉后经长门";
    int t = 0, s = 0, both = 0, cjkCues = 0;
    foreach (var c in cues)
    {
        var text = CueText.ForDisplay(c.Text);
        var lines = text.Split('\n');
        var hasCjk = lines.Any(HasCjk);
        var hasLatin = lines.Any(l => !HasCjk(l) && l.Any(char.IsAsciiLetter));
        if (hasCjk) cjkCues++;
        if (hasCjk && hasLatin) both++;
        foreach (var ch in text)
        {
            if (trad.Contains(ch) && !simp.Contains(ch)) t++;
            else if (simp.Contains(ch) && !trad.Contains(ch)) s++;
        }
    }
    var kind = cjkCues > 0 && both > cjkCues * 0.6 ? "bilingual" : t > s * 1.5 ? "traditional" : "simplified";
    return $"{kind} (cjk cues {cjkCues}, cjk+latin {both}, trad chars {t}, simp chars {s})";
}

static string Pct(int[] a, Func<int, bool> f) => (a.Count(f) / (double)a.Length).ToString("P1", CultureInfo.InvariantCulture);
static string Fmt(TimeSpan t) => t.ToString(@"hh\:mm\:ss\.ff", CultureInfo.InvariantCulture);
static string Safe(string id) => string.Concat(id.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_'));

static void Dump(string path, IEnumerable<(int Id, TimeSpan Start, TimeSpan End, string Text)> rows) =>
    File.WriteAllLines(path, rows.Select(r => $"{r.Id}\t{Fmt(r.Start)}\t{Fmt(r.End)}\t{r.Text.Replace("\n", " / ")}"));

record RefCue(int Rid, TimeSpan Start, TimeSpan End, string Text);
