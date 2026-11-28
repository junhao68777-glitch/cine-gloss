using CineGloss.Core.Lexicon;
using CineGloss.DictBuilder.Build;
using Microsoft.Data.Sqlite;

namespace CineGloss.DictBuilder.Tests.Build;

public sealed class DictWriterTests
{
    [Fact]
    public void Writes_schema_and_rows()
    {
        var tempDir = TestPaths.NewTempDirectory();
        var dbPath = Path.Combine(tempDir, "dict.db");
        try
        {
            var data = new DictData(
                [new WordEntry("read", "read", ["riːd", "red"], ["riːd"], ["v. 读", "n. 阅读"], ExamTags.Zk | ExamTags.Gk, null)],
                new Dictionary<string, string>(StringComparer.Ordinal) { ["ran"] = "run" },
                [("look up", new PhraseEntry("look up", ["查阅"]))]);

            DictWriter.Write(dbPath, data);

            using (var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly;Pooling=False"))
            {
                conn.Open();

                using (var ver = conn.CreateCommand())
                {
                    ver.CommandText = "PRAGMA user_version;";
                    Assert.Equal(1L, ver.ExecuteScalar());
                }

                using (var tables = conn.CreateCommand())
                {
                    tables.CommandText = "SELECT name FROM sqlite_master WHERE type='table' ORDER BY name;";
                    var names = new List<string>();
                    using var r = tables.ExecuteReader();
                    while (r.Read()) names.Add(r.GetString(0));
                    Assert.Equal(["lemma", "phrase", "word"], names);
                }

                using (var w = conn.CreateCommand())
                {
                    w.CommandText = "SELECT phonetic_uk, senses, tags FROM word WHERE word='read';";
                    using var r = w.ExecuteReader();
                    Assert.True(r.Read());
                    Assert.Equal("riːd|red", r.GetString(0));
                    Assert.Equal("v. 读\nn. 阅读", r.GetString(1));
                    Assert.Equal((long)(ExamTags.Zk | ExamTags.Gk), r.GetInt64(2));
                }
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }
}
