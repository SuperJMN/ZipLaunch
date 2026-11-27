using System.Text.Json;

namespace ZipLaunch.Core;

public sealed class ConfigStore
{
    public string ConfigFilePath { get; }

    public ConfigStore(string? configFilePath = null)
    {
        ConfigFilePath = string.IsNullOrWhiteSpace(configFilePath)
            ? GetDefaultConfigPath()
            : configFilePath;
    }

    public static string GetDefaultConfigPath()
    {
        if (OperatingSystem.IsWindows())
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "ZipLaunch", "config.json");
        }

        var xdgConfig = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        var baseDir = string.IsNullOrWhiteSpace(xdgConfig)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config")
            : xdgConfig;

        return Path.Combine(baseDir, "ziplaunch", "config.json");
    }

    public ZipLaunchConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigFilePath))
            {
                return new ZipLaunchConfig();
            }

            var json = File.ReadAllText(ConfigFilePath);
            return JsonSerializer.Deserialize(json, ZipLaunchJsonContext.Default.ZipLaunchConfig)
                ?? new ZipLaunchConfig();
        }
        catch
        {
            return new ZipLaunchConfig();
        }
    }

    public void Save(ZipLaunchConfig config)
    {
        var dir = Path.GetDirectoryName(ConfigFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(config, ZipLaunchJsonContext.Default.ZipLaunchConfig);
        File.WriteAllText(ConfigFilePath, json);
    }
}
