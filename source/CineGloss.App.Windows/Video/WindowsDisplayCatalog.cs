using System.Runtime.InteropServices;
using CineGloss.Core.Playback;
using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace CineGloss.App.Windows.Video;

/// <summary>
/// Lists active screens through the display configuration API and identifies each by its EDID model, so a choice made
/// for "HISENSE" in settings (PLY-12) follows that projector across ports and restarts.
/// </summary>
internal sealed class WindowsDisplayCatalog(Func<nint> appWindow) : IDisplayCatalog
{
    public IReadOnlyList<ConnectedDisplay> List()
    {
        var current = GdiNameOf(PInvoke.MonitorFromWindow(new HWND(appWindow()), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));
        return Query().Select(path => path.Display with { HasAppWindow = path.GdiName == current }).ToArray();
    }

    /// <summary>The screen showing <paramref name="monitor"/>, or null when Windows is changing the configuration.</summary>
    public static ConnectedDisplay? Find(HMONITOR monitor)
    {
        var name = GdiNameOf(monitor);
        return name is null ? null : Query().FirstOrDefault(path => path.GdiName == name)?.Display;
    }

    private static unsafe string? GdiNameOf(HMONITOR monitor)
    {
        if (monitor.IsNull)
            return null;
        var info = new MONITORINFOEXW();
        info.monitorInfo.cbSize = (uint)sizeof(MONITORINFOEXW);
        return PInvoke.GetMonitorInfo(monitor, (MONITORINFO*)&info) ? info.szDevice.ToString() : null;
    }

    private sealed record DisplayPath(string GdiName, ConnectedDisplay Display);

    private static unsafe List<DisplayPath> Query()
    {
        const QUERY_DISPLAY_CONFIG_FLAGS flags = QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS;
        DISPLAYCONFIG_PATH_INFO[] paths;
        DISPLAYCONFIG_MODE_INFO[] modes;
        WIN32_ERROR result;
        do
        {
            if (PInvoke.GetDisplayConfigBufferSizes(flags, out var pathCount, out var modeCount) != WIN32_ERROR.ERROR_SUCCESS)
                return [];
            paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            fixed (DISPLAYCONFIG_PATH_INFO* pathPtr = paths)
            fixed (DISPLAYCONFIG_MODE_INFO* modePtr = modes)
            {
                result = PInvoke.QueryDisplayConfig(flags, &pathCount, pathPtr, &modeCount, modePtr, null);
            }
            Array.Resize(ref paths, (int)pathCount);
            Array.Resize(ref modes, (int)modeCount);
        }
        while (result == WIN32_ERROR.ERROR_INSUFFICIENT_BUFFER);
        if (result != WIN32_ERROR.ERROR_SUCCESS)
            return [];

        var list = new List<DisplayPath>(paths.Length);
        foreach (var path in paths)
        {
            if (Read(path, modes) is { } display)
                list.Add(display);
        }
        return list;
    }

    private static unsafe DisplayPath? Read(DISPLAYCONFIG_PATH_INFO path, DISPLAYCONFIG_MODE_INFO[] modes)
    {
        var source = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
        source.header.type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
        source.header.size = (uint)sizeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME);
        source.header.adapterId = path.sourceInfo.adapterId;
        source.header.id = path.sourceInfo.id;
        if (PInvoke.DisplayConfigGetDeviceInfo(&source.header) != 0)
            return null;

        var target = new DISPLAYCONFIG_TARGET_DEVICE_NAME();
        target.header.type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
        target.header.size = (uint)sizeof(DISPLAYCONFIG_TARGET_DEVICE_NAME);
        target.header.adapterId = path.targetInfo.adapterId;
        target.header.id = path.targetInfo.id;
        if (PInvoke.DisplayConfigGetDeviceInfo(&target.header) != 0)
            return null;

        var color = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO();
        color.header.type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO;
        color.header.size = (uint)sizeof(DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO);
        color.header.adapterId = path.targetInfo.adapterId;
        color.header.id = path.targetInfo.id;
        // Bit 1 of the bit field is advancedColorEnabled.
        var hdr = PInvoke.DisplayConfigGetDeviceInfo(&color.header) == 0 && (color.Anonymous.value & 0x2) != 0;

        var connection = ConnectionOf(path.targetInfo.outputTechnology);
        var (width, height) = SourceSize(path, modes);
        var rate = path.targetInfo.refreshRate;
        var hz = rate.Denominator == 0 ? 0 : (int)Math.Round((double)rate.Numerator / rate.Denominator);
        var friendly = target.monitorFriendlyDeviceName.ToString();
        var name = !string.IsNullOrWhiteSpace(friendly) ? friendly.Trim()
            : connection == DisplayConnection.Internal ? "内置屏幕" : "显示器";
        // Bit 2 of the bit field is edidIdsValid.
        var id = (target.flags.Anonymous.value & 0x4) != 0
            ? DisplayIds.FromEdid(target.edidManufactureId, target.edidProductCodeId)
            : target.monitorDevicePath.ToString();
        return new DisplayPath(source.viewGdiDeviceName.ToString(),
            new ConnectedDisplay(id, name, width, height, hz, connection, hdr, HasAppWindow: false));
    }

    private static (int Width, int Height) SourceSize(DISPLAYCONFIG_PATH_INFO path, DISPLAYCONFIG_MODE_INFO[] modes)
    {
        var index = path.sourceInfo.Anonymous.modeInfoIdx;
        if (index >= modes.Length || modes[index].infoType != DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)
            return (0, 0);
        var mode = modes[index].Anonymous.sourceMode;
        return ((int)mode.width, (int)mode.height);
    }

    private static DisplayConnection ConnectionOf(DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY technology) => technology switch
    {
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL or
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED or
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED => DisplayConnection.Internal,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_HDMI => DisplayConnection.Hdmi,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EXTERNAL => DisplayConnection.DisplayPort,
        _ => DisplayConnection.Other
    };
}
