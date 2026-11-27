using System.Runtime.InteropServices;

namespace CineGloss.Infrastructure.Mpv;

public sealed class MpvException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;

    internal static string GetMessage(int code) =>
        Marshal.PtrToStringUTF8(MpvNative.ErrorString(code)) ?? $"mpv error {code}";

    internal static void Check(int code)
    {
        if (code < 0)
            throw new MpvException(code, GetMessage(code));
    }
}
