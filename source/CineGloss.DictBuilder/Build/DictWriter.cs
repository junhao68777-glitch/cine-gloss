using CineGloss.Core.Lexicon;
using Microsoft.Data.Sqlite;

namespace CineGloss.DictBuilder.Build;

internal static class DictWriter
{
    public static void Write(string path, DictData data)
    {
        var fullPath = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        if (File.Exists(fullPath))
            File.Delete(fullPath);

        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Pooling = false,
        }.ToString();

        using (var conn = new SqliteConnection(cs))
        {
            conn.Open();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"""
                    PRAGMA journal_mode = OFF;
                    PRAGMA synchronous = OFF;
                    PRAGMA user_version = {LexiconSchema.Version};
                    CREATE TABLE word (
                        word TEXT PRIMARY KEY,
                        headword TEXT NOT NULL,
                        phonetic_uk TEXT NOT NULL,
                        phonetic_us TEXT NOT NULL,
                        senses TEXT NOT NULL,
                        tags INTEGER NOT NULL,
                        lemma TEXT
                    ) WITHOUT ROWID;
                    CREATE TABLE lemma (
                        form TEXT PRIMARY KEY,
                        lemma TEXT NOT NULL
                    ) WITHOUT ROWID;
                    CREATE TABLE phrase (
                        key TEXT NOT NULL,
                        phrase TEXT NOT NULL,
                        senses TEXT NOT NULL,
                        PRIMARY KEY (key, phrase)
                    ) WITHOUT ROWID;
                    """;
                cmd.ExecuteNonQuery();
            }

            using (var tx = conn.BeginTransaction())
            {
                using (var wordCmd = conn.CreateCommand())
                {
                    wordCmd.Transaction = tx;
                    wordCmd.CommandText = "INSERT INTO word (word, headword, phonetic_uk, phonetic_us, senses, tags, lemma) VALUES ($w, $h, $uk, $us, $s, $t, $l)";
                    var pW = wordCmd.Parameters.Add("$w", SqliteType.Text);
                    var pH = wordCmd.Parameters.Add("$h", SqliteType.Text);
                    var pUk = wordCmd.Parameters.Add("$uk", SqliteType.Text);
                    var pUs = wordCmd.Parameters.Add("$us", SqliteType.Text);
                    var pS = wordCmd.Parameters.Add("$s", SqliteType.Text);
                    var pT = wordCmd.Parameters.Add("$t", SqliteType.Integer);
                    var pL = wordCmd.Parameters.Add("$l", SqliteType.Text);
                    wordCmd.Prepare();

                    foreach (var w in data.Words)
                    {
                        pW.Value = w.Word;
                        pH.Value = w.Headword;
                        pUk.Value = string.Join('|', w.PhoneticsUk);
                        pUs.Value = string.Join('|', w.PhoneticsUs);
                        pS.Value = string.Join('\n', w.Senses);
                        pT.Value = (int)w.Tags;
                        pL.Value = w.Lemma is null ? DBNull.Value : w.Lemma;
                        wordCmd.ExecuteNonQuery();
                    }
                }

                using (var lemmaCmd = conn.CreateCommand())
                {
                    lemmaCmd.Transaction = tx;
                    lemmaCmd.CommandText = "INSERT INTO lemma (form, lemma) VALUES ($f, $l)";
                    var pF = lemmaCmd.Parameters.Add("$f", SqliteType.Text);
                    var pL = lemmaCmd.Parameters.Add("$l", SqliteType.Text);
                    lemmaCmd.Prepare();

                    foreach (var (form, lemma) in data.Lemmas)
                    {
                        pF.Value = form;
                        pL.Value = lemma;
                        lemmaCmd.ExecuteNonQuery();
                    }
                }

                using (var phraseCmd = conn.CreateCommand())
                {
                    phraseCmd.Transaction = tx;
                    phraseCmd.CommandText = "INSERT INTO phrase (key, phrase, senses) VALUES ($k, $p, $s)";
                    var pK = phraseCmd.Parameters.Add("$k", SqliteType.Text);
                    var pP = phraseCmd.Parameters.Add("$p", SqliteType.Text);
                    var pS = phraseCmd.Parameters.Add("$s", SqliteType.Text);
                    phraseCmd.Prepare();

                    foreach (var (key, phrase) in data.Phrases)
                    {
                        pK.Value = key;
                        pP.Value = phrase.Phrase;
                        pS.Value = string.Join('\n', phrase.Senses);
                        phraseCmd.ExecuteNonQuery();
                    }
                }

                tx.Commit();
            }

            using (var vacuum = conn.CreateCommand())
            {
                vacuum.CommandText = "VACUUM;";
                vacuum.ExecuteNonQuery();
            }
        }

        SqliteConnection.ClearAllPools();
    }
}
