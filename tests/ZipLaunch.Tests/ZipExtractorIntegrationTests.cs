using System.IO.Compression;
using System.Text;
using ZipLaunch.Core;
using Xunit;

namespace ZipLaunch.Tests;

public sealed class ZipExtractorIntegrationTests : IDisposable
{
    private readonly string _workspace;

    public ZipExtractorIntegrationTests()
    {
        _workspace = Path.Combine(Path.GetTempPath(), $"ZipLaunchTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_workspace);
    }

    public void Dispose()
    {
        if (Directory.Exists(_workspace))
        {
            Directory.Delete(_workspace, recursive: true);
        }
    }

    [Fact]
    public void Single_file_zip_is_extracted_with_original_filename_and_exact_bytes()
    {
        var payload = "NES\x1aFAKE_ROM_BYTES_1234567890"u8.ToArray();
        var zipPath = CreateZip("Super Mario Bros.zip", ("Super Mario Bros.nes", payload));
        var tempRoot = Path.Combine(_workspace, "cache");
        var extractor = new ZipExtractor();

        var inspection = extractor.Inspect(zipPath);
        var single = Assert.IsType<ZipInspectionResult.SingleFile>(inspection);
        var extractedPath = extractor.ExtractEntry(zipPath, single.Entry, tempRoot);

        Assert.Equal("Super Mario Bros.nes", Path.GetFileName(extractedPath));
        Assert.StartsWith(tempRoot, extractedPath, StringComparison.Ordinal);
        Assert.Equal(payload, File.ReadAllBytes(extractedPath));
    }

    [Fact]
    public void Two_different_zips_with_same_inner_filename_extract_to_distinct_isolated_directories()
    {
        var zip1 = CreateZip("pack1.zip", ("game.nes", Encoding.UTF8.GetBytes("ROM_ONE")));
        var zip2 = CreateZip("pack2.zip", ("game.nes", Encoding.UTF8.GetBytes("ROM_TWO_LONGER")));
        var tempRoot = Path.Combine(_workspace, "cache");
        var extractor = new ZipExtractor();

        var entry1 = Assert.IsType<ZipInspectionResult.SingleFile>(extractor.Inspect(zip1)).Entry;
        var entry2 = Assert.IsType<ZipInspectionResult.SingleFile>(extractor.Inspect(zip2)).Entry;

        var path1 = extractor.ExtractEntry(zip1, entry1, tempRoot);
        var path2 = extractor.ExtractEntry(zip2, entry2, tempRoot);

        Assert.NotEqual(path1, path2);
        Assert.Equal("ROM_ONE", File.ReadAllText(path1));
        Assert.Equal("ROM_TWO_LONGER", File.ReadAllText(path2));
    }

    [Fact]
    public void Zip_slip_entry_is_confined_inside_temp_root()
    {
        var zipPath = CreateZip("slip.zip", ("../../../escaped.nes", Encoding.UTF8.GetBytes("SAFE")));
        var tempRoot = Path.Combine(_workspace, "cache");
        var extractor = new ZipExtractor();

        var single = Assert.IsType<ZipInspectionResult.SingleFile>(extractor.Inspect(zipPath));
        var extractedPath = extractor.ExtractEntry(zipPath, single.Entry, tempRoot);

        Assert.StartsWith(Path.GetFullPath(tempRoot), Path.GetFullPath(extractedPath), StringComparison.Ordinal);
        Assert.Equal("escaped.nes", Path.GetFileName(extractedPath));
    }

    [Fact]
    public void Cleanup_removes_expired_cache_directories_and_keeps_recent_ones()
    {
        var tempRoot = Path.Combine(_workspace, "cache");
        var oldDir = Path.Combine(tempRoot, "old_entry");
        var freshDir = Path.Combine(tempRoot, "fresh_entry");
        Directory.CreateDirectory(oldDir);
        Directory.CreateDirectory(freshDir);
        File.WriteAllText(Path.Combine(oldDir, "old.nes"), "old");
        File.WriteAllText(Path.Combine(freshDir, "fresh.nes"), "fresh");

        var now = new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);
        Directory.SetLastWriteTimeUtc(oldDir, now.AddHours(-30).UtcDateTime);
        Directory.SetLastWriteTimeUtc(freshDir, now.AddHours(-2).UtcDateTime);

        var extractor = new ZipExtractor(new FixedTimeProvider(now));
        extractor.CleanupExpiredEntries(tempRoot, TimeSpan.FromHours(24));

        Assert.False(Directory.Exists(oldDir));
        Assert.True(Directory.Exists(freshDir));
    }

    [Fact]
    public void Config_store_round_trips_configuration_on_disk()
    {
        var configPath = Path.Combine(_workspace, "config", "config.json");
        var store = new ConfigStore(configPath);
        var expected = new ZipLaunchConfig
        {
            FallbackHandler = "org.gnome.FileRoller.desktop",
            TempDirectory = "/tmp/custom-ziplaunch",
            TempRetentionHours = 48
        };

        store.Save(expected);
        var loaded = store.Load();

        Assert.Equal(expected, loaded);
    }

    private string CreateZip(string zipFileName, params (string EntryName, byte[] Content)[] entries)
    {
        var zipPath = Path.Combine(_workspace, zipFileName);
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var (entryName, content) in entries)
        {
            var entry = archive.CreateEntry(entryName);
            using var stream = entry.Open();
            stream.Write(content);
        }

        return zipPath;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
