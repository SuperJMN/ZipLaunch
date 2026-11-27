using System.Runtime.Versioning;
using ZipLaunch.Core;

namespace ZipLaunch.Platform;

[SupportedOSPlatform("linux")]
internal sealed class LinuxFileLauncher : IFileLauncher
{
    public const string OwnDesktopId = "ziplaunch.desktop";

    private static readonly string[] KnownArchiveDesktopIds =
    [
        "org.gnome.FileRoller.desktop",
        "org.kde.ark.desktop",
        "engrampa.desktop",
        "xarchiver.desktop",
        "peazip.desktop",
        "lxqt-archiver.desktop"
    ];

    private static readonly string[] KnownArchiveCommands =
    [
        "file-roller",
        "ark",
        "engrampa",
        "xarchiver",
        "peazip",
        "lxqt-archiver"
    ];

    public LaunchResult OpenWithDefaultApp(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);

        if (ProcessHelper.FindExecutableOnPath("xdg-open") is { } xdgOpen)
        {
            var (started, exitCode) = ProcessHelper.StartDetached(xdgOpen, [fullPath]);
            if (started && exitCode is null or 0)
            {
                return LaunchResult.Ok();
            }
        }

        if (ProcessHelper.FindExecutableOnPath("gio") is { } gio)
        {
            var (started, exitCode) = ProcessHelper.StartDetached(gio, ["open", fullPath]);
            if (started && exitCode is null or 0)
            {
                return LaunchResult.Ok();
            }
        }

        return LaunchResult.Fail($"Could not open '{Path.GetFileName(fullPath)}' with the default application.");
    }

    public LaunchResult OpenWithFallback(string archivePath, string? configuredFallback)
    {
        var fullArchivePath = Path.GetFullPath(archivePath);

        if (!string.IsNullOrWhiteSpace(configuredFallback))
        {
            if (IsSelfHandler(configuredFallback))
            {
                return LaunchResult.Fail("Configured fallback points to ZipLaunch itself. Change it with 'ziplaunch --set-fallback <handler>'.");
            }

            if (TryLaunchHandler(configuredFallback, fullArchivePath))
            {
                return LaunchResult.Ok();
            }
        }

        foreach (var desktopId in KnownArchiveDesktopIds)
        {
            if (TryLaunchDesktopId(desktopId, fullArchivePath))
            {
                return LaunchResult.Ok();
            }
        }

        foreach (var command in KnownArchiveCommands)
        {
            if (ProcessHelper.FindExecutableOnPath(command) is { } exePath)
            {
                var (started, exitCode) = ProcessHelper.StartDetached(exePath, [fullArchivePath]);
                if (started && exitCode is null or 0)
                {
                    return LaunchResult.Ok();
                }
            }
        }

        return LaunchResult.Fail("No fallback archive manager was found. Configure one with 'ziplaunch --set-fallback <handler>'.");
    }

    public static bool IsSelfHandler(string handler)
    {
        var trimmed = handler.Trim();
        var fileName = Path.GetFileName(trimmed);
        return string.Equals(fileName, OwnDesktopId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(fileName, "ziplaunch", StringComparison.OrdinalIgnoreCase);
    }

    public static string? FindDesktopFile(string desktopIdOrPath)
    {
        if (Path.IsPathRooted(desktopIdOrPath))
        {
            return File.Exists(desktopIdOrPath) ? desktopIdOrPath : null;
        }

        var desktopId = desktopIdOrPath.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase)
            ? desktopIdOrPath
            : $"{desktopIdOrPath}.desktop";

        foreach (var dir in GetDesktopApplicationDirectories())
        {
            var candidate = Path.Combine(dir, desktopId);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool TryLaunchHandler(string handler, string archivePath)
    {
        if (handler.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase))
        {
            return TryLaunchDesktopId(handler, archivePath);
        }

        var exePath = ProcessHelper.FindExecutableOnPath(handler);
        if (exePath is null)
        {
            return false;
        }

        var (started, exitCode) = ProcessHelper.StartDetached(exePath, [archivePath]);
        return started && exitCode is null or 0;
    }

    private static bool TryLaunchDesktopId(string desktopIdOrPath, string archivePath)
    {
        var desktopFilePath = FindDesktopFile(desktopIdOrPath);
        if (desktopFilePath is null)
        {
            return false;
        }

        if (ProcessHelper.FindExecutableOnPath("gio") is { } gio)
        {
            var (started, exitCode) = ProcessHelper.StartDetached(gio, ["launch", desktopFilePath, archivePath]);
            if (started && exitCode is null or 0)
            {
                return true;
            }
        }

        var desktopId = Path.GetFileName(desktopFilePath);
        if (ProcessHelper.FindExecutableOnPath("gtk-launch") is { } gtkLaunch)
        {
            var (started, exitCode) = ProcessHelper.StartDetached(gtkLaunch, [desktopId, archivePath]);
            if (started && exitCode is null or 0)
            {
                return true;
            }
        }

        try
        {
            var content = File.ReadAllText(desktopFilePath);
            var parsed = DesktopEntryParser.ParseExec(content, archivePath);
            if (parsed is not null && !IsSelfHandler(parsed.Executable))
            {
                var exePath = ProcessHelper.FindExecutableOnPath(parsed.Executable);
                if (exePath is not null)
                {
                    var (started, exitCode) = ProcessHelper.StartDetached(exePath, parsed.Arguments);
                    if (started && exitCode is null or 0)
                    {
                        return true;
                    }
                }
            }
        }
        catch
        {
            // Fall through to caller.
        }

        return false;
    }

    private static IEnumerable<string> GetDesktopApplicationDirectories()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        var localShare = string.IsNullOrWhiteSpace(xdgDataHome)
            ? Path.Combine(home, ".local", "share")
            : xdgDataHome;

        yield return Path.Combine(localShare, "applications");
        yield return Path.Combine(home, ".local", "share", "flatpak", "exports", "share", "applications");

        var xdgDataDirs = Environment.GetEnvironmentVariable("XDG_DATA_DIRS");
        if (!string.IsNullOrWhiteSpace(xdgDataDirs))
        {
            foreach (var dir in xdgDataDirs.Split(':', StringSplitOptions.RemoveEmptyEntries))
            {
                yield return Path.Combine(dir, "applications");
            }
        }

        yield return "/usr/local/share/applications";
        yield return "/usr/share/applications";
        yield return "/var/lib/flatpak/exports/share/applications";
    }
}
