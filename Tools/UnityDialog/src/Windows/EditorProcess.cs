using System.Diagnostics;
using System.IO;
#if !UPE_AOT
using System.Management;
#endif
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;

namespace Upe.Dialogs.Windows;

public static class EditorProcess
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CommandLineToArgvW(string command, out int count);
    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint pointer);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(nint process, uint access,
        out Microsoft.Win32.SafeHandles.SafeAccessTokenHandle token);

    private static string[] Arguments(string command)
    {
        var p = CommandLineToArgvW(command, out int count);
        if (p == 0) throw new Fault(4, "ACCESS_DENIED");
        try
        {
            return Enumerable.Range(0, count).Select(i =>
                Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, i * IntPtr.Size)) ?? "").ToArray();
        }
        finally { LocalFree(p); }
    }

    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static int? Descriptor(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(path, "Library/Pipeline/.unity-pipeline-port")));
            var root = doc.RootElement;
            if (root.TryGetProperty("projectPath", out var name) && name.GetString() is string actual &&
                Normalize(actual).Equals(path, StringComparison.OrdinalIgnoreCase) &&
                root.TryGetProperty("pid", out var id) && id.TryGetInt32(out var pid)) return pid;
        }
        catch (IOException) { }
        catch (JsonException) { }
        return null;
    }

    internal sealed record ProcessRow(int Id, int Session, string? Name, string? Path, string? Command);

    private static IEnumerable<ProcessRow> Processes(int? candidatePid)
    {
#if UPE_AOT
        return AutomationClient.Current.Processes(candidatePid ?? 0);
#else
        using var query = new ManagementObjectSearcher(
            "SELECT Name, ProcessId, ExecutablePath, CommandLine, SessionId FROM Win32_Process WHERE " +
            (candidatePid.HasValue ? $"ProcessId={candidatePid.Value}" : "Name='Unity.exe'"));
        using var results = query.Get();
        foreach (ManagementObject row in results)
        {
            using (row)
            {
                int id = Convert.ToInt32(row["ProcessId"]);
                yield return new(id, Convert.ToInt32(row["SessionId"]), row["Name"] as string,
                    row["ExecutablePath"] as string, row["CommandLine"] as string);
            }
        }
#endif
    }

    public static Target Resolve(int? pid, string? path)
    {
        if (pid is <= 0 || pid == null && string.IsNullOrWhiteSpace(path)) throw new Fault(2, "INVALID_ARGUMENT");
        var project = path == null ? null : Normalize(path);
        if (project != null && !File.Exists(Path.Combine(project, "ProjectSettings/ProjectVersion.txt")))
            throw new Fault(3, "NOT_FOUND");
        var hint = project == null ? null : Descriptor(project);
        if (pid.HasValue && hint.HasValue && pid != hint) throw new Fault(3, "STALE_TARGET");
        var candidatePid = pid ?? hint;
        using var self = Process.GetCurrentProcess();
        var candidates = new List<Target>();
        using var identity = WindowsIdentity.GetCurrent();
        foreach (var row in Processes(candidatePid))
        {
            int id = row.Id;
            bool host = false;
#if DEBUG
            host = pid.HasValue && project == null && row.Name == "UpeTestHost.exe";
#endif
            if (!host && !string.Equals(row.Name, "Unity.exe", StringComparison.OrdinalIgnoreCase)) continue;
            if (row.Session != self.SessionId) continue;
            using var process = Process.GetProcessById(id);
            if (!OpenProcessToken(process.Handle, 8, out var token))
                throw new Fault(4, "ACCESS_DENIED");
            using var handle = token;
            using var user = new WindowsIdentity(token.DangerousGetHandle());
            if (!Equals(user.User, identity.User) || string.IsNullOrEmpty(row.Command) || string.IsNullOrEmpty(row.Path))
            {
                if (pid == id || hint == id) throw new Fault(4, "ACCESS_DENIED");
                continue;
            }
            var argv = Arguments(row.Command);
            if (argv.Any(a => a.Equals("-assetImportWorker", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("-name", StringComparison.OrdinalIgnoreCase) &&
                argv.Any(v => v.StartsWith("AssetImportWorker", StringComparison.OrdinalIgnoreCase)))) continue;
            int index = Array.FindIndex(argv, a => a.Equals("-projectPath", StringComparison.OrdinalIgnoreCase));
            if (project != null && (index < 0 || index + 1 >= argv.Length ||
                !project.Equals(Normalize(argv[index + 1]), StringComparison.OrdinalIgnoreCase))) continue;
            string? executable = process.MainModule?.FileName;
            if (!string.Equals(executable, row.Path, StringComparison.OrdinalIgnoreCase) ||
                executable == null) continue;
            if (!host && (!Path.GetFileName(executable).Equals("Unity.exe", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(Path.Combine(Path.GetDirectoryName(executable)!, "Data/Managed/UnityEngine/UnityEditor.CoreModule.dll"))))
                continue;
            candidates.Add(new Target(id, process.StartTime.ToUniversalTime().Ticks));
        }
        var result = Target.Unique(candidates, pid);
        if (hint.HasValue && hint.Value != result.Pid) throw new Fault(3, "STALE_TARGET");
        return result;
    }
}
