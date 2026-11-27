using System.Runtime.Versioning;
using ZipLaunch.Core;

namespace ZipLaunch.Platform;

[SupportedOSPlatform("linux")]
internal sealed class LinuxDesktopInstaller
{
    private static readonly string[] ZipMimeTypes =
    [
        "application/zip",
        "application/x-zip",
        "application/x-zip-compressed",
        "multipart/x-zip"
    ];

    private readonly ConfigStore _configStore;

    public LinuxDesktopInstaller(ConfigStore configStore)
    {
        _configStore = configStore;
    }

    public static string GetDesktopFilePath()
    {
        var xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        var localShare = string.IsNullOrWhiteSpace(xdgDataHome)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share")
            : xdgDataHome;

        return Path.Combine(localShare, "applications", LinuxFileLauncher.OwnDesktopId);
    }

    public static string GetInstalledBinaryPath()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".local", "bin", "ziplaunch");
    }

    public string? QueryCurrentZipDefault()
    {
        if (ProcessHelper.FindExecutableOnPath("xdg-mime") is not { } xdgMime)
        {
            return null;
        }

        var (exitCode, stdout, _) = ProcessHelper.RunAndCapture(xdgMime, ["query", "default", "application/zip"]);
        return exitCode == 0 && !string.IsNullOrWhiteSpace(stdout) ? stdout.Trim() : null;
    }

    public int Install(string? explicitFallback, bool copyBinaryToLocalBin)
    {
        var currentProcessPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentProcessPath) || !File.Exists(currentProcessPath))
        {
            Console.Error.WriteLine("Could not determine the current executable path.");
            return 1;
        }

        var targetExecPath = ResolveTargetExecutablePath(currentProcessPath, copyBinaryToLocalBin);

        var config = _configStore.Load();
        var currentDefault = QueryCurrentZipDefault();

        string? resolvedFallback = explicitFallback;
        if (string.IsNullOrWhiteSpace(resolvedFallback))
        {
            if (!string.IsNullOrWhiteSpace(currentDefault) && !LinuxFileLauncher.IsSelfHandler(currentDefault))
            {
                resolvedFallback = currentDefault;
            }
            else
            {
                resolvedFallback = config.FallbackHandler;
            }
        }

        if (!string.IsNullOrWhiteSpace(resolvedFallback) && LinuxFileLauncher.IsSelfHandler(resolvedFallback))
        {
            Console.Error.WriteLine("Fallback handler cannot be ZipLaunch itself.");
            return 1;
        }

        _configStore.Save(config with { FallbackHandler = resolvedFallback });

        var desktopFilePath = GetDesktopFilePath();
        var desktopDir = Path.GetDirectoryName(desktopFilePath)!;
        Directory.CreateDirectory(desktopDir);
        File.WriteAllText(desktopFilePath, DesktopEntryParser.GenerateDesktopEntry(targetExecPath));

        if (ProcessHelper.FindExecutableOnPath("xdg-mime") is { } xdgMime)
        {
            var args = new List<string> { "default", LinuxFileLauncher.OwnDesktopId };
            args.AddRange(ZipMimeTypes);
            var (exitCode, _, stderr) = ProcessHelper.RunAndCapture(xdgMime, args);
            if (exitCode != 0)
            {
                Console.Error.WriteLine($"Failed to set default MIME handler via xdg-mime: {stderr}");
                return 1;
            }
        }
        else
        {
            Console.Error.WriteLine("Warning: 'xdg-mime' not found; desktop entry was created but not set as default.");
        }

        UpdateDesktopDatabase(desktopDir);

        Console.WriteLine($"Installed ZipLaunch desktop entry: {desktopFilePath}");
        Console.WriteLine($"Executable: {targetExecPath}");
        Console.WriteLine($"Default ZIP handler: {QueryCurrentZipDefault() ?? LinuxFileLauncher.OwnDesktopId}");
        Console.WriteLine($"Fallback archive manager: {resolvedFallback ?? "(auto-detect)"}");
        return 0;
    }

    public int Uninstall()
    {
        var config = _configStore.Load();
        var desktopFilePath = GetDesktopFilePath();

        if (!string.IsNullOrWhiteSpace(config.FallbackHandler)
            && config.FallbackHandler.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase)
            && !LinuxFileLauncher.IsSelfHandler(config.FallbackHandler)
            && ProcessHelper.FindExecutableOnPath("xdg-mime") is { } xdgMime)
        {
            var args = new List<string> { "default", config.FallbackHandler };
            args.AddRange(ZipMimeTypes);
            ProcessHelper.RunAndCapture(xdgMime, args);
            Console.WriteLine($"Restored default ZIP handler: {config.FallbackHandler}");
        }

        if (File.Exists(desktopFilePath))
        {
            File.Delete(desktopFilePath);
            Console.WriteLine($"Removed desktop entry: {desktopFilePath}");
        }

        var desktopDir = Path.GetDirectoryName(desktopFilePath);
        if (!string.IsNullOrWhiteSpace(desktopDir))
        {
            UpdateDesktopDatabase(desktopDir);
        }

        Console.WriteLine($"Current default ZIP handler: {QueryCurrentZipDefault() ?? "(none)"}");
        return 0;
    }

    private static string ResolveTargetExecutablePath(string currentProcessPath, bool copyBinaryToLocalBin)
    {
        if (!copyBinaryToLocalBin)
        {
            return currentProcessPath;
        }

        var installedPath = GetInstalledBinaryPath();
        if (string.Equals(Path.GetFullPath(currentProcessPath), Path.GetFullPath(installedPath), StringComparison.Ordinal))
        {
            return installedPath;
        }

        // Only copy standalone / NativeAOT binaries; framework-dependent apphosts need sibling .dll files.
        var siblingDll = Path.ChangeExtension(currentProcessPath, ".dll");
        if (File.Exists(siblingDll))
        {
            Console.WriteLine("Note: Running framework-dependent build; pointing desktop entry directly to current executable.");
            return currentProcessPath;
        }

        var binDir = Path.GetDirectoryName(installedPath)!;
        Directory.CreateDirectory(binDir);

        var tempCopy = $"{installedPath}.{Guid.NewGuid():N}.tmp";
        File.Copy(currentProcessPath, tempCopy, overwrite: true);
        File.SetUnixFileMode(
            tempCopy,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        File.Move(tempCopy, installedPath, overwrite: true);

        return installedPath;
    }

    private static void UpdateDesktopDatabase(string desktopDir)
    {
        if (ProcessHelper.FindExecutableOnPath("update-desktop-database") is { } updateDb)
        {
            ProcessHelper.RunAndCapture(updateDb, [desktopDir]);
        }
    }
}
