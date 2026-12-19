using System.Runtime.InteropServices;
using Upe.Dialogs;
#if WINDOWS && !UPE_CLI_ONLY
using Upe.Dialogs.Windows;
#elif UPE_MACOS
using Upe.Dialogs.MacOS;
#endif

internal static class Platform
{
#if WINDOWS
    internal const string Name = "windows", Backend = "windows-uia";
    internal static string Access => "per-target";
    internal static bool Supported => OperatingSystem.IsWindows();
#if UPE_CLI_ONLY
    internal static Target Resolve(int? pid, string? project) => throw new Fault(5, "UNSUPPORTED");
    internal static IDialogProvider Provider() => throw new Fault(5, "UNSUPPORTED");
#else
    internal static Target Resolve(int? pid, string? project) => EditorProcess.Resolve(pid, project);
    internal static IDialogProvider Provider() => new WindowsProvider();
#endif
    internal static string State => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Upe", "used");
    internal static bool Denied(Exception e) => e is
#if !UPE_AOT
        System.Management.ManagementException or
#endif
        System.ComponentModel.Win32Exception { NativeErrorCode: 5 };
#elif UPE_MACOS
    internal const string Name = "macos", Backend = "macos-ax";
    internal static bool Supported => OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
    internal static string Access => MacProvider.Trusted ? "granted" : "denied";
    internal static Target Resolve(int? pid, string? project) => EditorProcess.Resolve(pid, project);
    internal static MacProvider Provider() => new();
    internal static string State => Path.Combine(Path.GetTempPath(), "UnityPipelineExtension", "used");
    internal static bool Denied(Exception e) => false;
#else
    internal const string Name = "unsupported", Backend = "none";
    internal static bool Supported => false;
    internal static string Access => "unsupported";
    internal static Target Resolve(int? pid, string? project) => throw new Fault(5, "UNSUPPORTED");
    internal static IDialogProvider Provider() => throw new Fault(5, "UNSUPPORTED");
    internal static string State => throw new Fault(5, "UNSUPPORTED");
    internal static bool Denied(Exception e) => false;
#endif
}
