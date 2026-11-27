namespace ZipLaunch.Core;

public static class ZipEntryFilter
{
    private static readonly HashSet<string> IgnoredFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".DS_Store",
        "Thumbs.db",
        "desktop.ini"
    };

    public static ZipInspectionResult Inspect(IEnumerable<(string FullName, long UncompressedLength)> entries)
    {
        ZipEntryCandidate? single = null;
        var fileCount = 0;

        foreach (var (fullName, length) in entries)
        {
            if (IsDirectoryEntry(fullName) || IsOsMetadataEntry(fullName))
            {
                continue;
            }

            var safeFileName = ExtractSafeFileName(fullName);
            if (string.IsNullOrWhiteSpace(safeFileName))
            {
                continue;
            }

            fileCount++;
            if (fileCount == 1)
            {
                single = new ZipEntryCandidate(fullName, safeFileName, length);
            }
        }

        if (fileCount == 0 || single is null)
        {
            return new ZipInspectionResult.Empty();
        }

        if (fileCount > 1)
        {
            return new ZipInspectionResult.MultipleFiles(fileCount);
        }

        if (single.SafeFileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return new ZipInspectionResult.NestedZip(single);
        }

        return new ZipInspectionResult.SingleFile(single);
    }

    public static bool IsDirectoryEntry(string fullName)
    {
        if (string.IsNullOrEmpty(fullName))
        {
            return true;
        }

        return fullName.EndsWith('/') || fullName.EndsWith('\\');
    }

    public static bool IsOsMetadataEntry(string fullName)
    {
        var normalized = fullName.Replace('\\', '/');
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return true;
        }

        foreach (var segment in segments)
        {
            if (string.Equals(segment, "__MACOSX", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        var fileName = segments[^1];
        if (IgnoredFileNames.Contains(fileName))
        {
            return true;
        }

        // AppleDouble resource fork files (e.g. ._Super Mario Bros.nes)
        if (fileName.StartsWith("._", StringComparison.Ordinal) && fileName.Length > 2)
        {
            return true;
        }

        return false;
    }

    public static string ExtractSafeFileName(string fullName)
    {
        var normalized = fullName.Replace('\\', '/');
        var lastSlash = normalized.LastIndexOf('/');
        var candidate = lastSlash >= 0 ? normalized[(lastSlash + 1)..] : normalized;

        if (string.IsNullOrWhiteSpace(candidate) || candidate is "." or "..")
        {
            return string.Empty;
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = new char[candidate.Length];
        for (var i = 0; i < candidate.Length; i++)
        {
            var c = candidate[i];
            sanitized[i] = Array.IndexOf(invalidChars, c) >= 0 || c == '\0' ? '_' : c;
        }

        var result = new string(sanitized).Trim();
        return result is "." or ".." ? string.Empty : result;
    }
}
