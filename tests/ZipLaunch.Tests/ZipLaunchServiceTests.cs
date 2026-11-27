using ZipLaunch.Core;
using Xunit;

namespace ZipLaunch.Tests;

public sealed class ZipLaunchServiceTests
{
    [Fact]
    public void Single_file_archive_is_extracted_and_opened_with_its_default_app()
    {
        var processor = new FakeZipArchiveProcessor(
            new ZipInspectionResult.SingleFile(new ZipEntryCandidate("Super Mario Bros.nes", "Super Mario Bros.nes", 40_976)),
            extractedPath: "/tmp/ZipLaunch/abc123/Super Mario Bros.nes");
        var launcher = new RecordingFileLauncher();
        var notifier = new RecordingNotifier();
        var service = new ZipLaunchService(processor, launcher, notifier);
        var config = new ZipLaunchConfig { FallbackHandler = "org.gnome.FileRoller.desktop", TempDirectory = "/tmp/ZipLaunch" };

        var outcome = service.OpenArchive("file:///roms/Super%20Mario%20Bros.zip", config);

        Assert.Equal(LaunchAction.ExtractedAndOpened, outcome.Action);
        Assert.Equal("/tmp/ZipLaunch/abc123/Super Mario Bros.nes", outcome.TargetPath);
        Assert.Equal(["/tmp/ZipLaunch/abc123/Super Mario Bros.nes"], launcher.DefaultOpenedPaths);
        Assert.Empty(launcher.FallbackCalls);
        Assert.Empty(notifier.Errors);
    }

    [Fact]
    public void Multi_file_archive_is_delegated_to_configured_fallback_handler()
    {
        var processor = new FakeZipArchiveProcessor(new ZipInspectionResult.MultipleFiles(3));
        var launcher = new RecordingFileLauncher();
        var notifier = new RecordingNotifier();
        var service = new ZipLaunchService(processor, launcher, notifier);
        var config = new ZipLaunchConfig { FallbackHandler = "org.gnome.FileRoller.desktop", TempDirectory = "/tmp/ZipLaunch" };

        var outcome = service.OpenArchive("/roms/bundle.zip", config);

        Assert.Equal(LaunchAction.OpenedWithFallback, outcome.Action);
        Assert.Empty(launcher.DefaultOpenedPaths);
        Assert.Equal([("/roms/bundle.zip", "org.gnome.FileRoller.desktop")], launcher.FallbackCalls);
        Assert.Empty(notifier.Errors);
    }

    [Fact]
    public void Empty_archive_is_delegated_to_fallback_handler()
    {
        var processor = new FakeZipArchiveProcessor(new ZipInspectionResult.Empty());
        var launcher = new RecordingFileLauncher();
        var notifier = new RecordingNotifier();
        var service = new ZipLaunchService(processor, launcher, notifier);

        var outcome = service.OpenArchive("/roms/empty.zip", new ZipLaunchConfig { FallbackHandler = "ark.desktop" });

        Assert.Equal(LaunchAction.OpenedWithFallback, outcome.Action);
        Assert.Equal([("/roms/empty.zip", "ark.desktop")], launcher.FallbackCalls);
    }

    [Fact]
    public void Nested_zip_archive_is_delegated_to_fallback_to_avoid_relaunch_loops()
    {
        var processor = new FakeZipArchiveProcessor(
            new ZipInspectionResult.NestedZip(new ZipEntryCandidate("inner.zip", "inner.zip", 100)));
        var launcher = new RecordingFileLauncher();
        var notifier = new RecordingNotifier();
        var service = new ZipLaunchService(processor, launcher, notifier);

        var outcome = service.OpenArchive("/roms/outer.zip", new ZipLaunchConfig { FallbackHandler = "org.gnome.FileRoller.desktop" });

        Assert.Equal(LaunchAction.OpenedWithFallback, outcome.Action);
        Assert.Empty(launcher.DefaultOpenedPaths);
        Assert.Single(launcher.FallbackCalls);
    }

