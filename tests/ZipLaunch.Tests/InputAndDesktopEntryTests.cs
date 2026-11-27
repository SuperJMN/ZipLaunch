using ZipLaunch.Core;
using Xunit;

namespace ZipLaunch.Tests;

public sealed class InputAndDesktopEntryTests
{
    [Fact]
    public void File_uri_with_percent_encoded_spaces_is_normalized_to_local_path()
    {
        var normalized = InputPathNormalizer.Normalize("file:///home/jmn/ROMs/Super%20Mario%20Bros.zip");

        Assert.Equal("/home/jmn/ROMs/Super Mario Bros.zip", normalized);
    }

    [Fact]
    public void Plain_local_path_is_preserved_after_trimming()
    {
        var normalized = InputPathNormalizer.Normalize("  /home/jmn/ROMs/Super Mario Bros.zip  ");

        Assert.Equal("/home/jmn/ROMs/Super Mario Bros.zip", normalized);
    }

    [Fact]
    public void Desktop_entry_exec_replaces_uri_placeholder_and_drops_icon_codes()
    {
        const string desktopContent = """
            [Desktop Entry]
            Name=File Roller
            Exec=file-roller --force %i %c %U
            Type=Application
            """;

        var parsed = DesktopEntryParser.ParseExec(desktopContent, "/tmp/Super Mario Bros.zip");

        Assert.NotNull(parsed);
        Assert.Equal("file-roller", parsed.Executable);
        Assert.Equal(["--force", "file:///tmp/Super%20Mario%20Bros.zip"], parsed.Arguments);
    }

    [Fact]
    public void Desktop_entry_exec_appends_target_path_when_no_placeholder_is_present()
    {
        const string desktopContent = """
            [Desktop Entry]
            Exec="/opt/My Archiver/archiver" --open
            """;

        var parsed = DesktopEntryParser.ParseExec(desktopContent, "/tmp/pack.zip");

        Assert.NotNull(parsed);
        Assert.Equal("/opt/My Archiver/archiver", parsed.Executable);
        Assert.Equal(["--open", "/tmp/pack.zip"], parsed.Arguments);
    }

    [Fact]
    public void Generated_desktop_entry_registers_zip_mime_types_and_quotes_spaced_paths()
    {
        var entry = DesktopEntryParser.GenerateDesktopEntry("/home/my user/.local/bin/ziplaunch");

        Assert.Contains("Exec=\"/home/my user/.local/bin/ziplaunch\" %U", entry);
        Assert.Contains("MimeType=application/zip;application/x-zip;application/x-zip-compressed;multipart/x-zip;", entry);
        Assert.Contains("NoDisplay=false", entry);
    }
}
