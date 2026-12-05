#:project ../source/CineGloss.Infrastructure/CineGloss.Infrastructure.csproj
#:property Nullable=enable
#:property ImplicitUsings=enable
#:property PublishAot=false

// 参考译文（TRN-24）小试验第 2 步：同一段英文条目分别不带参考和带参考各请求一次，
// 比较 source 为 official 的比例、tokens 用量，列出两次译文不同的句子。
// 参考字段和参考规则按 architecture-translation-reference.md 第 7 节在本脚本里拼，不改 App 代码。
// 密钥从 Windows 凭据管理器的 CineGloss/ai/default 读取（App 保存的那一条），不打印、不写文件。
// 用法：dotnet run scripts/Compare-ReferenceTranslation.cs -- <视频> <输出目录> <英文轨ID> <中文轨ID> [起始条] [条数] [偏移毫秒] [每种请求次数]
// 环境变量 CMP_ONLY_B=1 时只发带参考的请求。只往输出目录写文件；输出目录放在项目 tmp/ 下。

using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Validation;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Subtitles;
using CineGloss.Infrastructure.Translation;

if (args.Length < 4)
{
    Console.Error.WriteLine("usage: <video> <outDir> <englishTrackId> <chineseTrackId> [start] [count] [offsetMs] [repeat]");
    return 2;
}

var videoPath = args[0];
var outDir = Directory.CreateDirectory(args[1]).FullName;
var enId = args[2];
var zhId = args[3];
var start = args.Length > 4 ? int.Parse(args[4]) : 200;
var count = args.Length > 5 ? int.Parse(args[5]) : 100;
var offset = TimeSpan.FromMilliseconds(args.Length > 6 ? double.Parse(args[6]) : 0);
const int ContextCues = 10;

var secrets = new CredentialReader();
if (string.IsNullOrWhiteSpace(secrets.Read(TranslationSecrets.ApiKey)))
{
    Console.Error.WriteLine("API key CineGloss/ai/default not found in Windows Credential Manager.");
    return 3;
}

var source = new LocalSubtitleSource(new LocalFileVideoSource(videoPath));
var read = await source.ReadCuesAsync([enId, zhId], null, CancellationToken.None);
var enSent = read.Cues[enId].Where(c => !TranslationItems.IsPassthrough(c.Text)).ToArray();
var refs = Prepare(read.Cues[zhId]).Select(r => r with { Start = r.Start + offset, End = r.End + offset }).ToArray();

var items = enSent.Skip(start).Take(count).ToArray();
var before = enSent.Skip(Math.Max(0, start - ContextCues)).Take(Math.Min(ContextCues, start)).ToArray();
var after = enSent.Skip(start + count).Take(ContextCues).ToArray();
var translationItems = items.Select(c => TranslationItems.Create(c, null)).ToArray();

// ---- 第 7.1 节窗口 ----
var from = items[0].Start - TimeSpan.FromSeconds(5);
var to = items[^1].End + TimeSpan.FromSeconds(5);
var window = refs.Where(r => r.End > from && r.Start < to).OrderBy(r => r.Rid).ToList();
var refHints = items.ToDictionary(c => c.Index,
    c => refs.Where(r => Overlap(r.Start, r.End, c.Start, c.End) >= TimeSpan.FromMilliseconds(200).Ticks).Select(r => r.Rid).Order().ToArray());
var cap = Math.Max(10, items.Length * 3);
if (window.Count > cap)
{
    var referenced = refHints.Values.SelectMany(x => x).ToHashSet();
    var centre = from + (to - from) / 2;
    window = window.OrderBy(r => referenced.Contains(r.Rid) ? 0 : 1)
        .ThenBy(r => Math.Abs((r.Start + (r.End - r.Start) / 2 - centre).Ticks))
        .Take(cap).OrderBy(r => r.Rid).ToList();
}

var userA = TranslationRequestBuilder.BuildUser(null, before, translationItems, after);
var userB = WithReference(userA, window, refHints);
var systemA = TranslationPrompt.System;
var systemB = TranslationPrompt.System + ReferenceRules;

var profile = ModelProfile.TryCreate(ModelProfile.DeepSeekPreset(new TranslationSettings()))!;
Console.WriteLine($"model {profile.Model} effort {profile.ReasoningEffort}; items {items.Length} (#{items[0].Index}..#{items[^1].Index}), reference window {window.Count} lines, {window.Sum(r => r.Text.Length)} chars");

var repeat = args.Length > 7 ? int.Parse(args[7]) : 2;
var validator = new BatchResponseValidator(new GlossFilter(null));
using var transport = new HttpChatTransport(HttpChatTransport.CreateHandler(), secrets, HttpChatTransportOptions.Default);
var runsA = new List<RunResult>();
var runsB = new List<RunResult>();
for (var i = 1; i <= repeat; i++)
{
    if (Environment.GetEnvironmentVariable("CMP_ONLY_B") != "1")
        runsA.Add(await RunAsync($"A{i}-no-reference", systemA, userA));
    runsB.Add(await RunAsync($"B{i}-with-reference", systemB, userB));
}

