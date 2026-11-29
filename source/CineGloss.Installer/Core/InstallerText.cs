using System.Globalization;

namespace CineGloss.Installer.Core;

/// <summary>All user-visible installer text (product-design-installer.md).</summary>
public static class InstallerText
{
    public const string DefaultFooter = "程序和数据都放在这个文件夹，卸载时一起删除";
    public const string AppRunning = "CineGloss 正在运行，请先关闭它再安装。";

    public const string NeedFullPath = @"请填写完整路径，例如 D:\CineGloss";
    public const string InvalidCharacters = "路径里有不能使用的字符";
    public const string NotLocalDisk = "请选择本机硬盘上的位置";
    public const string InsideLegacyData = "不能装在旧数据文件夹里，请换一个位置";
    public const string DriveRootAppended = @"不能直接装在磁盘根目录，已自动加上 \CineGloss。";
    public const string FolderOccupied = "该位置已有其他文件，请换一个文件夹";
    public const string PathTooLong = "路径太长，请换一个短一些的位置";
    public const string NeedsAdmin = "这个位置需要管理员权限，请换一个文件夹";

    public static string DriveMissing(char letter) => $"{letter} 盘不存在";
    public static string NonEmptyAppended(string original) => $@"{original} 不是空文件夹，已自动加上 \CineGloss。卸载时只删除这个文件夹。";
    public static string NotEnoughSpace(long required, long free) => $"磁盘空间不足：需要约 {Size(required)}，可用 {Size(free)}";
    public static string SystemDriveWarning(char letter) => $"将装在 {letter} 盘。有其他硬盘时，建议改到其他盘。";
    public static string DiskName(char letter) => $"{letter} 盘";
    public static string DiskSpace(long free, long required) => $"可用 {Size(free)}，需要约 {Size(required)}";

    public static string Version(string version) => $"版本 {version}";
    public static string Installed(string? version, string location) =>
        $"CineGloss {(string.IsNullOrEmpty(version) ? "" : version + " ")}已安装在 {location}。继续会在原位置重新安装，观看记录、翻译缓存等数据保留。";
    public static string LegacyFound(string location, long bytes) => $"在 {location} 发现 {Size(bytes)} 数据（翻译缓存、海报、观看记录）";

    public static string StepTitle(InstallStep step, long legacyBytes) => step switch
    {
        InstallStep.StashData => "暂存已有数据",
        InstallStep.InstallFiles => "安装程序文件",
        InstallStep.MoveLegacyData => $"移动已有数据（{Size(legacyBytes)}）",
        InstallStep.RestoreData => "恢复已有数据",
        InstallStep.DesktopShortcut => "创建桌面快捷方式",
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    public static string StepStatus(InstallStep step) => step switch
    {
        InstallStep.StashData => "正在暂存已有数据…",
        InstallStep.InstallFiles => "正在安装程序文件…",
        InstallStep.MoveLegacyData => "正在移动已有数据…",
        InstallStep.RestoreData => "正在恢复已有数据…",
        InstallStep.DesktopShortcut => "正在创建桌面快捷方式…",
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    public static string CopyStatus(long copied, long total) => $"正在移动已有数据… {Size(copied)} / {Size(total)}";

    public static string SetupExitCode(int code) => $"安装程序出错（代码 {code}）。";
    public static string ExtractFailed(string reason) => $"无法写入安装文件：{reason}。";

    /// <summary>Under 1 GB: whole MB; otherwise GB with one decimal and no trailing ".0".</summary>
    public static string Size(long bytes)
    {
        const double Mb = 1024d * 1024, Gb = Mb * 1024;
        if (bytes < Gb)
            return string.Create(CultureInfo.InvariantCulture, $"{Math.Round(bytes / Mb, MidpointRounding.AwayFromZero):0} MB");
        return string.Create(CultureInfo.InvariantCulture, $"{Math.Round(bytes / Gb, 1, MidpointRounding.AwayFromZero):0.#} GB");
    }

    /// <summary>Reason text for an exception, without a trailing full stop.</summary>
    public static string Describe(Exception ex)
    {
        switch ((uint)ex.HResult)
        {
            case 0x80070070 or 0x80070027:
                return "磁盘空间不足";
            case 0x80070020 or 0x80070021:
                return "有文件正被其他程序使用";
        }
        if (ex is UnauthorizedAccessException)
            return "没有访问权限";
        return ex.Message.Trim().TrimEnd('.', '。');
    }
}
