using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Upe.Dialogs.MacOS;

// One scope per enumeration. Arrays own their borrowed elements until the scope
// ends; no raw AX reference escapes to the next snapshot or CLI invocation.
internal sealed class Accessibility : IAccessibility
{
    private const string AX = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
    private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    [DllImport(AX)] internal static extern byte AXIsProcessTrustedWithOptions(nint options);
    [DllImport(AX)] private static extern nint AXUIElementCreateApplication(int pid);
    [DllImport(AX)] private static extern nint AXUIElementCreateSystemWide();
    [DllImport(AX)] private static extern int AXUIElementSetMessagingTimeout(nint element, float seconds);
    [DllImport(AX)] private static extern int AXUIElementCopyAttributeValue(nint element, nint attribute, out nint value);
    [DllImport(AX)] private static extern int AXUIElementCopyActionNames(nint element, out nint names);
    [DllImport(AX)] private static extern int AXUIElementPerformAction(nint element, nint action);
    [DllImport(AX)] private static extern int AXUIElementGetPid(nint element, out int pid);
    [DllImport(AX)] private static extern nuint AXUIElementGetTypeID();
    [DllImport(AX)] private static extern nuint AXValueGetTypeID();
    [DllImport(AX)] private static extern byte AXValueGetValue(nint value, int kind, out Pair pair);
    [DllImport(CG)] private static extern nint CGWindowListCopyWindowInfo(uint options, uint relative);
    [DllImport(CG)] private static extern byte CGRectMakeWithDictionaryRepresentation(nint dictionary, out Rect rect);
    [DllImport(CF)] private static extern void CFRelease(nint value);
    [DllImport(CF)] private static extern byte CFEqual(nint a, nint b);
    [DllImport(CF)] private static extern nuint CFGetTypeID(nint value);
    [DllImport(CF)] private static extern nuint CFArrayGetTypeID();
    [DllImport(CF)] private static extern nuint CFStringGetTypeID();
    [DllImport(CF)] private static extern nuint CFBooleanGetTypeID();
    [DllImport(CF)] private static extern nuint CFNumberGetTypeID();
    [DllImport(CF)] private static extern nuint CFDictionaryGetTypeID();
    [DllImport(CF)] private static extern byte CFBooleanGetValue(nint value);
    [DllImport(CF)] private static extern byte CFNumberGetValue(nint value, int kind, out long number);
    [DllImport(CF)] private static extern nint CFDictionaryGetValue(nint dictionary, nint key);
    [DllImport(CF)] private static extern nint CFArrayGetCount(nint array);
    [DllImport(CF)] private static extern nint CFArrayGetValueAtIndex(nint array, nint index);
    [DllImport(CF)] private static extern nint CFStringCreateWithCString(nint allocator,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string value, uint encoding);
    [DllImport(CF)] private static extern nint CFStringGetLength(nint value);
    [DllImport(CF)] private static extern void CFStringGetCharacters(nint value, Range range, [Out] ushort[] buffer);

    [StructLayout(LayoutKind.Sequential)] private readonly record struct Range(nint Start, nint Length);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct Pair(double X, double Y);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct Rect(Pair Position, Pair Size);

    private sealed class Owned : SafeHandleZeroOrMinusOneIsInvalid
    {
        internal Owned(nint value) : base(true)
        {
            SetHandle(value);
            Interlocked.Increment(ref Live);
        }

        protected override bool ReleaseHandle()
        {
            CFRelease(handle);
            Interlocked.Decrement(ref Live);
            return true;
        }
    }

    internal static int Live;
    private readonly List<Owned> owned = new();
    private readonly Dictionary<string, nint> keys = new();
    private readonly List<(long Number, Rect Bounds)> windows = new();

    public void Dispose()
    {
        for (int i = owned.Count - 1; i >= 0; --i) owned[i].Dispose();
        owned.Clear();
        keys.Clear();
    }

    private nint Keep(nint value)
    {
        if (value == 0) throw new Fault(8, "BACKEND_ERROR");
        owned.Add(new Owned(value));
        return value;
    }

    internal nint Key(string name)
    {
        if (!keys.TryGetValue(name, out nint key))
            keys[name] = key = Keep(CFStringCreateWithCString(0, name, 0x08000100));
        return key;
    }

    private static void Check(int error)
    {
        if (error == 0) return;
        throw error switch
        {
            -25211 => new Fault(4, "ACCESS_DENIED"),
            -25204 => new Fault(6, "WAIT_TIMEOUT"),
            -25202 => new Fault(3, "STALE_TARGET"),
            -25205 or -25206 or -25208 or -25212 => new Fault(5, "UNSUPPORTED"),
            _ => new Fault(8, "BACKEND_ERROR")
        };
    }

