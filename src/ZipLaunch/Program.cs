using ZipLaunch.Core;
using ZipLaunch.Platform;

namespace ZipLaunch;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            PrintUsage();
            return 0;
        }

        var configStore = new ConfigStore();

        switch (args[0])
        {
            case "--install":
                return HandleInstall(args[1..], configStore);

            case "--uninstall":
                return HandleUninstall(configStore);

            case "--status":
                return HandleStatus(configStore);

            case "--clean":
                return HandleClean(configStore);

            case "--set-fallback":
                return HandleSetFallback(args[1..], configStore);

            default:
                return HandleOpenArchives(args, configStore);
        }
    }

    private static int HandleOpenArchives(string[] rawPaths, ConfigStore configStore)
    {
        var config = configStore.Load();
        var extractor = new ZipExtractor();

        IFileLauncher launcher;
        IUserNotifier notifier;

        if (OperatingSystem.IsLinux())
        {
            launcher = new LinuxFileLauncher();
            notifier = new LinuxUserNotifier();
        }
        else if (OperatingSystem.IsWindows())
        {
            launcher = new WindowsFileLauncher();
            notifier = new WindowsUserNotifier();
        }
        else
        {
            Console.Error.WriteLine("Unsupported operating system.");
            return 1;
        }

        var service = new ZipLaunchService(extractor, launcher, notifier);
        var exitCode = 0;

        foreach (var rawPath in rawPaths)
        {
            var outcome = service.OpenArchive(rawPath, config);
            if (outcome.Action == LaunchAction.Failed)
            {
                exitCode = 1;
            }
        }

        return exitCode;
    }

    private static int HandleInstall(string[] args, ConfigStore configStore)
    {
        string? explicitFallback = null;
        var copyBinary = true;

        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--fallback" && i + 1 < args.Length)
            {
                explicitFallback = args[++i];
            }
            else if (args[i] == "--no-copy")
            {
                copyBinary = false;
            }
        }

        if (OperatingSystem.IsLinux())
        {
            var installer = new LinuxDesktopInstaller(configStore);
            return installer.Install(explicitFallback, copyBinary);
        }

        if (OperatingSystem.IsWindows())
        {
            var installer = new WindowsDesktopInstaller(configStore);
            return installer.Install(explicitFallback);
        }

        Console.Error.WriteLine("Install is currently supported on Linux and Windows.");
        return 1;
    }

    private static int HandleUninstall(ConfigStore configStore)
    {
        if (OperatingSystem.IsLinux())
        {
            var installer = new LinuxDesktopInstaller(configStore);
            return installer.Uninstall();
        }

        if (OperatingSystem.IsWindows())
        {
            var installer = new WindowsDesktopInstaller(configStore);
            return installer.Uninstall();
        }

        Console.Error.WriteLine("Uninstall is currently supported on Linux and Windows.");
        return 1;
    }

    private static int HandleStatus(ConfigStore configStore)
    {
        var config = configStore.Load();
        var tempRoot = config.ResolveTempDirectory();
        var cachedCount = Directory.Exists(tempRoot) ? Directory.GetDirectories(tempRoot).Length : 0;

        Console.WriteLine($"Config file:          {configStore.ConfigFilePath}");
        Console.WriteLine($"Fallback handler:     {config.FallbackHandler ?? "(auto-detect)"}");
        Console.WriteLine($"Temp directory:       {tempRoot} ({cachedCount} cached item(s))");
        Console.WriteLine($"Temp retention:       {config.ResolveRetention().TotalHours:0.#} hour(s)");

        if (OperatingSystem.IsLinux())
        {
            var installer = new LinuxDesktopInstaller(configStore);
            var desktopPath = LinuxDesktopInstaller.GetDesktopFilePath();
            Console.WriteLine($"Desktop entry:        {desktopPath} ({(File.Exists(desktopPath) ? "installed" : "not installed")})");
            Console.WriteLine($"Current ZIP default:  {installer.QueryCurrentZipDefault() ?? "(unknown)"}");
        }

        return 0;
    }

    private static int HandleClean(ConfigStore configStore)
    {
        var config = configStore.Load();
        var tempRoot = config.ResolveTempDirectory();
        ZipExtractor.CleanAll(tempRoot);
        Console.WriteLine($"Cleaned temporary cache at: {tempRoot}");
        return 0;
    }

    private static int HandleSetFallback(string[] args, ConfigStore configStore)
    {
        if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]))
        {
            Console.Error.WriteLine("Usage: ziplaunch --set-fallback <handler>");
            return 1;
        }

        var handler = args[0].Trim();
        if ((OperatingSystem.IsLinux() && LinuxFileLauncher.IsSelfHandler(handler)) ||
            (OperatingSystem.IsWindows() && WindowsFileLauncher.IsSelfHandler(handler)))
        {
            Console.Error.WriteLine("Fallback handler cannot be ZipLaunch itself.");
            return 1;
        }

        var config = configStore.Load();
        configStore.Save(config with { FallbackHandler = handler });
        Console.WriteLine($"Fallback handler set to: {handler}");
        return 0;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("""
            ZipLaunch - Transparent launcher for single-file ZIP archives.

            Usage:
              ziplaunch <archive.zip> [archive2.zip ...]
              ziplaunch --install [--fallback <handler>] [--no-copy]
              ziplaunch --uninstall
              ziplaunch --status
              ziplaunch --clean
              ziplaunch --set-fallback <handler>
              ziplaunch --help
            """);
    }
}
