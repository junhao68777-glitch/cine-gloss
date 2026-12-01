using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Translation;

public sealed class RealTraceKeyScan
{
    [Fact(Explicit = true)]
    public async Task Records_do_not_contain_api_key()
    {
        var traceDir = Environment.GetEnvironmentVariable("CINEGLOSS_TRACE_DIR");
        if (string.IsNullOrWhiteSpace(traceDir) || !Directory.Exists(traceDir))
            Assert.Skip("CINEGLOSS_TRACE_DIR is not set or does not exist.");

        var secrets = new UserCredentialReader();
        var apiKey = secrets.Read(TranslationSecrets.ApiKey);
        Assert.False(string.IsNullOrWhiteSpace(apiKey), "API key not found in Windows Credential Manager.");

        var files = Directory.EnumerateFiles(traceDir, "*.json.gz", SearchOption.AllDirectories).ToArray();
        Assert.NotEmpty(files);

        var ct = TestContext.Current.CancellationToken;
        foreach (var file in files)
        {
            await using var fs = File.OpenRead(file);
            await using var gz = new GZipStream(fs, CompressionMode.Decompress);
            using var reader = new StreamReader(gz, Encoding.UTF8);
            var text = await reader.ReadToEndAsync(ct);
            Assert.DoesNotContain(apiKey!, text, StringComparison.Ordinal);
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"Scanned {files.Length} trace files; API key not found.");
    }

    private sealed class UserCredentialReader : ISecretStore
    {
        private const uint CredTypeGeneric = 1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CREDENTIAL
        {
            public uint Flags;
            public uint Type;
            public IntPtr TargetName;
            public IntPtr Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public IntPtr TargetAlias;
            public IntPtr UserName;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredReadW(string target, uint type, uint reservedFlag, out IntPtr credentialPtr);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern void CredFree(IntPtr cred);

        public string? Read(string key)
        {
            if (!CredReadW(key, CredTypeGeneric, 0, out var ptr))
                return null;
            try
            {
                var cred = Marshal.PtrToStructure<CREDENTIAL>(ptr);
                if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0)
                    return string.Empty;
                var bytes = new byte[cred.CredentialBlobSize];
                Marshal.Copy(cred.CredentialBlob, bytes, 0, bytes.Length);
                return Encoding.UTF8.GetString(bytes);
            }
            finally
            {
                CredFree(ptr);
            }
        }

        public void Write(string key, string secret) => throw new NotSupportedException();
        public void Delete(string key) => throw new NotSupportedException();
    }
}