    private static void Require(nint value, nuint type)
    {
        if (value == 0 || CFGetTypeID(value) != type) throw new Fault(5, "UNSUPPORTED");
    }

    public bool Equal(nint a, nint b) => a == b || a != 0 && b != 0 && CFEqual(a, b) != 0;

    public nint Attribute(nint element, string name, bool required = false)
    {
        Require(element, AXUIElementGetTypeID());
        int error = AXUIElementCopyAttributeValue(element, Key(name), out var value);
        if (!required && error is -25205 or -25212) return 0;
        Check(error);
        return Keep(value);
    }

    internal static string StringValue(nint value)
    {
        if (value == 0) return "";
        Require(value, CFStringGetTypeID());
        int count = checked((int)CFStringGetLength(value));
        if (count > 16384) throw new Fault(5, "UNSUPPORTED");
        if (count == 0) return "";
        var data = new ushort[count];
        CFStringGetCharacters(value, new Range(0, count), data);
        return new string(MemoryMarshal.Cast<ushort, char>(data));
    }

    public string Text(nint element, string key, bool required = false) =>
        StringValue(Attribute(element, key, required));

    public bool Flag(nint element, string key)
    {
        var value = Attribute(element, key);
        if (value == 0) return false;
        Require(value, CFBooleanGetTypeID());
        return CFBooleanGetValue(value) != 0;
    }

    private static nint[] ArrayValues(nint value, int limit)
    {
        if (value == 0) return [];
        Require(value, CFArrayGetTypeID());
        int count = checked((int)CFArrayGetCount(value));
        if (count > limit) throw new Fault(5, "UNSUPPORTED");
        var items = new nint[count];
        for (int i = 0; i < count; i++) items[i] = CFArrayGetValueAtIndex(value, i);
        return items;
    }

    public nint[] Elements(nint element, string key, bool required = false) =>
        ArrayValues(Attribute(element, key, required), 256);

    public void CheckPid(nint element, int expected)
    {
        Require(element, AXUIElementGetTypeID());
        Check(AXUIElementGetPid(element, out var actual));
        if (actual != expected) throw new Fault(3, "STALE_TARGET");
    }

    public bool CanPress(nint element)
    {
        int error = AXUIElementCopyActionNames(element, out var actions);
        if (error is -25206 or -25208 or -25212) return false;
        Check(error);
        return ArrayValues(Keep(actions), 32).Any(a => Equal(a, Key("AXPress")));
    }

    public void Press(nint element)
    {
        // Once AX has been entered, even a timeout can mean the click happened.
        if (AXUIElementPerformAction(element, Key("AXPress")) != 0)
            throw new Fault(6, "UNKNOWN_OUTCOME", null);
    }

    private long Number(nint dictionary, string key)
    {
        var value = CFDictionaryGetValue(dictionary, Key(key));
        Require(value, CFNumberGetTypeID());
        if (CFNumberGetValue(value, 4, out long number) == 0) throw new Fault(5, "UNSUPPORTED");
        return number;
    }

    // Limit discovery to the caller's GUI session. Only consume the PID, window
    // number and geometry, never window names, images or another app's AX tree.
    internal void ReadWindowIds(int pid)
    {
        foreach (var item in ArrayValues(Keep(CGWindowListCopyWindowInfo(0, 0)), 16384))
        {
            Require(item, CFDictionaryGetTypeID());
            if (Number(item, "kCGWindowOwnerPID") != pid) continue;
            var bounds = CFDictionaryGetValue(item, Key("kCGWindowBounds"));
            Require(bounds, CFDictionaryGetTypeID());
            if (CGRectMakeWithDictionaryRepresentation(bounds, out var rect) != 0)
                windows.Add((Number(item, "kCGWindowNumber"), rect));
        }
        if (windows.Count == 0) throw new Fault(4, "ACCESS_DENIED");
    }

    public nint Application(int pid)
    {
        if (!MacProvider.Trusted) throw new Fault(4, "ACCESS_DENIED");
        Check(AXUIElementSetMessagingTimeout(Keep(AXUIElementCreateSystemWide()), 1.2f));
        ReadWindowIds(pid);
        return Keep(AXUIElementCreateApplication(pid));
    }

    public long? WindowId(nint element)
    {
        nint origin = Attribute(element, "AXPosition"), size = Attribute(element, "AXSize");
        if (origin == 0 || size == 0) return null;
        Require(origin, AXValueGetTypeID());
        Require(size, AXValueGetTypeID());
        if (AXValueGetValue(origin, 1, out var point) == 0 || AXValueGetValue(size, 2, out var extent) == 0)
            return null;
        static bool Near(Pair a, Pair b) => Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1;
        var matches = windows.Where(w => Near(w.Bounds.Position, point) && Near(w.Bounds.Size, extent)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0].Number : null;
    }
}
