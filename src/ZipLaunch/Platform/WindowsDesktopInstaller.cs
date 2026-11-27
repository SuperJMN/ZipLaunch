using System.Runtime.Versioning;
using ZipLaunch.Core;

namespace ZipLaunch.Platform;

[SupportedOSPlatform("windows")]
internal sealed class WindowsDesktopInstaller
{
    private const string ProgId = "ZipLaunch.ZipArchive";
    private readonly ConfigStore _configStore;

    public WindowsDesktopInstaller(ConfigStore configStore)
    {
        _configStore = configStore;
    }

    public int Install(string? explicitFallback)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            Console.Error.WriteLine("Could not determine the current executable path.");
            return 1;
        }

        var config = _configStore.Load();
        if (!string.IsNullOrWhiteSpace(explicitFallback))
        {
            if (WindowsFileLauncher.IsSelfHandler(explicitFallback))
            {
                Console.Error.WriteLine("Fallback handler cannot be ZipLaunch itself.");
                return 1;
            }

            _configStore.Save(config with { FallbackHandler = explicitFallback });
        }

        var commands = new[]
        {
            new[] { "add", $@"HKCU\Software\Classes\{ProgId}", "/ve", "/d", "ZIP Archive (ZipLaunch)", "/f" },
            new[] { "add", $@"HKCU\Software\Classes\{ProgId}\shell\open\command", "/ve", "/d", $"\"{exePath}\" \"%1\"", "/f" },
            new[] { "add", @"HKCU\Software\Classes\.zip\OpenWithProgids", "/v", ProgId, "/t", "REG_NONE", "/f" },
            new[] { "add", @"HKCU\Software\Classes\.zip", "/ve", "/d", ProgId, "/f" }
        };

        foreach (var args in commands)
        {
            var (exitCode, _, stderr) = ProcessHelper.RunAndCapture("reg.exe", args);
            if (exitCode != 0)
            {
                Console.Error.WriteLine($"Registry update failed: {stderr}");
                return 1;
            }
        }

        Console.WriteLine($"Registered ZipLaunch for .zip files using: {exePath}");
        Console.WriteLine("Note: On Windows 10/11, if Explorer keeps another app as default, choose ZipLaunch once from 'Open with -> Always'.");
        return 0;
    }

    public int Uninstall()
    {
        ProcessHelper.RunAndCapture("reg.exe", ["delete", $@"HKCU\Software\Classes\{ProgId}", "/f"]);
        ProcessHelper.RunAndCapture("reg.exe", ["delete", @"HKCU\Software\Classes\.zip\OpenWithProgids", "/v", ProgId, "/f"]);
        ProcessHelper.RunAndCapture("reg.exe", ["add", @"HKCU\Software\Classes\.zip", "/ve", "/d", "CompressedFolder", "/f"]);
        Console.WriteLine("Uninstalled ZipLaunch user registration for .zip files.");
        return 0;
    }
}
