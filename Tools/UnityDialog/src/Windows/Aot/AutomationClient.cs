using System.Runtime.InteropServices;

namespace Upe.Dialogs.Windows;

// One synchronous worker, one MTA. No borrowed pointer survives its owning scope.
public sealed partial class AutomationClient : IDisposable
{
    private const string Library = "UpeWinNative";
    [ThreadStatic] private static AutomationClient? current;
    internal static AutomationClient Current => current ?? throw new InvalidOperationException();
    private readonly nint client;

    [StructLayout(LayoutKind.Sequential)]
    internal struct Text
    {
        internal nint Pointer;
        internal int Length;
        public override readonly string ToString() =>
            Length == 0 ? "" : Marshal.PtrToStringUni(Pointer, Length) ?? throw new Fault(8, "BACKEND_ERROR");
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Row
    {
        internal int Size, Pid, Session;
        internal Text Name, Path, Command;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Control
    {
        internal int Size, Kind, Enabled, Handle;
        internal Text Label, Id;
    }

    [LibraryImport(Library)] private static partial int StartClient(out nint client);
    [LibraryImport(Library)] private static partial void StopClient(nint client);
    [LibraryImport(Library)] private static partial int LiveOwners(nint client);
    [LibraryImport(Library)] private static partial int QueryProcesses(nint client, int pid, out nint query, out int count);
    [LibraryImport(Library)] private static partial int ReadProcess(nint query, int index, ref Row row);
    [LibraryImport(Library)] private static partial void ReleaseProcesses(nint client, nint query);
    [LibraryImport(Library)] private static partial int OpenDialog(nint client, nint hwnd, int pid,
        int disabledOwner, out nint snapshot, out Text title, out int count);
    [LibraryImport(Library)] private static partial int ReadControl(nint snapshot, int index, ref Control control);
    [LibraryImport(Library)] private static partial void ReleaseSnapshot(nint client, nint snapshot);

#if UPE_ACTIONS
    [LibraryImport(Library)] internal static partial int InvokeOnce(nint snapshot, int index, ref int entered);
#endif

    private static void Check(int hr)
    {
        if (hr == 0) return;
        throw (uint)hr switch
        {
            0x80070005 or 0x80041003 => new Fault(4, "ACCESS_DENIED"),
            0x80040201 or 0x80070578 => new Fault(3, "STALE_TARGET"),
            0x80070032 => new Fault(5, "UNSUPPORTED"),
            0x800705B4 => new Fault(6, "WAIT_TIMEOUT"),
            _ => new Fault(8, "BACKEND_ERROR")
        };
    }

    public AutomationClient()
    {
        if (current != null || Marshal.SizeOf<Row>() != 64 || Marshal.SizeOf<Control>() != 48)
            throw new InvalidOperationException();
        Check(StartClient(out client));
        current = this;
    }

#if DEBUG
    internal int Owners => LiveOwners(client);
#endif

    public void Dispose()
    {
        if (current != this) throw new InvalidOperationException();
        current = null;
        StopClient(client);
    }

    internal List<EditorProcess.ProcessRow> Processes(int pid)
    {
        Check(QueryProcesses(client, pid, out var query, out var count));
        try
        {
            var results = new List<EditorProcess.ProcessRow>();
            for (int i = 0; i < count; ++i)
            {
                var row = new Row { Size = Marshal.SizeOf<Row>() };
                Check(ReadProcess(query, i, ref row));
                results.Add(new(row.Pid, row.Session, row.Name.ToString(), row.Path.ToString(), row.Command.ToString()));
            }
            return results;
        }
        finally { ReleaseProcesses(client, query); }
    }

    internal sealed class Scope : IDisposable
    {
        private readonly List<nint> snapshots = [];
        internal nint Open(nint hwnd, int pid, bool disabledOwner, out string name, out int count)
        {
            Check(OpenDialog(Current.client, hwnd, pid, disabledOwner ? 1 : 0, out var snapshot, out var title, out count));
            if (snapshot != 0) snapshots.Add(snapshot);
            name = snapshot == 0 ? "" : title.ToString();
            return snapshot;
        }
        internal Control Read(nint snapshot, int index)
        {
            var item = new Control { Size = Marshal.SizeOf<Control>() };
            Check(ReadControl(snapshot, index, ref item));
            return item;
        }
        public void Dispose()
        {
            foreach (var snapshot in snapshots) ReleaseSnapshot(Current.client, snapshot);
            snapshots.Clear();
        }
    }
}