// ---- 对比 ----
var report = new StringBuilder();
var withRef = items.Count(c => refHints[c.Index].Length > 0);
report.AppendLine($"items {items.Length}, items with ref {withRef}, reference window {window.Count} lines / {window.Sum(r => r.Text.Length)} chars");
foreach (var run in runsA.Concat(runsB))
{
    var v = validator.Validate(run.Content, translationItems);
    var reasons = string.Join(", ", v.Failed.GroupBy(f => f.Reason).Select(g => $"{g.Key} {g.Count()}"));
    var parsed = Parse(run.Content);
    var sources = string.Join(", ", parsed.Values.GroupBy(e => e.Source ?? "(unmarked)").Select(g => $"{g.Key} {g.Count()}"));
    report.AppendLine($"{run.Name}: prompt {run.Usage?.PromptTokens} (cache hit {run.Usage?.CacheHitTokens}), completion {run.Usage?.CompletionTokens}, finish {run.Finish}, {run.Seconds:F1}s, user chars {run.UserChars}; " +
        $"app validator: parsed {v.Parsed}, accepted {v.Accepted.Count}, failed {v.Failed.Count} [{reasons}]; source: {sources}");
}

var a = runsA.Select(r => Parse(r.Content)).FirstOrDefault(p => p.Count > 0) ?? [];
var b = runsB.Select(r => Parse(r.Content)).FirstOrDefault(p => p.Count > 0) ?? [];
int Differ(Dictionary<int, Entry> x, Dictionary<int, Entry> y) =>
    items.Count(c => x.TryGetValue(c.Index, out var p) && y.TryGetValue(c.Index, out var q) && p.Translation != q.Translation);
var parsedA = runsA.Select(r => Parse(r.Content)).Where(p => p.Count > 0).ToArray();
var parsedB = runsB.Select(r => Parse(r.Content)).Where(p => p.Count > 0).ToArray();
if (parsedA.Length > 1) report.AppendLine($"A vs A (run-to-run): {Differ(parsedA[0], parsedA[1])} / {items.Length} differ");
if (parsedB.Length > 1) report.AppendLine($"B vs B (run-to-run): {Differ(parsedB[0], parsedB[1])} / {items.Length} differ");
report.AppendLine($"A vs B (first parsed of each): {Differ(a, b)} / {items.Length} differ");
// 和参考句完全一样（去标点）的译文比例
string Bare(string s) => new(s.Where(ch => ch >= '一' && ch <= '鿿').ToArray());
var refText = items.ToDictionary(c => c.Index, c => Bare(string.Concat(refHints[c.Index].Select(rid => refs.First(q => q.Rid == rid).Text))));
report.AppendLine($"translation chars all inside its ref lines: A {items.Count(c => a.TryGetValue(c.Index, out var e) && Bare(e.Translation).Length > 0 && refText[c.Index].Contains(Bare(e.Translation)))}, B {items.Count(c => b.TryGetValue(c.Index, out var e) && Bare(e.Translation).Length > 0 && refText[c.Index].Contains(Bare(e.Translation)))}");
report.AppendLine();

var refById = window.ToDictionary(r => r.Rid);
foreach (var c in items)
{
    a.TryGetValue(c.Index, out var x);
    b.TryGetValue(c.Index, out var y);
    var mark = x?.Translation == y?.Translation ? "  " : "≠ ";
    report.AppendLine($"{mark}#{c.Index} {Flat(c.Text)}");
    foreach (var rid in refHints[c.Index])
        report.AppendLine($"     ref {rid}: {Flat(refById.TryGetValue(rid, out var r) ? r.Text : refs.First(q => q.Rid == rid).Text)}");
    report.AppendLine($"     A: {Flat(x?.Translation ?? "(missing)")}");
    report.AppendLine($"     B: {Flat(y?.Translation ?? "(missing)")}  [{y?.Source ?? "-"}]");
    if (x is not null && y is not null && x.Glosses != y.Glosses)
        report.AppendLine($"     glosses A: {x.Glosses} | B: {y.Glosses}");
}

File.WriteAllText(Path.Combine(outDir, "compare.txt"), report.ToString());
Console.WriteLine(string.Join('\n', report.ToString().Split('\n').Take(4 + 2 * repeat)));
Console.WriteLine($"written to {outDir}");
return 0;

async Task<RunResult> RunAsync(string name, string system, string user)
{
    File.WriteAllText(Path.Combine(outDir, $"{name}.system.txt"), system);
    File.WriteAllText(Path.Combine(outDir, $"{name}.user.json"), user);
    var sw = System.Diagnostics.Stopwatch.StartNew();
    var content = new StringBuilder();
    ChatUsage? usage = null;
    var finish = ChatFinish.Unknown;
    await foreach (var u in transport.StreamAsync(new ChatRequest(profile, system, user, 16_384, JsonObject: true), CancellationToken.None))
    {
        switch (u)
        {
            case ChatStreamUpdate.Content t: content.Append(t.Text); break;
            case ChatStreamUpdate.Completed done: usage = done.Usage; finish = done.Finish; break;
        }
    }
    File.WriteAllText(Path.Combine(outDir, $"{name}.response.json"), content.ToString());
    Console.WriteLine($"{name}: {sw.Elapsed.TotalSeconds:F1}s, prompt {usage?.PromptTokens}, completion {usage?.CompletionTokens}, finish {finish}");
    return new RunResult(name, content.ToString(), usage, finish, sw.Elapsed.TotalSeconds, user.Length);
}

