using System.Diagnostics;
using static Upe.Dialogs.Windows.Native;
using Scope = Upe.Dialogs.Windows.AutomationClient.Scope;

namespace Upe.Dialogs.Windows;

public sealed class WindowsProvider : IDialogProvider
{
    private sealed record Found(Dialog Info, nint Window, nint Snapshot, int[] Indices);
#if UPE_ACTIONS
    private nint dispatchedWindow;
#endif

    private static Found? Read(Scope scope, nint hwnd, Target target, bool first)
    {
        var owner = GetWindow(hwnd, 4);
        bool disabled = owner != 0 && Belongs(owner, target.Pid) && !IsWindowEnabled(owner);
        var snapshot = scope.Open(hwnd, target.Pid, disabled, out var title, out var count);
        if (snapshot == 0) return null;
        var text = new List<string>();
        var buttons = new List<Button>();
        var indices = new List<int>();
        var handles = new List<int>();
        var children = new List<nint>();
        EnumChildWindows(hwnd, (child, _) => { children.Add(child); return true; }, 0);
        foreach (var child in children)
        {
            if (!Belongs(child, target.Pid)) throw new Fault(3, "STALE_TARGET");
            if (!IsWindowVisible(child)) continue;
            var cls = ClassName(child);
            if (cls.Length == 0) throw new Fault(8, "BACKEND_ERROR");
            if (cls.Equals("Static", StringComparison.OrdinalIgnoreCase)) text.Add(ReadText(child));
            if (cls.Equals("Edit", StringComparison.OrdinalIgnoreCase) ||
                cls.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase))
            {
                if ((GetWindowLongW(child, -16) & 0x820) != 0x800) return null;
                text.Add(ReadText(child));
            }
        }
        for (int i = 0; i < count; ++i)
        {
            var item = scope.Read(snapshot, i);
            if (item.Kind == 0) return null;
            var label = item.Label.ToString();
            if (item.Kind == 2) { text.Add(label); continue; }
            if (item.Id.ToString() is "Close" or "Maximize" or "Minimize" || string.IsNullOrWhiteSpace(label)) continue;
            indices.Add(i);
            handles.Add(item.Handle);
            // Native UIA reports the child's own enabled flag even if its dialog is disabled.
            var enabled = item.Enabled != 0 && (item.Handle == 0 || !IsChild(hwnd, item.Handle) || IsWindowEnabled(hwnd));
            buttons.Add(new($"b{buttons.Count}", label, enabled));
        }
        if (buttons.Count == 0 || text.All(string.IsNullOrWhiteSpace)) return null;
        var identity = hwnd + ":" + string.Join(",", handles);
        var dialog = new Dialog(identity, owner.ToString(), title,
            string.Join("\n", text.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()),
            buttons.ToArray(), first && IsWindowEnabled(hwnd));
        return new(dialog, hwnd, snapshot, indices.ToArray());
    }

    private static List<nint> Windows(int pid)
    {
        var windows = new List<nint>();
        if (!EnumWindows((hwnd, _) =>
        {
            if (Belongs(hwnd, pid) && IsWindowVisible(hwnd)) windows.Add(hwnd);
            return true;
        }, 0)) throw new Fault(4, "ACCESS_DENIED");
        return windows;
    }

    private static List<Found> Discover(Scope scope, Target target)
    {
        using var process = Process.GetProcessById(target.Pid);
        if (process.StartTime.ToUniversalTime().Ticks != target.Started) throw new Fault(3, "STALE_TARGET");
        var windows = Windows(target.Pid);
        var result = new List<Found>();
        bool covered = false, blocked = false;
        foreach (var hwnd in windows)
        {
            string cls = ClassName(hwnd);
            if (cls.Length == 0) throw new Fault(3, "STALE_TARGET");
            if (cls == "UnityContainerWndClass" && !IsWindowEnabled(hwnd) && GetWindow(hwnd, 4) == 0)
                blocked = true;
            if (cls != "#32770") continue;
            var found = Read(scope, hwnd, target, !covered && result.Count == 0);
            if (found != null) result.Add(found);
            else if (IsWindowEnabled(hwnd)) covered = true;
            if (!Belongs(hwnd, target.Pid) || !IsWindowVisible(hwnd)) throw new Fault(3, "STALE_TARGET");
        }
        if (result.Count == 0 && (covered || blocked)) throw new Fault(5, "UNSUPPORTED");
        if (process.HasExited || !windows.SequenceEqual(Windows(target.Pid))) throw new Fault(3, "STALE_TARGET");
        return result;
    }

#if DEBUG && UPE_ACTIONS
    private bool lost;
#endif

    public Dialog[] Inspect(Target target)
    {
#if DEBUG && UPE_ACTIONS
        if (lost) throw new Fault(4, "ACCESS_DENIED");
#endif
#if DEBUG
        if (Environment.GetEnvironmentVariable("UPE_READ_PROBE") == "100")
        {
            using var worker = Process.GetCurrentProcess();
            for (int i = 1; i <= 100; ++i)
            {
                using (var sample = new Scope())
                    if (Discover(sample, target).Count != 1) throw new InvalidOperationException();
                if (AutomationClient.Current.Owners != 0) throw new InvalidOperationException();
                if (i == 1 || i % 10 == 0)
                {
                    worker.Refresh();
                    Console.Error.WriteLine($"reads={i} owners=0 handles={worker.HandleCount} workingSet={worker.WorkingSet64}");
                }
            }
        }
#endif
        using var scope = new Scope();
        var found = Discover(scope, target);
#if UPE_ACTIONS
        // Hiding or disabling a dialog removes it from discovery without closing it.
        if (found.Count == 0 && dispatchedWindow != 0 && Belongs(dispatchedWindow, target.Pid))
            throw new Fault(6, "UNKNOWN_OUTCOME", null);
#endif
        return found.Select(r => r.Info).ToArray();
    }

    public void Press(ValidatedAction action)
    {
#if UPE_ACTIONS
        int entered = 0;
        try
        {
            using var scope = new Scope();
            var match = Discover(scope, action.Target).Single(d => d.Info.Topmost &&
                Controller.Fingerprint(d.Info) == Controller.Fingerprint(action.Dialog));
            int index = Array.IndexOf(match.Info.Buttons, action.Button);
            if (index < 0 || !action.Button.Enabled) throw new InvalidOperationException();
#if DEBUG
            using var process = Process.GetProcessById(action.Target.Pid);
            var probe = process.ProcessName == "UpeTestHost" ? Environment.GetEnvironmentVariable("UPE_HOST_FAULT") : null;
            if (probe == "precheck") throw new InvalidOperationException();
            if (probe == "stall") Thread.Sleep(15000);
#endif
            dispatchedWindow = match.Window;
            int hr = AutomationClient.InvokeOnce(match.Snapshot, match.Indices[index], ref entered);
            if (hr != 0 || entered == 0) throw new InvalidOperationException();
#if DEBUG
            if (probe == "exit") Environment.Exit(12);
            if (probe == "lost") lost = true;
#endif
        }
        catch (Exception) when (entered == 0) { throw new Fault(3, "PRECHECK_FAILED"); }
#else
        throw new Fault(3, "PRECHECK_FAILED");
#endif
    }
}
