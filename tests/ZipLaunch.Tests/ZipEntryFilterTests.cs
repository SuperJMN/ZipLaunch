using ZipLaunch.Core;
using Xunit;

namespace ZipLaunch.Tests;

public sealed class ZipEntryFilterTests
{
    [Fact]
    public void Archive_with_a_single_file_returns_that_file()
    {
        var result = ZipEntryFilter.Inspect([("Super Mario Bros.nes", 40_976)]);

        var single = Assert.IsType<ZipInspectionResult.SingleFile>(result);
        Assert.Equal("Super Mario Bros.nes", single.Entry.FullName);
        Assert.Equal("Super Mario Bros.nes", single.Entry.SafeFileName);
        Assert.Equal(40_976, single.Entry.UncompressedLength);
    }

    [Fact]
    public void Single_file_nested_inside_subfolders_is_still_recognized_as_a_single_entry()
    {
        var result = ZipEntryFilter.Inspect([
            ("roms/", 0),
            ("roms/nes/", 0),
            ("roms/nes/Super Mario Bros.nes", 40_976)
        ]);

        var single = Assert.IsType<ZipInspectionResult.SingleFile>(result);
        Assert.Equal("roms/nes/Super Mario Bros.nes", single.Entry.FullName);
        Assert.Equal("Super Mario Bros.nes", single.Entry.SafeFileName);
    }

    [Fact]
    public void Os_metadata_entries_are_ignored_when_determining_single_file()
    {
        var result = ZipEntryFilter.Inspect([
            ("Super Mario Bros.nes", 40_976),
            ("__MACOSX/", 0),
            ("__MACOSX/._Super Mario Bros.nes", 212),
            (".DS_Store", 6_148),
            ("Thumbs.db", 1_024),
            ("desktop.ini", 256)
        ]);

        var single = Assert.IsType<ZipInspectionResult.SingleFile>(result);
        Assert.Equal("Super Mario Bros.nes", single.Entry.SafeFileName);
    }

    [Fact]
    public void Empty_archive_or_directories_only_returns_empty()
    {
        var result = ZipEntryFilter.Inspect([("empty_dir/", 0), ("__MACOSX/.DS_Store", 120)]);

        Assert.IsType<ZipInspectionResult.Empty>(result);
    }

    [Fact]
    public void Archive_with_multiple_real_files_returns_multiple_files()
    {
        var result = ZipEntryFilter.Inspect([
            ("Super Mario Bros.nes", 40_976),
            ("readme.txt", 512)
        ]);

        var multiple = Assert.IsType<ZipInspectionResult.MultipleFiles>(result);
        Assert.Equal(2, multiple.FileCount);
    }

    [Fact]
    public void Single_nested_zip_entry_is_flagged_to_prevent_relaunch_loops()
    {
        var result = ZipEntryFilter.Inspect([("inner-archive.ZIP", 8_192)]);

        var nested = Assert.IsType<ZipInspectionResult.NestedZip>(result);
        Assert.Equal("inner-archive.ZIP", nested.Entry.SafeFileName);
    }

    [Fact]
    public void Path_traversal_segments_are_stripped_from_safe_file_name()
    {
        var result = ZipEntryFilter.Inspect([("../../evil/Super Mario Bros.nes", 40_976)]);

        var single = Assert.IsType<ZipInspectionResult.SingleFile>(result);
        Assert.Equal("Super Mario Bros.nes", single.Entry.SafeFileName);
    }
}
