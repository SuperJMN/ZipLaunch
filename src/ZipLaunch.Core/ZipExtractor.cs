using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace ZipLaunch.Core;

public sealed class ZipExtractor : IZipArchiveProcessor
{
    private readonly TimeProvider _timeProvider;

    public ZipExtractor(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public ZipInspectionResult Inspect(string archivePath)
    {
        if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
        {
            return new ZipInspectionResult.FileNotFound(archivePath);
        }

        try
        {
            using var archive = ZipFile.OpenRead(archivePath);
            var entries = archive.Entries.Select(e => (e.FullName, e.Length));
            return ZipEntryFilter.Inspect(entries);
        }
        catch (InvalidDataException ex)
        {
            return new ZipInspectionResult.UnreadableArchive(ex.Message);
        }
        catch (IOException ex)
        {
            return new ZipInspectionResult.UnreadableArchive(ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            return new ZipInspectionResult.UnreadableArchive(ex.Message);
        }
    }

    public string ExtractEntry(string archivePath, ZipEntryCandidate entry, string tempRootDirectory)
    {
        var fullArchivePath = Path.GetFullPath(archivePath);
        var fileInfo = new FileInfo(fullArchivePath);
        var cacheKey = ComputeCacheKey(fullArchivePath, fileInfo.Length, fileInfo.LastWriteTimeUtc.Ticks, entry.FullName);
        var targetDirectory = Path.Combine(tempRootDirectory, cacheKey);
        Directory.CreateDirectory(targetDirectory);

        var targetPath = Path.Combine(targetDirectory, entry.SafeFileName);
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        if (File.Exists(targetPath) && new FileInfo(targetPath).Length == entry.UncompressedLength)
        {
            TryTouchDirectory(targetDirectory, nowUtc);
            return targetPath;
        }

        using var archive = ZipFile.OpenRead(fullArchivePath);
        var zipEntry = archive.GetEntry(entry.FullName)
            ?? throw new FileNotFoundException($"Entry '{entry.FullName}' not found in '{archivePath}'.");

        var partPath = Path.Combine(targetDirectory, $".{entry.SafeFileName}.{Guid.NewGuid():N}.part");
        try
        {
            using (var source = zipEntry.Open())
            using (var destination = new FileStream(partPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920))
            {
                source.CopyTo(destination);
            }

            File.Move(partPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(partPath);
            throw;
        }

        TryTouchDirectory(targetDirectory, nowUtc);
        return targetPath;
    }

    public void CleanupExpiredEntries(string tempRootDirectory, TimeSpan retention)
    {
        if (!Directory.Exists(tempRootDirectory))
        {
            return;
        }

        var cutoffUtc = _timeProvider.GetUtcNow().UtcDateTime - retention;

        IEnumerable<string> subDirectories;
        try
        {
            subDirectories = Directory.EnumerateDirectories(tempRootDirectory);
        }
        catch
        {
            return;
        }

        foreach (var dir in subDirectories)
        {
            try
            {
                var lastWriteUtc = Directory.GetLastWriteTimeUtc(dir);
                if (lastWriteUtc < cutoffUtc)
                {
                    Directory.Delete(dir, recursive: true);
                }
            }
            catch
            {
                // Ignore entries currently locked by running apps or with transient errors.
            }
        }
    }

    public static void CleanAll(string tempRootDirectory)
    {
        if (!Directory.Exists(tempRootDirectory))
        {
            return;
        }

        foreach (var dir in Directory.EnumerateDirectories(tempRootDirectory))
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch
            {
                // Ignore locked files.
            }
        }
    }

    public static string ComputeCacheKey(string fullArchivePath, long archiveLength, long lastWriteTicksUtc, string entryFullName)
    {
        var input = $"{fullArchivePath}|{archiveLength}|{lastWriteTicksUtc}|{entryFullName}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes, 0, 8).ToLowerInvariant();
    }

    private static void TryTouchDirectory(string directoryPath, DateTime utcNow)
    {
        try
        {
            Directory.SetLastWriteTimeUtc(directoryPath, utcNow);
        }
        catch
        {
            // Non-critical if timestamp cannot be updated.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore cleanup failure.
        }
    }
}
