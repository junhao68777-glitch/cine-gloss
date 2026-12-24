using System.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Lexicon;

public sealed class SqliteLexiconStore : ILexiconStore, IDisposable
{
    private static readonly string[] WarmupWords =
    [
        "the", "be", "to", "of", "and", "a", "in", "that", "have", "i",
        "it", "for", "not", "on", "with", "he", "as", "you", "do", "at",
        "this", "but", "his", "by", "from", "they", "we", "say", "her", "she",
        "or", "an", "will", "my", "one", "all", "would", "there", "their", "what",
        "so", "up", "out", "if", "about", "who", "get", "which", "look", "running",
    ];

    private readonly Lock _gate = new();
    private readonly SqliteConnection _connection;
    private readonly SqliteCommand _wordCmd;
    private readonly SqliteParameter _wordParam;
    private readonly SqliteCommand _lemmaCmd;
    private readonly SqliteParameter _lemmaParam;
    private readonly SqliteCommand _phraseCmd;
    private readonly SqliteParameter _phraseParam;

    private SqliteLexiconStore(SqliteConnection connection)
    {
        _connection = connection;

        _wordCmd = connection.CreateCommand();
        _wordCmd.CommandText = "SELECT headword, phonetic_uk, phonetic_us, senses, tags, lemma FROM word WHERE word = $w";
        _wordParam = _wordCmd.Parameters.Add("$w", SqliteType.Text);
        _wordCmd.Prepare();

        _lemmaCmd = connection.CreateCommand();
        _lemmaCmd.CommandText = "SELECT lemma FROM lemma WHERE form = $f";
        _lemmaParam = _lemmaCmd.Parameters.Add("$f", SqliteType.Text);
        _lemmaCmd.Prepare();

        _phraseCmd = connection.CreateCommand();
        _phraseCmd.CommandText = "SELECT phrase, senses FROM phrase WHERE key = $k ORDER BY phrase";
        _phraseParam = _phraseCmd.Parameters.Add("$k", SqliteType.Text);
        _phraseCmd.Prepare();
    }

    public static SqliteLexiconStore? TryOpen(string path, IAppLog log)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            log.Write("lexicon.missing", "reason=file");
            return null;
        }

        var sw = Stopwatch.StartNew();
        SqliteConnection? connection = null;
        SqliteLexiconStore? store = null;
        try
        {
            var cs = new SqliteConnectionStringBuilder
            {
                DataSource = Path.GetFullPath(path),
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            }.ToString();

            connection = new SqliteConnection(cs);
            connection.Open();

            using (var verCmd = connection.CreateCommand())
            {
                verCmd.CommandText = "PRAGMA user_version;";
                var version = Convert.ToInt32(verCmd.ExecuteScalar());
                if (version != LexiconSchema.Version)
                {
                    connection.Dispose();
                    log.Write("lexicon.missing", "reason=version");
                    return null;
                }
            }

            store = new SqliteLexiconStore(connection);
            connection = null;

            foreach (var word in WarmupWords)
                _ = store.FindWord(word);
            _ = store.FindPhrases("look up");

            sw.Stop();
            log.Write("lexicon.opened", $"ms={sw.ElapsedMilliseconds}");
            return store;
        }
        catch (SqliteException)
        {
            store?.Dispose();
            connection?.Dispose();
            log.Write("lexicon.missing", "reason=error");
            return null;
        }
    }

    public WordEntry? FindWord(string word)
    {
        lock (_gate)
        {
            _wordParam.Value = word;
            using var reader = _wordCmd.ExecuteReader();
            if (!reader.Read())
                return null;

            var headword = reader.GetString(0);
            var uk = SplitPipe(reader.GetString(1));
            var us = SplitPipe(reader.GetString(2));
            var senses = SplitNewline(reader.GetString(3));
            var tags = (ExamTags)reader.GetInt32(4);
            var lemma = reader.IsDBNull(5) ? null : reader.GetString(5);

            return new WordEntry(word, headword, uk, us, senses, tags, lemma);
        }
    }

    public string? FindLemma(string form)
    {
        lock (_gate)
        {
            _lemmaParam.Value = form;
            var result = _lemmaCmd.ExecuteScalar();
            return result is string s ? s : null;
        }
    }

    public IReadOnlyList<PhraseEntry> FindPhrases(string key)
    {
        lock (_gate)
        {
            _phraseParam.Value = key;
            using var reader = _phraseCmd.ExecuteReader();
            List<PhraseEntry>? list = null;
            while (reader.Read())
            {
                list ??= [];
                list.Add(new PhraseEntry(reader.GetString(0), SplitNewline(reader.GetString(1))));
            }
            return list ?? (IReadOnlyList<PhraseEntry>)[];
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _wordCmd.Dispose();
            _lemmaCmd.Dispose();
            _phraseCmd.Dispose();
            _connection.Dispose();
        }
    }

    private static IReadOnlyList<string> SplitPipe(string value) =>
        string.IsNullOrEmpty(value) ? [] : value.Split('|');

    private static IReadOnlyList<string> SplitNewline(string value) =>
        string.IsNullOrEmpty(value) ? [] : value.Split('\n');
}