static string WithReference(string userJson, IReadOnlyList<RefCue> window, IReadOnlyDictionary<int, int[]> hints)
{
    var src = JsonNode.Parse(userJson)!.AsObject();
    var dst = new JsonObject();
    foreach (var (key, value) in src.ToList())
    {
        src.Remove(key);
        if (key == "items")
        {
            foreach (var item in value!.AsArray())
            {
                var id = item!["id"]!.GetValue<int>();
                if (hints.TryGetValue(id, out var rids) && rids.Length > 0)
                    item.AsObject().Add("ref", new JsonArray(rids.Select(r => (JsonNode)JsonValue.Create(r)).ToArray()));
            }
        }
        if (key == "context_before")
            dst.Add("reference", new JsonArray(window.Select(r => (JsonNode)new JsonObject { ["rid"] = r.Rid, ["text"] = r.Text }).ToArray()));
        dst.Add(key, value);
    }
    return dst.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}

static Dictionary<int, Entry> Parse(string json)
{
    var result = new Dictionary<int, Entry>();
    try
    {
        foreach (var e in JsonNode.Parse(json)!["items"]!.AsArray())
        {
            var glosses = e!["glosses"] is JsonArray g
                ? string.Join("; ", g.Select(x => $"{x!["term"]}={x["meaning"]}"))
                : "";
            result[e["id"]!.GetValue<int>()] = new Entry(e["translation"]?.GetValue<string>() ?? "", glosses, e["source"]?.GetValue<string>());
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"parse failed: {ex.Message}");
    }
    return result;
}

static List<RefCue> Prepare(IReadOnlyList<Cue> cues)
{
    var result = new List<RefCue>();
    foreach (var c in cues)
    {
        var lines = CueText.ForDisplay(c.Text).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)
            .Where(l => l.Any(ch => ch >= '一' && ch <= '鿿')).ToArray();
        if (lines.Length > 0)
            result.Add(new RefCue(c.Index, c.Start, c.End, string.Join("\n", lines)));
    }
    return result;
}

static long Overlap(TimeSpan a0, TimeSpan a1, TimeSpan b0, TimeSpan b1) =>
    Math.Max(0, Math.Min(a1.Ticks, b1.Ticks) - Math.Max(a0.Ticks, b0.Ticks));

static string Flat(string s) => s.Replace("\r", "").Replace("\n", " / ");

partial class Program
{
    // 第 7.2 节参考规则（ReferencePromptVersion = 1 的草稿）
    const string ReferenceRules = """

Reference subtitles:
12. "reference" holds the official Chinese subtitles of the same video as {"rid", "text"}. They roughly match the cues in time, but not one to one. An item's "ref" lists the rids that overlap it in time; it is only a hint, and you may ignore it.
13. When a reference line means the same as the cue, reuse its wording. If one reference line covers several cues, split it across them; if one cue covers several reference lines, combine them. Line breaks follow the English cue, not the reference.
14. When the reference is missing or clearly does not mean what the cue says, translate the cue yourself. Never put meaning that belongs to another cue into this one.
15. The reference may be in Traditional Chinese or use Hong Kong or Taiwan wording. Always output Simplified Chinese with mainland usage.
16. When a name or place is written differently in the reference and in "glossary", follow the reference.
17. Glosses follow this item's translation: when a word or phrase has a matching expression in the translation, use that expression as its meaning; otherwise give its sense in this cue.
18. Add "source" to every output entry, right after "id": "official" when you reused or adapted reference wording, "own" when you translated the cue yourself.
With references, each output entry looks like {"id":120,"source":"official","translation":"……","glosses":[]}.
""";
}

record RefCue(int Rid, TimeSpan Start, TimeSpan End, string Text);
record Entry(string Translation, string Glosses, string? Source);
record RunResult(string Name, string Content, ChatUsage? Usage, ChatFinish Finish, double Seconds, int UserChars);

sealed class CredentialReader : ISecretStore
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct CREDENTIAL
    {
        public uint Flags, Type;
        public IntPtr TargetName, Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist, AttributeCount;
        public IntPtr Attributes, TargetAlias, UserName;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CredReadW(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll")]
    static extern void CredFree(IntPtr credential);

    public string? Read(string key)
    {
        if (!CredReadW(key, 1, 0, out var ptr)) return null;
        try
        {
            var cred = Marshal.PtrToStructure<CREDENTIAL>(ptr);
            if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0) return string.Empty;
            var bytes = new byte[cred.CredentialBlobSize];
            Marshal.Copy(cred.CredentialBlob, bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes);
        }
        finally { CredFree(ptr); }
    }

    public void Write(string key, string secret) => throw new NotSupportedException();
    public void Delete(string key) => throw new NotSupportedException();
}
