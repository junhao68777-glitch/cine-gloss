namespace CineGloss.Core.Abstractions;

public interface IAppLog
{
    // Fields contain only documented, non-identifying key=value pairs.
    void Write(string eventName, string fields);
}
