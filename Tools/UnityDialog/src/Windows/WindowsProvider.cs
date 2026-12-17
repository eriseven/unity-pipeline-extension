using System.Diagnostics;
using System.Windows.Automation;
using static Upe.Dialogs.Windows.Native;

namespace Upe.Dialogs.Windows;

public sealed class WindowsProvider : IDialogProvider
{
    private sealed record Found(nint Handle, Dialog Info, Dictionary<string, AutomationElement> Buttons);

    private static Found? Read(nint handle, Target target, bool first)
    {
        nint owner = GetWindow(handle, 4); // GW_OWNER
        bool disabledOwner = owner != 0 && Belongs(owner, target.Pid) && !IsWindowEnabled(owner);
        if (ClassName(handle) != "#32770") return null;
        var root = AutomationElement.FromHandle(handle);
        if (root.Current.ProcessId != target.Pid) return null;
        bool modal = root.TryGetCurrentPattern(WindowPattern.Pattern, out var wp) && ((WindowPattern)wp).Current.IsModal;

        if (!disabledOwner && !modal) return null;

        var buttons = new List<Button>();
        var refs = new Dictionary<string, AutomationElement>();
        var text = new List<string>();
        bool sensitive = false;
        EnumChildWindows(handle, (child, _) =>
        {
            if (!Belongs(child, target.Pid) || !IsWindowVisible(child)) return true;
            var cls = ClassName(child);
            var style = GetWindowLongW(child, -16);

            if (cls.Equals("Static", StringComparison.OrdinalIgnoreCase))
                text.Add(ReadText(child));
            if (cls.Equals("Edit", StringComparison.OrdinalIgnoreCase) ||
                cls.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase))
            {
                if ((style & 0x820) == 0x800) text.Add(ReadText(child)); // ES_READONLY, not ES_PASSWORD
                else sensitive = true;
            }
            return true;
        }, 0);
        var condition = new OrCondition(new[] {ControlType.Button, ControlType.Edit, ControlType.Text,
            ControlType.List, ControlType.Tree, ControlType.ComboBox}.Select(c =>
                (Condition)new PropertyCondition(AutomationElement.ControlTypeProperty, c)).ToArray());
        var controls = root.FindAll(TreeScope.Descendants, condition);
        if (controls.Count > 128) return null;
        foreach (AutomationElement element in controls)
        {
            var info = element.Current;

            if (info.ProcessId != target.Pid || info.IsOffscreen) continue;
            var type = info.ControlType;
            if (info.IsPassword) { sensitive = true; break; }
            if (type == ControlType.Button)
            {
                if (info.AutomationId == "Close" || info.AutomationId == "Maximize" ||
                    info.AutomationId == "Minimize" || string.IsNullOrWhiteSpace(info.Name)) continue;
                var id = $"b{buttons.Count}";
                buttons.Add(new Button(id, info.Name, info.IsEnabled));
                refs[id] = element;
            }
            else if (type == ControlType.Edit)
            {
                if (!element.TryGetCurrentPattern(ValuePattern.Pattern, out var value) ||
                    value is not ValuePattern pattern || !pattern.Current.IsReadOnly)
                { sensitive = true; break; }
                text.Add(pattern.Current.Value);
            }
            else if (type == ControlType.Text) text.Add(info.Name);
            else { sensitive = true; break; }
        }
        // Only simple modal message boxes are actionable. Never automate pickers or credential entry.
        if (sensitive || buttons.Count == 0 || text.All(string.IsNullOrWhiteSpace)) return null;
        var identity = handle + ":" + string.Join(",", refs.Values.Select(b => b.Current.NativeWindowHandle));
        var dialog = new Dialog(identity, owner.ToString(), root.Current.Name,
            string.Join("\n", text.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()), buttons.ToArray(), first && IsWindowEnabled(handle));
        return new Found(handle, dialog, refs);
    }

    private static Found[] Discover(Target target)
    {
        using var p = Process.GetProcessById(target.Pid);
        if (p.StartTime.ToUniversalTime().Ticks != target.Started) throw new Fault(3, "STALE_TARGET");
        var handles = new List<nint>();
        if (!EnumWindows((hwnd, _) =>
        {
            if (Belongs(hwnd, target.Pid) && IsWindowVisible(hwnd)) handles.Add(hwnd);
            return true;
        }, 0)) throw new Fault(4, "ACCESS_DENIED");
        var result = new List<Found>();
        bool covered = false;
        foreach (var handle in handles)
        {
            try
            {
                var found = Read(handle, target, !covered && result.Count == 0);
                if (found != null) result.Add(found);
                else if (ClassName(handle) == "#32770" && IsWindowEnabled(handle)) covered = true;
            }
            catch (ElementNotAvailableException) { /* Closed while enumerating. */ }
        }
        if (result.Count == 0 && (covered || handles.Any(h =>
            ClassName(h) == "UnityContainerWndClass" && !IsWindowEnabled(h) && GetWindow(h, 4) == 0)))
            throw new Fault(5, "UNSUPPORTED");
        return result.ToArray();
    }

    public Dialog[] Inspect(Target target) => Discover(target).Select(r => r.Info).ToArray();

    public void Press(ValidatedAction action)
    {
        var match = Discover(action.Target).SingleOrDefault(d => d.Info.Topmost &&
            Controller.Fingerprint(d.Info) == Controller.Fingerprint(action.Dialog));
        if (match == null || !match.Buttons.TryGetValue(action.Button.ButtonId, out var element) ||
            !element.Current.IsEnabled || element.Current.Name != action.Button.Label)
            throw new Fault(3, "PRECHECK_FAILED");
        if (element.TryGetCurrentPattern(InvokePattern.Pattern, out var pattern))
        {
            ((InvokePattern)pattern).Invoke();
            return;
        }

        nint button = element.Current.NativeWindowHandle;
        if (!IsChild(match.Handle, button) || !Belongs(button, action.Target.Pid) ||
            !ClassName(button).Equals("Button", StringComparison.OrdinalIgnoreCase) || !IsWindowEnabled(button))
            throw new Fault(3, "PRECHECK_FAILED");
        if (SendMessageTimeoutW(button, 0x00F5, 0, 0, 2, 1200, out _) == 0)
            throw new TimeoutException();
    }
}
