namespace ZipLaunch.Core;

public sealed class ZipLaunchService
{
    private readonly IZipArchiveProcessor _archiveProcessor;
    private readonly IFileLauncher _fileLauncher;
    private readonly IUserNotifier _notifier;

    public ZipLaunchService(
        IZipArchiveProcessor archiveProcessor,
        IFileLauncher fileLauncher,
        IUserNotifier notifier)
    {
        _archiveProcessor = archiveProcessor;
        _fileLauncher = fileLauncher;
        _notifier = notifier;
    }

    public ZipLaunchOutcome OpenArchive(string rawInput, ZipLaunchConfig config)
    {
        var archivePath = InputPathNormalizer.Normalize(rawInput);
        if (string.IsNullOrWhiteSpace(archivePath))
        {
            var message = $"File not found: {rawInput}";
            _notifier.NotifyError("ZipLaunch", message);
            return new ZipLaunchOutcome(LaunchAction.Failed, rawInput, Message: message);
        }

        var inspection = _archiveProcessor.Inspect(archivePath);
        if (inspection is ZipInspectionResult.FileNotFound)
        {
            var message = $"File not found: {archivePath}";
            _notifier.NotifyError("ZipLaunch", message);
            return new ZipLaunchOutcome(LaunchAction.Failed, rawInput, Message: message);
        }

        var tempRoot = config.ResolveTempDirectory();
        _archiveProcessor.CleanupExpiredEntries(tempRoot, config.ResolveRetention());

        switch (inspection)
        {
            case ZipInspectionResult.SingleFile single:
                return ExtractAndOpenSingleFile(archivePath, single.Entry, tempRoot, config);

            case ZipInspectionResult.Empty:
            case ZipInspectionResult.MultipleFiles:
            case ZipInspectionResult.NestedZip:
            case ZipInspectionResult.UnreadableArchive:
                return OpenViaFallback(archivePath, config);

            default:
                return OpenViaFallback(archivePath, config);
        }
    }

    private ZipLaunchOutcome ExtractAndOpenSingleFile(
        string archivePath,
        ZipEntryCandidate entry,
        string tempRoot,
        ZipLaunchConfig config)
    {
        string extractedPath;
        try
        {
            extractedPath = _archiveProcessor.ExtractEntry(archivePath, entry, tempRoot);
        }
        catch (InvalidDataException)
        {
            // Encrypted or unsupported compression methods are better handled by the archive manager.
            return OpenViaFallback(archivePath, config);
        }
        catch (NotSupportedException)
        {
            return OpenViaFallback(archivePath, config);
        }
        catch (Exception ex)
        {
            var message = $"Could not extract '{entry.SafeFileName}': {ex.Message}";
            _notifier.NotifyError("ZipLaunch", message);
            return new ZipLaunchOutcome(LaunchAction.Failed, archivePath, Message: message);
        }

        var launchResult = _fileLauncher.OpenWithDefaultApp(extractedPath);
        if (!launchResult.Success)
        {
            var message = launchResult.ErrorMessage ?? $"Could not open '{entry.SafeFileName}'.";
            _notifier.NotifyError("ZipLaunch", message);
            return new ZipLaunchOutcome(LaunchAction.Failed, archivePath, extractedPath, message);
        }

        return new ZipLaunchOutcome(LaunchAction.ExtractedAndOpened, archivePath, extractedPath);
    }

    private ZipLaunchOutcome OpenViaFallback(string archivePath, ZipLaunchConfig config)
    {
        var result = _fileLauncher.OpenWithFallback(archivePath, config.FallbackHandler);
        if (!result.Success)
        {
            var message = result.ErrorMessage ?? $"Could not open '{Path.GetFileName(archivePath)}' with the fallback archive manager.";
            _notifier.NotifyError("ZipLaunch", message);
            return new ZipLaunchOutcome(LaunchAction.Failed, archivePath, Message: message);
        }

        return new ZipLaunchOutcome(LaunchAction.OpenedWithFallback, archivePath, archivePath);
    }
}
