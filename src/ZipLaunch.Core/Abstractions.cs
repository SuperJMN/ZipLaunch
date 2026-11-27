namespace ZipLaunch.Core;

public interface IZipArchiveProcessor
{
    ZipInspectionResult Inspect(string archivePath);
    string ExtractEntry(string archivePath, ZipEntryCandidate entry, string tempRootDirectory);
    void CleanupExpiredEntries(string tempRootDirectory, TimeSpan retention);
}

public interface IFileLauncher
{
    LaunchResult OpenWithDefaultApp(string filePath);
    LaunchResult OpenWithFallback(string archivePath, string? configuredFallback);
}

public interface IUserNotifier
{
    void NotifyError(string title, string message);
}

public sealed record LaunchResult(bool Success, string? ErrorMessage = null)
{
    public static LaunchResult Ok() => new(true);
    public static LaunchResult Fail(string errorMessage) => new(false, errorMessage);
}

public enum LaunchAction
{
    ExtractedAndOpened,
    OpenedWithFallback,
    Failed
}

public sealed record ZipLaunchOutcome(
    LaunchAction Action,
    string SourcePath,
    string? TargetPath = null,
    string? Message = null);
