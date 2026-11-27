using System.Runtime.Versioning;
using ZipLaunch.Core;

namespace ZipLaunch.Platform;

[SupportedOSPlatform("linux")]
internal sealed class LinuxUserNotifier : IUserNotifier
{
    public void NotifyError(string title, string message)
    {
        Console.Error.WriteLine($"{title}: {message}");
        TryWriteLog(title, message);

        if (ProcessHelper.FindExecutableOnPath("notify-send") is { } notifySend)
        {
            try
            {
                ProcessHelper.StartDetached(notifySend, ["-a", "ZipLaunch", "-i", "dialog-error", "--", title, message], quickCheckMs: 50);
                return;
            }
            catch
            {
                // Try DBus fallback below.
            }
        }

        if (ProcessHelper.FindExecutableOnPath("gdbus") is { } gdbus)
        {
            try
            {
                ProcessHelper.StartDetached(
                    gdbus,
                    [
                        "call",
                        "--session",
                        "--dest", "org.freedesktop.Notifications",
                        "--object-path", "/org/freedesktop/Notifications",
                        "--method", "org.freedesktop.Notifications.Notify",
                        "ZipLaunch",
                        "0",
                        "dialog-error",
                        title,
                        message,
                        "[]",
                        "{}",
                        "5000"
                    ],
                    quickCheckMs: 50);
            }
            catch
            {
                // Already logged to stderr and log file.
            }
        }
    }

    private static void TryWriteLog(string title, string message)
    {
        try
        {
            var xdgCache = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            var cacheDir = string.IsNullOrWhiteSpace(xdgCache)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache")
                : xdgCache;

            var logDir = Path.Combine(cacheDir, "ziplaunch");
            Directory.CreateDirectory(logDir);
            var logPath = Path.Combine(logDir, "ziplaunch.log");
            File.AppendAllText(logPath, $"[{DateTimeOffset.UtcNow:O}] {title}: {message}{Environment.NewLine}");
        }
        catch
        {
            // Ignore logging errors.
        }
    }
}
