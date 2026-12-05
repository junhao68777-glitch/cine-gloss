using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CineGloss.Core.Translation.Requests;

namespace CineGloss.Core.Translation.Reference;

public static class ReferenceFingerprint
{
    public static string Compute(IReadOnlyList<ReferenceCue> shiftedCues) =>
        Compute(shiftedCues, TranslationPrompt.ReferencePromptVersion);

    public static string Compute(IReadOnlyList<ReferenceCue> shiftedCues, int promptVersion)
    {
        var canonical = new StringBuilder(promptVersion.ToString(CultureInfo.InvariantCulture));
        foreach (var cue in shiftedCues)
        {
            canonical.Append(CultureInfo.InvariantCulture,
                $"\n{cue.Rid}\n{(long)Math.Round(cue.Start.TotalMilliseconds)}\n{(long)Math.Round(cue.End.TotalMilliseconds)}\n{cue.Text}");
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));
    }
}
