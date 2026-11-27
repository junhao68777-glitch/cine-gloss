using System.Runtime.InteropServices;

namespace CineGloss.Infrastructure.Mpv;

internal static partial class MpvNative
{
    private const string Library = "libmpv-2";

    [LibraryImport(Library, EntryPoint = "mpv_create")]
    internal static partial nint Create();

    [LibraryImport(Library, EntryPoint = "mpv_initialize")]
    internal static partial int Initialize(nint handle);

    [LibraryImport(Library, EntryPoint = "mpv_terminate_destroy")]
    internal static partial void TerminateDestroy(nint handle);

    [LibraryImport(Library, EntryPoint = "mpv_set_option_string", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SetOptionString(nint handle, string name, string value);

    [LibraryImport(Library, EntryPoint = "mpv_set_property_string", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SetPropertyString(nint handle, string name, string value);

    [LibraryImport(Library, EntryPoint = "mpv_get_property_string", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint GetPropertyString(nint handle, string name);

    [LibraryImport(Library, EntryPoint = "mpv_free")]
    internal static partial void Free(nint data);

    [LibraryImport(Library, EntryPoint = "mpv_command", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int Command(nint handle, string?[] arguments);

    [LibraryImport(Library, EntryPoint = "mpv_observe_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int ObserveProperty(nint handle, ulong userdata, string name, MpvFormat format);

    [LibraryImport(Library, EntryPoint = "mpv_wait_event")]
    internal static unsafe partial MpvEvent* WaitEvent(nint handle, double timeout);

    [LibraryImport(Library, EntryPoint = "mpv_wakeup")]
    internal static partial void Wakeup(nint handle);

    [LibraryImport(Library, EntryPoint = "mpv_error_string")]
    internal static partial nint ErrorString(int error);

    [LibraryImport(Library, EntryPoint = "mpv_request_log_messages", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int RequestLogMessages(nint handle, string level);
}

internal enum MpvFormat { None = 0, String = 1, Flag = 3, Double = 5 }

internal enum MpvEventId
{
    Shutdown = 1, LogMessage = 2, StartFile = 6, EndFile = 7, FileLoaded = 8,
    VideoReconfig = 17, PlaybackRestart = 21, PropertyChange = 22,
}

[StructLayout(LayoutKind.Sequential)]
internal struct MpvEvent
{
    internal MpvEventId Id;
    internal int Error;
    internal ulong ReplyUserdata;
    internal nint Data;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MpvEventProperty
{
    internal nint Name;
    internal MpvFormat Format;
    internal nint Data;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MpvEventEndFile
{
    internal int Reason;
    internal int Error;
    internal long PlaylistEntryId;
    internal long PlaylistInsertId;
    internal int PlaylistInsertNumEntries;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MpvEventLogMessage
{
    internal nint Prefix;
    internal nint Level;
    internal nint Text;
    internal int LogLevel;
}
