using System.Text.Json.Serialization;

namespace ZipLaunch.Core;

public sealed record ZipLaunchConfig
{
    public string? FallbackHandler { get; init; }
    public string? TempDirectory { get; init; }
    public int TempRetentionHours { get; init; } = 24;

    public string ResolveTempDirectory() =>
        string.IsNullOrWhiteSpace(TempDirectory)
            ? Path.Combine(Path.GetTempPath(), "ZipLaunch")
            : TempDirectory;

    public TimeSpan ResolveRetention() =>
        TempRetentionHours <= 0
            ? TimeSpan.FromHours(24)
            : TimeSpan.FromHours(TempRetentionHours);
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ZipLaunchConfig))]
public sealed partial class ZipLaunchJsonContext : JsonSerializerContext;
