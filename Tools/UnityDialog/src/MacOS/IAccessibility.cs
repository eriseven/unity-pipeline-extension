namespace Upe.Dialogs.MacOS;

// Element IDs are borrowed for the lifetime of one enumeration. Keeping this
// boundary small lets tests exercise the actual traversal and dispatch rules.
internal interface IAccessibility : IDisposable
{
    nint Application(int pid);
    nint Attribute(nint element, string name, bool required = false);
    nint[] Elements(nint element, string key, bool required = false);
    string Text(nint element, string key, bool required = false);
    bool Flag(nint element, string key);
    bool Equal(nint first, nint second);
    void CheckPid(nint element, int expected);
    long? WindowId(nint element);
    bool CanPress(nint element);
    void Press(nint element);
}
