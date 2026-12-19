using System.Runtime.InteropServices;
using System.Text;

namespace Upe.Dialogs.Windows;

internal static class Native
{
    internal delegate bool EnumProc(nint hwnd, nint state);
    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool EnumWindows(EnumProc proc, nint state);
    [DllImport("user32.dll")]
    internal static extern bool EnumChildWindows(nint parent, EnumProc proc, nint state);
    [DllImport("user32.dll")]
    internal static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW", ExactSpelling = true)]
    private static extern nint ReadMessage(nint hwnd, uint msg, nint wparam, [Out] StringBuilder lparam,
        uint flags, uint timeout, out nint result);

    internal static string ReadText(nint hwnd)
    {
        var buffer = new StringBuilder(8192);
        if (ReadMessage(hwnd, 13, buffer.Capacity, buffer, 2, 250, out var length) == 0 ||
            length >= buffer.Capacity - 1)
#if UPE_AOT
            throw new Fault(8, "BACKEND_ERROR");
#else
            return "";
#endif
        return buffer.ToString();
    }
    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(nint hwnd, out int pid);
    [DllImport("user32.dll")]
    internal static extern nint GetWindow(nint hwnd, uint relation);
    [DllImport("user32.dll")]
    internal static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")]
    internal static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32.dll")]
    internal static extern bool IsChild(nint parent, nint child);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint hwnd, StringBuilder text, int size);
    [DllImport("user32.dll", SetLastError = true)]
    internal static extern nint SendMessageTimeoutW(nint hwnd, uint msg, nint wparam, nint lparam,
        uint flags, uint timeout, out nint result);

    internal static bool Belongs(nint hwnd, int expected) =>
        GetWindowThreadProcessId(hwnd, out var pid) != 0 && pid == expected;

    internal static string ClassName(nint hwnd)
    {
        var text = new StringBuilder(256);
        GetClassNameW(hwnd, text, text.Capacity);
        return text.ToString();
    }
}