    [Fact]
    public void Encrypted_or_unsupported_single_entry_falls_back_to_archive_manager()
    {
        var processor = new FakeZipArchiveProcessor(
            new ZipInspectionResult.SingleFile(new ZipEntryCandidate("secret.nes", "secret.nes", 100)),
            extractException: new InvalidDataException("Encrypted entry"));
        var launcher = new RecordingFileLauncher();
        var notifier = new RecordingNotifier();
        var service = new ZipLaunchService(processor, launcher, notifier);

        var outcome = service.OpenArchive("/roms/secret.zip", new ZipLaunchConfig { FallbackHandler = "org.gnome.FileRoller.desktop" });

        Assert.Equal(LaunchAction.OpenedWithFallback, outcome.Action);
        Assert.Single(launcher.FallbackCalls);
        Assert.Empty(notifier.Errors);
    }

    [Fact]
    public void Missing_file_notifies_the_user_and_returns_failure()
    {
        var processor = new FakeZipArchiveProcessor(new ZipInspectionResult.FileNotFound("/roms/missing.zip"));
        var launcher = new RecordingFileLauncher();
        var notifier = new RecordingNotifier();
        var service = new ZipLaunchService(processor, launcher, notifier);

        var outcome = service.OpenArchive("/roms/missing.zip", new ZipLaunchConfig());

        Assert.Equal(LaunchAction.Failed, outcome.Action);
        Assert.Empty(launcher.DefaultOpenedPaths);
        Assert.Empty(launcher.FallbackCalls);
        Assert.Single(notifier.Errors);
    }

    [Fact]
    public void Failed_default_launch_notifies_the_user()
    {
        var processor = new FakeZipArchiveProcessor(
            new ZipInspectionResult.SingleFile(new ZipEntryCandidate("game.nes", "game.nes", 100)),
            extractedPath: "/tmp/ZipLaunch/abc/game.nes");
        var launcher = new RecordingFileLauncher { DefaultResult = LaunchResult.Fail("No app associated") };
        var notifier = new RecordingNotifier();
        var service = new ZipLaunchService(processor, launcher, notifier);

        var outcome = service.OpenArchive("/roms/game.zip", new ZipLaunchConfig());

        Assert.Equal(LaunchAction.Failed, outcome.Action);
        Assert.Single(notifier.Errors);
        Assert.Contains("No app associated", notifier.Errors[0].Message);
    }

    private sealed class FakeZipArchiveProcessor : IZipArchiveProcessor
    {
        private readonly ZipInspectionResult _inspectionResult;
        private readonly string _extractedPath;
        private readonly Exception? _extractException;

        public FakeZipArchiveProcessor(
            ZipInspectionResult inspectionResult,
            string extractedPath = "",
            Exception? extractException = null)
        {
            _inspectionResult = inspectionResult;
            _extractedPath = extractedPath;
            _extractException = extractException;
        }

        public ZipInspectionResult Inspect(string archivePath) => _inspectionResult;

        public string ExtractEntry(string archivePath, ZipEntryCandidate entry, string tempRootDirectory)
        {
            if (_extractException is not null)
            {
                throw _extractException;
            }

            return _extractedPath;
        }

        public void CleanupExpiredEntries(string tempRootDirectory, TimeSpan retention) { }
    }

    private sealed class RecordingFileLauncher : IFileLauncher
    {
        public List<string> DefaultOpenedPaths { get; } = [];
        public List<(string ArchivePath, string? Fallback)> FallbackCalls { get; } = [];
        public LaunchResult DefaultResult { get; init; } = LaunchResult.Ok();
        public LaunchResult FallbackResult { get; init; } = LaunchResult.Ok();

        public LaunchResult OpenWithDefaultApp(string filePath)
        {
            DefaultOpenedPaths.Add(filePath);
            return DefaultResult;
        }

        public LaunchResult OpenWithFallback(string archivePath, string? configuredFallback)
        {
            FallbackCalls.Add((archivePath, configuredFallback));
            return FallbackResult;
        }
    }

    private sealed class RecordingNotifier : IUserNotifier
    {
        public List<(string Title, string Message)> Errors { get; } = [];

        public void NotifyError(string title, string message) => Errors.Add((title, message));
    }
}
