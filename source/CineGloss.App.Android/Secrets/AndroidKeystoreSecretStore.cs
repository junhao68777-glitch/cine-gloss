using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Android.Security.Keystore;
using CineGloss.Core.Abstractions;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;

namespace CineGloss.App.Android.Secrets;

internal sealed class AndroidKeystoreSecretStore(string path, IAppLog log) : ISecretStore
{
    private const string Provider = "AndroidKeyStore";
    private const string Alias = "cinegloss-secrets";
    private const string Transformation = "AES/GCM/NoPadding";
    private const int IvLength = 12;
    private const int TagLength = 16;
    private readonly object gate = new();

    public string? Read(string key)
    {
        lock (gate)
        {
            var values = Load();
            if (!values.TryGetValue(key, out var encoded))
                return null;

            try
            {
                var payload = Convert.FromBase64String(encoded);
                if (payload.Length >= IvLength + TagLength)
                {
                    using var store = OpenKeyStore();
                    using var storedKey = store.GetKey(Alias, null);
                    if (storedKey is not null)
                    {
                        using var cipher = Cipher.GetInstance(Transformation)!;
                        using var parameters = new GCMParameterSpec(TagLength * 8, payload[..IvLength]);
                        cipher.Init(Javax.Crypto.CipherMode.DecryptMode, storedKey, parameters);
                        cipher.UpdateAAD(Encoding.UTF8.GetBytes(key));
                        var plaintext = cipher.DoFinal(payload, IvLength, payload.Length - IvLength)!;
                        try { return Encoding.UTF8.GetString(plaintext); }
                        finally { CryptographicOperations.ZeroMemory(plaintext); }
                    }
                }
            }
            catch (FormatException) { }
            catch (GeneralSecurityException) { }

            values.Remove(key);
            Save(values);
            log.Write("secrets.unreadable", key);
            return null;
        }
    }

    public void Write(string key, string value)
    {
        lock (gate)
        {
            var values = Load();
            using var store = OpenKeyStore();
            using var storedKey = store.GetKey(Alias, null) ?? CreateKey();
            using var cipher = Cipher.GetInstance(Transformation)!;
            cipher.Init(Javax.Crypto.CipherMode.EncryptMode, storedKey);
            cipher.UpdateAAD(Encoding.UTF8.GetBytes(key));
            var plaintext = Encoding.UTF8.GetBytes(value);
            try
            {
                var ciphertext = cipher.DoFinal(plaintext)!;
                var iv = cipher.GetIV()!;
                if (iv.Length != IvLength)
                    throw new CryptographicException("Android Keystore returned an unexpected IV length.");
                var payload = new byte[IvLength + ciphertext.Length];
                iv.CopyTo(payload, 0);
                ciphertext.CopyTo(payload, IvLength);
                values[key] = Convert.ToBase64String(payload);
                Save(values);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plaintext);
            }
        }
    }

    public void Delete(string key)
    {
        lock (gate)
        {
            var values = Load();
            if (values.Remove(key))
                Save(values);
        }
    }

    private static KeyStore OpenKeyStore()
    {
        var store = KeyStore.GetInstance(Provider)!;
        store.Load(null);
        return store;
    }

    private static ISecretKey CreateKey()
    {
        using var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, Provider)!;
        using var parameters = new KeyGenParameterSpec.Builder(Alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetKeySize(256)!
            .SetBlockModes(KeyProperties.BlockModeGcm)!
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!
            .SetUserAuthenticationRequired(false)!
            .Build()!;
        generator.Init(parameters);
        return generator.GenerateKey()!;
    }

    private Dictionary<string, string> Load() => File.Exists(path)
        ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? new(StringComparer.Ordinal)
        : new(StringComparer.Ordinal);

    private void Save(Dictionary<string, string> values)
    {
        var pending = path + ".new";
        try
        {
            using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, values);
                stream.Flush(flushToDisk: true);
            }
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            File.Delete(pending);
        }
    }
}
