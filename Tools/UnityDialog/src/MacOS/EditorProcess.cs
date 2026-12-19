using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Upe.Dialogs.MacOS;

// Never identify a target by its caption or the foreground process. AX can continue
// to answer when the Editor can no longer service the Pipeline HTTP endpoint.
public static class EditorProcess
{
    private const string SystemLibrary = "/usr/lib/libSystem.B.dylib";
    private const string Proc = "/usr/lib/libproc.dylib";

    // Darwin proc_bsdinfo for PROC_PIDTBSDINFO, arm64.
    [StructLayout(LayoutKind.Explicit, Size = 136)]
    private struct ProcessInfo
    {
        [FieldOffset(12)] internal int Pid;
        [FieldOffset(20)] internal uint User;
        [FieldOffset(28)] internal uint RealUser;
        [FieldOffset(120)] internal long Seconds;
        [FieldOffset(128)] internal long Microseconds;
    }

    [DllImport(Proc, SetLastError = true)]
    private static extern int proc_pidinfo(int pid, int flavor, ulong arg, out ProcessInfo data, int size);
    [DllImport(Proc, SetLastError = true)]
    private static extern int proc_pidpath(int pid, byte[] buffer, uint size);
    [DllImport(SystemLibrary)] private static extern uint geteuid();
    [DllImport(SystemLibrary, SetLastError = true)]
    private static extern int sysctl(int[] name, uint count, byte[] buffer, ref nuint length, nint value, nuint size);
    [DllImport(SystemLibrary, SetLastError = true)]
    private static extern nint realpath([MarshalAs(UnmanagedType.LPUTF8Str)] string path, nint buffer);
    [DllImport(SystemLibrary)] private static extern void free(nint address);

    private static Fault ProcessError() => Marshal.GetLastPInvokeError() is 1 or 13
        ? new Fault(4, "ACCESS_DENIED") : new Fault(3, "NOT_FOUND");

    private static string Canonical(string path)
    {
        var resolved = realpath(path, 0);
        if (resolved == 0) throw ProcessError();
        try { return Marshal.PtrToStringUTF8(resolved)!; }
        finally { free(resolved); }
    }

    internal static Target Current(int pid)
    {
        var size = Marshal.SizeOf<ProcessInfo>();
        if (proc_pidinfo(pid, 3, 0, out var info, size) != size) throw ProcessError();
        if (info.User != geteuid() || info.RealUser != info.User) throw new Fault(4, "ACCESS_DENIED");
        if (info.Pid != pid || info.Seconds <= 0) throw new Fault(3, "STALE_TARGET");
        return new Target(pid, checked(info.Seconds * 1000000 + info.Microseconds));
    }

    private static string[] Arguments(int pid)
    {
        byte[] limit = new byte[4];
        nuint length = 4;
        if (sysctl([1, 8], 2, limit, ref length, 0, 0) != 0) throw ProcessError(); // KERN_ARGMAX
        byte[] buffer = new byte[BitConverter.ToInt32(limit)];
        length = (nuint)buffer.Length;
        if (sysctl([1, 49, pid], 3, buffer, ref length, 0, 0) != 0) throw ProcessError(); // KERN_PROCARGS2
        int count = BitConverter.ToInt32(buffer), offset = 4, end = (int)length;
        if (count < 1 || count > end) throw new Fault(3, "STALE_TARGET");
        // Skip the executable path and padding. Read exactly argc, never environment strings.
        while (offset < end && buffer[offset] != 0) offset++;
        while (offset < end && buffer[offset] == 0) offset++;
        var args = new string[count];
        for (int i = 0; i < count; i++)
        {
            int zero = Array.IndexOf(buffer, (byte)0, offset, end - offset);
            if (zero < 0) throw new Fault(3, "STALE_TARGET");
            args[i] = Encoding.UTF8.GetString(buffer, offset, zero - offset);
            offset = zero + 1;
        }
        return args;
    }

    private static int? Descriptor(string project)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(
                Path.Combine(project, "Library/Pipeline/.unity-pipeline-port")));
            var data = doc.RootElement;
            if (data.ValueKind != JsonValueKind.Object ||
                !data.TryGetProperty("pid", out var id) || id.ValueKind != JsonValueKind.Number ||
                !id.TryGetInt32(out int pid) || pid <= 0 ||
                !data.TryGetProperty("projectPath", out var name) || name.ValueKind != JsonValueKind.String ||
                !Path.IsPathFullyQualified(name.GetString()!) || Canonical(name.GetString()!) != project)
                throw new Fault(3, "STALE_TARGET");
            return pid;
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        catch (JsonException) { throw new Fault(3, "STALE_TARGET"); }
    }

    private static Target Verify(int pid, string? project, bool explicitPid)
    {
        var target = Current(pid);
        byte[] path = new byte[4096];
        int size = proc_pidpath(pid, path, (uint)path.Length);
        if (size <= 0) throw ProcessError();
        string exe = Encoding.UTF8.GetString(path, 0, size).TrimEnd('\0');
#if DEBUG
        if (explicitPid && project == null && Path.GetFileName(exe) == "UpeTestHost")
            return target;
#endif
        if (!exe.EndsWith("/Unity.app/Contents/MacOS/Unity", StringComparison.Ordinal) ||
            !File.Exists(Path.Combine(Path.GetDirectoryName(exe)!,
                "../Resources/Scripting/Managed/UnityEngine/UnityEditor.CoreModule.dll")))
            throw new Fault(3, "NOT_FOUND");
        var args = Arguments(pid);
        if (args.Any(a => a.Equals("-assetImportWorker", StringComparison.OrdinalIgnoreCase) ||
            a.StartsWith("AssetImportWorker", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("-batchmode", StringComparison.OrdinalIgnoreCase)))
            throw new Fault(3, "NOT_FOUND");
        if (project != null)
        {
            int i = Array.FindIndex(args, a => a.Equals("-projectPath", StringComparison.OrdinalIgnoreCase));
            if (i < 0 || i + 1 >= args.Length || !Path.IsPathFullyQualified(args[i + 1]) ||
                Canonical(args[i + 1]) != project)
                throw new Fault(3, "NOT_FOUND");
        }
        if (Current(pid) != target) throw new Fault(3, "STALE_TARGET");
        return target;
    }

    public static Target Resolve(int? pid, string? path)
    {
        if (pid is <= 0 || pid == null && string.IsNullOrWhiteSpace(path) ||
            path != null && (string.IsNullOrWhiteSpace(path) || path.Contains('\0')))
            throw new Fault(2, "INVALID_ARGUMENT");
        string? project = path == null ? null : Canonical(path);
        if (project != null && !File.Exists(Path.Combine(project, "ProjectSettings/ProjectVersion.txt")))
            throw new Fault(3, "NOT_FOUND");
        int? hint = project == null ? null : Descriptor(project);
        if (pid != null && hint != null && pid != hint) throw new Fault(3, "STALE_TARGET");
        if ((pid ?? hint) is int id) return Verify(id, project, pid.HasValue);
        var candidates = new List<Target>();
        foreach (var process in Process.GetProcessesByName("Unity"))
        {
            using (process)
            {
                try { candidates.Add(Verify(process.Id, project, false)); }
                catch (Fault f) when (f.Code is "NOT_FOUND" or "ACCESS_DENIED") { }
            }
        }
        return Target.Unique(candidates, null);
    }
}
