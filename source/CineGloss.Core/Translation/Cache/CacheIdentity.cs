using System.Security.Cryptography;
using System.Text;
using CineGloss.Core.Translation.Requests;

namespace CineGloss.Core.Translation.Cache;

public static class CacheIdentity
{
    public static string Fingerprint(ModelProfile profile, int basicWordListVersion)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var host = profile.BaseUrl.Host.ToLowerInvariant();
        var input = FormattableString.Invariant(
            $"{host}\n{profile.Model}\n{TranslationPrompt.PromptVersion}\n{TranslationPrompt.OutputFormatVersion}\n{TranslationPrompt.GlossRuleVersion}\n{basicWordListVersion}");
        return Sha256Hex(input);
    }

    public static string CacheKey(string sourceHash, string fingerprint, string referenceFingerprint) =>
        Sha256Hex(referenceFingerprint.Length == 0
            ? $"{sourceHash}\n{fingerprint}"
            : $"{sourceHash}\n{fingerprint}\n{referenceFingerprint}");

    private static string Sha256Hex(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(hash);
    }
}
