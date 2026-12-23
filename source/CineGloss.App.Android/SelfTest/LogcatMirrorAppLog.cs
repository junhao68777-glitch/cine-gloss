using Android.Util;
using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.SelfTest;

internal sealed class LogcatMirrorAppLog(IAppLog inner) : IAppLog
{
    public void Write(string eventName, string fields)
    {
        inner.Write(eventName, fields);
        Log.Info("CGLOG", $"{eventName} {fields}".Replace('\r', ' ').Replace('\n', ' '));
    }
}
