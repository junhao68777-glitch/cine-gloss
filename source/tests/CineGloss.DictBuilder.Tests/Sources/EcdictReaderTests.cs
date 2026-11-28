using CineGloss.DictBuilder.Sources;

namespace CineGloss.DictBuilder.Tests.Sources;

public sealed class EcdictReaderTests
{
    [Fact]
    public void Reads_quoted_fields()
    {
        const string csv = """
            word,phonetic,definition,translation,pos,collins,oxford,tag,bnc,frq,exchange,detail,audio
            run,rʌn,"move fast","v. 跑, ""奔跑""\nn. 赛跑",v:90,5,1,zk gk,100,120,p:ran/i:running,,
            """;

        var rows = EcdictReader.Read(new StringReader(csv)).ToList();
        var row = Assert.Single(rows);
        Assert.Equal("run", row.Word);
        Assert.Equal("rʌn", row.Phonetic);
        Assert.Equal("v. 跑, \"奔跑\"\\nn. 赛跑", row.Translation);
    }

    [Fact]
    public void Reads_frq_and_exchange()
    {
        const string csv = """
            word,phonetic,translation,tag,frq,exchange
            went,went,go的过去式,,45,0:go/1:p
            """;

        var row = Assert.Single(EcdictReader.Read(new StringReader(csv)));
        Assert.Equal(45, row.Frq);
        Assert.Equal("0:go/1:p", row.Exchange);
    }
}
