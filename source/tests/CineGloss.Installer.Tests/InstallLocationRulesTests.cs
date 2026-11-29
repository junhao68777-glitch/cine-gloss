using CineGloss.Installer.Core;

namespace CineGloss.Installer.Tests;

public sealed class InstallLocationRulesTests
{
    private const long Gb = FakeDisk.Gb;
    private const string Legacy = @"C:\Users\u\AppData\Local\CineGloss";
    private const string Fallback = @"C:\Users\u\AppData\Local\CineGloss.App";
    private readonly FakeDisk disk = new();

    private InstallLocationRules Rules(ExistingInstall? existing = null, long legacyBytes = 0) =>
        new(disk, Legacy, Fallback, existing, Gb, legacyBytes);

    [Fact]
    public void Default_is_largest_non_system_drive()
    {
        disk.Drives['E'] = new(@"E:\", true, 100 * Gb, 90 * Gb);
        Assert.Equal(@"D:\CineGloss", Rules().GetDefaultLocation());
    }

    [Fact]
    public void Default_skips_drives_without_space_and_falls_back()
    {
        disk.Drives['D'] = new(@"D:\", true, 100 * Gb, Gb / 2);
        Assert.Equal(Fallback, Rules().GetDefaultLocation());
    }

    [Fact]
    public void Default_counts_legacy_data_copied_to_another_drive()
    {
        disk.Drives['D'] = new(@"D:\", true, 100 * Gb, 2 * Gb);
        Assert.Equal(@"D:\CineGloss", Rules(legacyBytes: Gb / 2).GetDefaultLocation());
        Assert.Equal(Fallback, Rules(legacyBytes: 3 * Gb).GetDefaultLocation());
    }

    [Fact]
    public void Default_is_existing_install()
    {
        Assert.Equal(@"E:\Apps\CineGloss", Rules(new ExistingInstall(@"E:\Apps\CineGloss", "1.0.0")).GetDefaultLocation());
    }

    [Theory]
    [InlineData("CineGloss", InstallerText.NeedFullPath)]
    [InlineData(@"\\server\share\CineGloss", InstallerText.NeedFullPath)]
    [InlineData(@"D:\a<b", InstallerText.InvalidCharacters)]
    [InlineData(@"D:\a:b", InstallerText.InvalidCharacters)]
    [InlineData(@"Q:\CineGloss", "Q 盘不存在")]
    [InlineData(@"C:\Users\u\AppData\Local\CineGloss", InstallerText.InsideLegacyData)]
    [InlineData(@"c:\users\u\appdata\local\cinegloss\x", InstallerText.InsideLegacyData)]
    public void Errors(string input, string message)
    {
        var check = Rules().Check(input, moveLegacyData: false);
        Assert.Equal(LocationStatus.Error, check.Status);
        Assert.Equal(message, check.Message);
        Assert.False(check.CanInstall);
    }

    [Fact]
    public void Removable_drive_is_rejected()
    {
        disk.Drives['F'] = new(@"F:\", false, 0, 0);
        Assert.Equal(InstallerText.NotLocalDisk, Rules().Check(@"F:\CineGloss", false).Message);
    }

    [Fact]
    public void Normalizes_input()
    {
        var check = Rules().Check("  d:/Apps/CineGloss//  ", false);
        Assert.Equal(@"D:\Apps\CineGloss", check.Path);
        Assert.Equal(LocationStatus.Ok, check.Status);
        Assert.Equal('D', check.Drive!.Letter);
    }

    [Theory]
    [InlineData(@"D:\")]
    [InlineData("D:")]
    public void Drive_root_gets_app_folder(string input)
    {
        var check = Rules().Check(input, false);
        Assert.Equal(@"D:\CineGloss", check.Path);
        Assert.Equal(LocationStatus.Info, check.Status);
        Assert.Equal(InstallerText.DriveRootAppended, check.Message);
    }

    [Fact]
    public void Non_empty_folder_gets_app_folder()
    {
        disk.NonEmpty.Add(@"D:\Apps");
        var check = Rules().Check(@"D:\Apps", false);
        Assert.Equal(@"D:\Apps\CineGloss", check.Path);
        Assert.Equal(LocationStatus.Info, check.Status);
        Assert.Equal(@"D:\Apps 不是空文件夹，已自动加上 \CineGloss。卸载时只删除这个文件夹。", check.Message);
    }

    [Fact]
    public void Non_empty_app_folder_is_an_error()
    {
        disk.NonEmpty.Add(@"D:\Apps");
        disk.NonEmpty.Add(@"D:\Apps\CineGloss");
        var check = Rules().Check(@"D:\Apps", false);
        Assert.Equal(InstallerText.FolderOccupied, check.Message);
    }

    [Fact]
    public void Existing_install_folder_is_not_treated_as_occupied()
    {
        disk.NonEmpty.Add(@"D:\CineGloss");
        var check = Rules(new ExistingInstall(@"D:\CineGloss", "1.0.0")).Check(@"D:\CineGloss", false);
        Assert.Equal(@"D:\CineGloss", check.Path);
        Assert.Equal(LocationStatus.Ok, check.Status);
    }

    [Fact]
    public void Too_long_path_is_rejected()
    {
        var check = Rules().Check(@"D:\" + new string('a', 148), false);
        Assert.Equal(InstallerText.PathTooLong, check.Message);
        Assert.True(Rules().Check(@"D:\" + new string('a', 147), false).CanInstall);
    }

    [Fact]
    public void Folder_needing_admin_is_rejected()
    {
        disk.Directories.Add(@"D:\Locked");
        disk.ReadOnly.Add(@"D:\Locked");
        Assert.Equal(InstallerText.NeedsAdmin, Rules().Check(@"D:\Locked\New\CineGloss", false).Message);
    }

    [Fact]
    public void Not_enough_space_names_both_sizes()
    {
        disk.Drives['D'] = new(@"D:\", true, 100 * Gb, Gb / 2);
        var check = Rules().Check(@"D:\CineGloss", false);
        Assert.Equal("磁盘空间不足：需要约 1 GB，可用 512 MB", check.Message);
        Assert.Equal(Gb, check.RequiredBytes);
    }

    [Fact]
    public void Moving_legacy_data_to_another_drive_needs_its_size()
    {
        var rules = Rules(legacyBytes: 2 * Gb);
        Assert.Equal(3 * Gb, rules.Check(@"D:\CineGloss", moveLegacyData: true).RequiredBytes);
        Assert.Equal(Gb, rules.Check(@"D:\CineGloss", moveLegacyData: false).RequiredBytes);
        Assert.Equal(Gb, rules.Check(@"C:\Apps\CineGloss", moveLegacyData: true).RequiredBytes);
    }

    [Fact]
    public void System_drive_is_a_warning()
    {
        var check = Rules().Check(Fallback, false);
        Assert.Equal(LocationStatus.Warning, check.Status);
        Assert.Equal("将装在 C 盘。有其他硬盘时，建议改到其他盘。", check.Message);
        Assert.True(check.CanInstall);
    }

    [Fact]
    public void Appended_note_wins_over_system_drive_warning()
    {
        Assert.Equal(InstallerText.DriveRootAppended, Rules().Check(@"C:\", false).Message);
    }
}
