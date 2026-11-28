using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using CineGloss.Core.Abstractions;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.Credentials;

namespace CineGloss.App.Windows.Security;

internal sealed class CredentialSecretStore(string? scope) : ISecretStore
{
    private const string Prefix = "CineGloss/";

    public unsafe string? Read(string key)
    {
        var target = MapTarget(key);
        if (!PInvoke.CredRead(target, CRED_TYPE.CRED_TYPE_GENERIC, out var credentialHandle))
        {
            var error = Marshal.GetLastWin32Error();
            if (error == (int)WIN32_ERROR.ERROR_NOT_FOUND)
                return null;
            throw new Win32Exception(error);
        }

        using (credentialHandle)
        {
            var credential = (CREDENTIALW*)credentialHandle.DangerousGetHandle();
            if (credential == null || credential->CredentialBlob == null || credential->CredentialBlobSize == 0)
                return string.Empty;
            var span = new ReadOnlySpan<byte>(credential->CredentialBlob, (int)credential->CredentialBlobSize);
            return Encoding.UTF8.GetString(span);
        }
    }

    public unsafe void Write(string key, string secret)
    {
        var target = MapTarget(key);
        var bytes = Encoding.UTF8.GetBytes(secret);

        fixed (char* targetPtr = target)
        fixed (char* userPtr = "CineGloss")
        fixed (byte* blobPtr = bytes)
        {
            var credential = new CREDENTIALW
            {
                Type = CRED_TYPE.CRED_TYPE_GENERIC,
                TargetName = new PWSTR(targetPtr),
                UserName = new PWSTR(userPtr),
                Persist = CRED_PERSIST.CRED_PERSIST_LOCAL_MACHINE,
                CredentialBlobSize = (uint)bytes.Length,
                CredentialBlob = blobPtr
            };

            if (!PInvoke.CredWrite(in credential, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    public void Delete(string key)
    {
        var target = MapTarget(key);
        if (!PInvoke.CredDelete(target, CRED_TYPE.CRED_TYPE_GENERIC))
        {
            var error = Marshal.GetLastWin32Error();
            if (error != (int)WIN32_ERROR.ERROR_NOT_FOUND)
                throw new Win32Exception(error);
        }
    }

    private string MapTarget(string key)
    {
        if (string.IsNullOrWhiteSpace(scope))
            return key;
        var trimmedScope = scope.Trim();
        return key.StartsWith(Prefix, StringComparison.Ordinal)
            ? $"{Prefix}test/{trimmedScope}/{key[Prefix.Length..]}"
            : $"{Prefix}test/{trimmedScope}/{key}";
    }
}
