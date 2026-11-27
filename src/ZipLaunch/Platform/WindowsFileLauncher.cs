using System.Diagnostics;
using System.Runtime.Versioning;
using ZipLaunch.Core;

namespace ZipLaunch.Platform;

[SupportedOSPlatform("windows")]
internal sealed class WindowsFileLauncher : IFileLauncher
{
    public LaunchResult OpenWithDefaultApp(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fullPath,
                UseShellExecute = true
            };

            using var _ = Process.Start(psi);
            return LaunchResult.Ok();
        }
        catch (Exception ex)
        {
            return LaunchResult.Fail($"Could not open '{Path.GetFileName(fullPath)}': {ex.Message}");
        }
    }

    public LaunchResult OpenWithFallback(string archivePath, string? configuredFallback)
    {
        var fullArchivePath = Path.GetFullPath(archivePath);

        if (!string.IsNullOrWhiteSpace(configuredFallback))
        {
            if (IsSelfHandler(configuredFallback))
            {
                return LaunchResult.Fail("Configured fallback points to ZipLaunch itself.");
            }

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = configuredFallback,
                    UseShellExecute = false
                };
                psi.ArgumentList.Add(fullArchivePath);
                using var _ = Process.Start(psi);
                return LaunchResult.Ok();
            }
            catch (Exception ex)
            {
                return LaunchResult.Fail($"Could not start fallback handler '{configuredFallback}': {ex.Message}");
            }
        }

        // Open archive inside Windows Explorer's built-in compressed folder view.
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                UseShellExecute = false
            };
            psi.ArgumentList.Add(fullArchivePath);
            using var _ = Process.Start(psi);
            return LaunchResult.Ok();
        }
        catch (Exception ex)
        {
            return LaunchResult.Fail($"Could not open '{Path.GetFileName(fullArchivePath)}' in Explorer: {ex.Message}");
        }
    }

    public static bool IsSelfHandler(string handler)
    {
        var fileName = Path.GetFileName(handler.Trim());
        return string.Equals(fileName, "ziplaunch.exe", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fileName, "ziplaunch", StringComparison.OrdinalIgnoreCase);
    }
}
