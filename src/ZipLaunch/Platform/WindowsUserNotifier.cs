using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ZipLaunch.Core;

namespace ZipLaunch.Platform;

[SupportedOSPlatform("windows")]
internal sealed partial class WindowsUserNotifier : IUserNotifier
{
    private const uint MbOk = 0x00000000;
    private const uint MbIconError = 0x00000010;

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint hWnd, string text, string caption, uint type);

    public void NotifyError(string title, string message)
    {
        Console.Error.WriteLine($"{title}: {message}");
        try
        {
            MessageBox(0, message, title, MbOk | MbIconError);
        }
        catch
        {
            // Ignore GUI errors in headless environments.
        }
    }
}
