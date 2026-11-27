using System.Diagnostics;

namespace ZipLaunch.Platform;

internal static class ProcessHelper
{
    public static string? FindExecutableOnPath(string commandName)
    {
        if (Path.IsPathRooted(commandName))
        {
            return File.Exists(commandName) ? commandName : null;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv))
        {
            return null;
        }

        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var fullPath = Path.Combine(dir, commandName);
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        return null;
    }

    public static (int ExitCode, string StdOut, string StdErr) RunAndCapture(
        string fileName,
        IEnumerable<string> arguments,
        int timeoutMs = 5000)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = Process.Start(psi);
        if (process is null)
        {
            return (-1, string.Empty, $"Failed to start '{fileName}'.");
        }

        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(timeoutMs))
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return (-1, stdout, $"Process '{fileName}' timed out.");
        }

        return (process.ExitCode, stdout.Trim(), stderr.Trim());
    }

    public static (bool Started, int? ImmediateExitCode) StartDetached(
        string fileName,
        IEnumerable<string> arguments,
        int quickCheckMs = 150)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        var process = Process.Start(psi);
        if (process is null)
        {
            return (false, null);
        }

        try
        {
            if (quickCheckMs > 0 && process.WaitForExit(quickCheckMs))
            {
                return (true, process.ExitCode);
            }

            return (true, null);
        }
        finally
        {
            process.Dispose();
        }
    }
}
