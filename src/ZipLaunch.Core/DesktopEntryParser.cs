using System.Text;

namespace ZipLaunch.Core;

public sealed record ParsedCommand(string Executable, IReadOnlyList<string> Arguments);

public static class DesktopEntryParser
{
    public static ParsedCommand? ParseExec(string desktopFileContent, string targetFilePath)
    {
        var inDesktopEntrySection = false;
        string? execValue = null;

        using var reader = new StringReader(desktopFileContent);
        while (reader.ReadLine() is { } rawLine)
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inDesktopEntrySection = string.Equals(line, "[Desktop Entry]", StringComparison.Ordinal);
                continue;
            }

            if (inDesktopEntrySection && line.StartsWith("Exec=", StringComparison.Ordinal))
            {
                execValue = line["Exec=".Length..].Trim();
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(execValue))
        {
            return null;
        }

        var tokens = TokenizeExec(execValue);
        if (tokens.Count == 0)
        {
            return null;
        }

        var executable = tokens[0];
        var args = new List<string>();
        var targetInserted = false;
        var targetUri = new Uri(Path.GetFullPath(targetFilePath)).AbsoluteUri;

        for (var i = 1; i < tokens.Count; i++)
        {
            var token = tokens[i];
            switch (token)
            {
                case "%f":
                case "%F":
                    args.Add(targetFilePath);
                    targetInserted = true;
                    break;
                case "%u":
                case "%U":
                    args.Add(targetUri);
                    targetInserted = true;
                    break;
                case "%i":
                case "%c":
                case "%k":
                case "%d":
                case "%D":
                case "%n":
                case "%N":
                case "%v":
                case "%m":
                    break;
                default:
                    if (token.Contains("%f", StringComparison.Ordinal) || token.Contains("%F", StringComparison.Ordinal))
                    {
                        args.Add(token.Replace("%f", targetFilePath, StringComparison.Ordinal)
                            .Replace("%F", targetFilePath, StringComparison.Ordinal));
                        targetInserted = true;
                    }
                    else if (token.Contains("%u", StringComparison.Ordinal) || token.Contains("%U", StringComparison.Ordinal))
                    {
                        args.Add(token.Replace("%u", targetUri, StringComparison.Ordinal)
                            .Replace("%U", targetUri, StringComparison.Ordinal));
                        targetInserted = true;
                    }
                    else
                    {
                        args.Add(token.Replace("%%", "%", StringComparison.Ordinal));
                    }
                    break;
            }
        }

        if (!targetInserted)
        {
            args.Add(targetFilePath);
        }

        return new ParsedCommand(executable, args);
    }

    public static string GenerateDesktopEntry(string executablePath)
    {
        var escapedExec = executablePath.Contains(' ')
            ? $"\"{executablePath.Replace("\"", "\\\"", StringComparison.Ordinal)}\""
            : executablePath;

        return $"""
            [Desktop Entry]
            Type=Application
            Name=ZipLaunch
            GenericName=Transparent ZIP Launcher
            Comment=Opens single-file ZIP archives directly with the inner file's default application
            Exec={escapedExec} %U
            Icon=package-x-generic
            Terminal=false
            StartupNotify=false
            NoDisplay=false
            Categories=Utility;Archiving;
            MimeType=application/zip;application/x-zip;application/x-zip-compressed;multipart/x-zip;
            """;
    }

    private static List<string> TokenizeExec(string exec)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        var escaping = false;
        var hasContent = false;

        foreach (var ch in exec)
        {
            if (escaping)
            {
                current.Append(ch);
                escaping = false;
                hasContent = true;
                continue;
            }

            if (ch == '\\')
            {
                escaping = true;
                hasContent = true;
                continue;
            }

            if (ch == '"')
            {
                inQuotes = !inQuotes;
                hasContent = true;
                continue;
            }

            if (!inQuotes && char.IsWhiteSpace(ch))
            {
                if (hasContent)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                    hasContent = false;
                }
                continue;
            }

            current.Append(ch);
            hasContent = true;
        }

        if (hasContent)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }
}
