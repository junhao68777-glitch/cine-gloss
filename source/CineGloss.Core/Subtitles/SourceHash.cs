using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CineGloss.Core.Subtitles;

public static class SourceHash
{
    public static string Compute(IReadOnlyList<Cue> cues)
    {
        var sb = new StringBuilder();
        sb.Append(cues.Count.ToString(CultureInfo.InvariantCulture));
        sb.Append('\n');
        for (var i = 0; i < cues.Count; i++)
        {
            if (i > 0)
                sb.Append('\n');
            sb.Append(cues[i].Text);
        }
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexStringLower(hash);
    }
}
