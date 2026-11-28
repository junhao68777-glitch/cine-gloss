using CineGloss.Core.Lexicon;

internal static class LexiconFixture
{
    public static IReadOnlyList<WordEntry> Words { get; } =
    [
        new("run", "run", ["rʌn"], ["rʌn"], ["v. 跑, 奔跑"], ExamTags.Zk | ExamTags.Gk, null),
        new("running", "running", [], [], ["n. 赛跑, 流出, 运转", "a. 流动的, 跑着的"], ExamTags.Gk, "run"),
        new("go", "go", [], [], ["v. 去, 走"], ExamTags.Zk | ExamTags.Gk, null),
        new("went", "went", [], [], ["go的过去式"], ExamTags.None, "go"),
        new("city", "city", [], [], ["n. 城市"], ExamTags.Zk | ExamTags.Gk, null),
        new("cities", "cities", [], [], ["n. 城市（city的复数）"], ExamTags.None, "city"),
        new("leave", "leave", [], [], ["v. 离开"], ExamTags.Zk | ExamTags.Gk, null),
        new("left", "left", [], [], ["a. 左边的", "leave的过去式和过去分词"], ExamTags.Zk | ExamTags.Gk, "leave"),
        new("tune", "tune", [], [], ["n. 曲调"], ExamTags.Gk | ExamTags.Cet4 | ExamTags.Cet6 | ExamTags.Ky, null),
        new("tuned", "tuned", [], [], ["[计] 调谐的"], ExamTags.None, "tune"),
        new("look", "look", ["lʊk"], [], ["v. 看"], ExamTags.Zk | ExamTags.Gk, null),
        new("looked", "looked", [], [], ["v. 看, 瞧( look的过去式和过去分词 ); 注意"], ExamTags.None, "look"),
        new("be", "be", [], [], ["v. 是"], ExamTags.Zk | ExamTags.Gk, null),
        new("he", "he", [], [], ["pron. 他"], ExamTags.Zk | ExamTags.Gk, null),
        new("the", "the", [], [], ["art. 这, 那"], ExamTags.Zk | ExamTags.Gk, null),
        new("way", "way", [], [], ["n. 路, 方式"], ExamTags.Zk | ExamTags.Gk, null),
        new("by", "by", [], [], ["prep. 通过, 在旁边"], ExamTags.Zk | ExamTags.Gk, null),
        new("give", "give", [], [], ["v. 给"], ExamTags.Zk | ExamTags.Gk, null),
        new("in", "in", [], [], ["prep. 在……里"], ExamTags.Zk | ExamTags.Gk, null),
        new("up", "up", [], [], ["adv. 向上"], ExamTags.Zk | ExamTags.Gk, null),
        new("on", "on", [], [], ["prep. 在……上"], ExamTags.Zk | ExamTags.Gk, null),
        new("come", "come", [], [], ["v. 来"], ExamTags.Zk | ExamTags.Gk, null),
        new("with", "with", [], [], ["prep. 和"], ExamTags.Zk | ExamTags.Gk, null),
        new("she", "she", [], [], ["pron. 她"], ExamTags.Zk | ExamTags.Gk, null),
        new("word", "word", [], [], ["n. 词"], ExamTags.Zk | ExamTags.Gk, null),
        new("is", "is", [], [], ["be的现在式第三人称", "[计] 加下标次序"], ExamTags.None, "be"),
        new("throne", "throne", ["θrəʊn"], ["θroʊn"], ["n. 王位"], ExamTags.Cet4 | ExamTags.Cet6 | ExamTags.Ky, null),
        new("frequency", "frequency", [], [], ["n. 频率"], ExamTags.Cet6 | ExamTags.Ky, null),
        new("valve", "valve", [], [], ["n. 阀门"], ExamTags.Cet6, null),
        new("transmitter", "transmitter", [], ["trænzˈmɪtər"], ["n. 发射机"], ExamTags.None, null),
        new("flashlight", "flashlight", [], [], ["n. 手电筒"], ExamTags.Cet4, null),
        new("read", "read", ["riːd", "red"], [], ["v. 读"], ExamTags.Zk | ExamTags.Gk, null),
        new("well-known", "well-known", [], [], ["a. 众所周知的"], ExamTags.Cet4 | ExamTags.Cet6, null),
        new("dragon", "dragon", [], [], ["n. 龙"], ExamTags.Cet4 | ExamTags.Cet6 | ExamTags.Ky, null),
        new("carry", "carry", [], [], ["v. 搬运"], ExamTags.Zk | ExamTags.Gk, null),
        new("stop", "stop", [], [], ["v. 停止"], ExamTags.Zk | ExamTags.Gk, null),
        new("hope", "hope", [], [], ["v. 希望"], ExamTags.Zk | ExamTags.Gk, null),
        new("box", "box", [], [], ["n. 盒子"], ExamTags.Zk | ExamTags.Gk, null),
        new("baby", "baby", [], [], ["n. 婴儿"], ExamTags.Zk | ExamTags.Gk, null),
        new("heading", "heading", [], [], ["n. 标题"], ExamTags.None, "head"),
        new("head", "head", [], [], ["n. 头"], ExamTags.Zk | ExamTags.Gk, null),
        new("foo", "foo", [], [], ["n. 测试"], ExamTags.None, "bar"),
    ];

    public static IReadOnlyDictionary<string, string> Lemmas { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["ran"] = "run",
    };

    public static IReadOnlyList<(string Key, PhraseEntry Phrase)> Phrases { get; } =
    [
        ("look up", new PhraseEntry("look up", ["查阅, 查找"])),
        ("give in", new PhraseEntry("give in", ["屈服"])),
        ("give up", new PhraseEntry("give up", ["放弃"])),
        ("come up", new PhraseEntry("come up", ["出现"])),
        ("come up with", new PhraseEntry("come up with", ["想出"])),
        ("by the way", new PhraseEntry("by the way", ["顺便说"])),
        ("leave behind", new PhraseEntry("leave behind", ["留下"])),
        ("leave behind", new PhraseEntry("left behind", ["落后的"])),
    ];

    public static MemoryLexiconStore Create()
    {
        var store = new MemoryLexiconStore();
        foreach (var word in Words)
            store.AddWord(word);
        foreach (var (form, lemma) in Lemmas)
            store.AddLemma(form, lemma);
        foreach (var (key, phrase) in Phrases)
            store.AddPhrase(key, phrase);
        return store;
    }
}
