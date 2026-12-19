namespace Upe.Dialogs.MacOS;

public sealed class MacProvider : IDialogProvider
{
    public static bool Trusted => Accessibility.AXIsProcessTrustedWithOptions(0) != 0;
    public bool HasUnresolvedIdentity { get; private set; }
    private readonly Func<IAccessibility> create;
    private readonly Func<int, Target> current;
    private readonly Func<bool> trusted;

    public MacProvider() : this(() => new Accessibility(), EditorProcess.Current, () => Trusted) { }

    internal MacProvider(Func<IAccessibility> create, Func<int, Target> current, Func<bool> trusted)
    {
        this.create = create;
        this.current = current;
        this.trusted = trusted;
    }

    private sealed record Found(Dialog Dialog, nint[] Buttons, bool Identified);
    private sealed record Candidate(nint Element, nint Owner, bool Sheet);

    private static Fault Unsupported() => new(5, "UNSUPPORTED");

    // Unity floating EditorWindows also use AXDialog. Ignore only an explicitly
    // non-modal title bar with no content apart from its title and window controls.
    private static bool OnlyTitleBar(IAccessibility ax, nint window, nint[] children)
    {
        if (ax.Attribute(window, "AXModal") == 0) return false;
        string title = ax.Text(window, "AXTitle");
        if (string.IsNullOrWhiteSpace(title)) return false;
        bool close = false, caption = false;
        foreach (var child in children)
        {
            if (ax.Text(child, "AXRole", true) == "AXStaticText" && !caption &&
                ax.Text(child, "AXValue") == title) { caption = true; continue; }
            if (ax.Text(child, "AXRole", true) != "AXButton") return false;
            switch (ax.Text(child, "AXSubrole"))
            {
                case "AXCloseButton": close = true; break;
                case "AXMinimizeButton": case "AXZoomButton": case "AXFullScreenButton": break;
                default: return false;
            }
        }
        return close && caption;
    }

    private static Candidate[] Candidates(IAccessibility ax, nint app, int pid)
    {
        var windows = ax.Elements(app, "AXWindows", true);
        if (windows.Length == 0) throw Unsupported();
        var candidates = new List<Candidate>();
        foreach (var window in windows)
        {
            ax.CheckPid(window, pid);
            string role = ax.Text(window, "AXRole", true);
            if (role == "AXSheet")
            {
                var parent = ax.Attribute(window, "AXParent", true);
                ax.CheckPid(parent, pid);
                candidates.Add(new(window, parent, true));
                continue;
            }
            if (role != "AXWindow") throw Unsupported();
            var children = ax.Elements(window, "AXChildren", true);
            var sheets = children.Where(child =>
            {
                ax.CheckPid(child, pid);
                return ax.Text(child, "AXRole", true) == "AXSheet";
            }).ToArray();
            foreach (var sheet in sheets) candidates.Add(new(sheet, window, true));
            if (sheets.Length != 0) continue;
            if (ax.Flag(window, "AXModal") || ax.Text(window, "AXSubrole") switch
                {
                    "AXSystemDialog" => true,
                    "AXDialog" => !OnlyTitleBar(ax, window, children),
                    _ => false
                })
                candidates.Add(new(window, app, false));
        }
        var distinct = new List<Candidate>();
        foreach (var item in candidates)
            if (!distinct.Any(c => ax.Equal(c.Element, item.Element))) distinct.Add(item);
        return distinct.ToArray();
    }

    private static string Label(IAccessibility ax, nint element)
    {
        string label = ax.Text(element, "AXTitle");
        return string.IsNullOrWhiteSpace(label) ? ax.Text(element, "AXDescription") : label;
    }

    private static Found Read(IAccessibility ax, Candidate item, int pid, bool topmost)
    {
        var texts = new List<string>();
        var buttons = new List<Button>();
        var elements = new List<nint>();
        var visited = new List<nint>();
        void Visit(nint node, int level)
        {
            if (visited.Any(value => ax.Equal(node, value))) return;
            if (level > 8 || visited.Count >= 128) throw Unsupported();
            visited.Add(node);
            ax.CheckPid(node, pid);
            if (ax.Flag(node, "AXHidden")) return;
            string role = ax.Text(node, "AXRole", true);
            switch (role)
            {
                case "AXStaticText":
                    var value = ax.Text(node, "AXValue");
                    if (string.IsNullOrWhiteSpace(value)) value = Label(ax, node);
                    if (!string.IsNullOrWhiteSpace(value)) texts.Add(value);
                    break;
                case "AXButton":
                    if (ax.Text(node, "AXSubrole") is "AXCloseButton" or "AXMinimizeButton" or
                        "AXZoomButton" or "AXFullScreenButton") return;
                    var label = Label(ax, node);
                    if (string.IsNullOrWhiteSpace(label)) throw Unsupported();
                    buttons.Add(new Button($"b{buttons.Count}", label, ax.Flag(node, "AXEnabled") && ax.CanPress(node)));
                    elements.Add(node);
                    break;
                case "AXGroup":
                    foreach (var child in ax.Elements(node, "AXChildren", true)) Visit(child, level + 1);
                    break;
                case "AXImage":
                case "AXGrowArea":
                    break;
                default:
                    // Reject pickers, password fields, editable controls and custom views.
                    throw Unsupported();
            }
        }

        foreach (var child in ax.Elements(item.Element, "AXChildren", true)) Visit(child, 0);
        if (texts.Count == 0 || buttons.Count == 0) throw Unsupported();
        var number = ax.WindowId(item.Element);
        long? owner = item.Sheet ? ax.WindowId(item.Owner) : null;
        // Never serialize a pointer. A missing/ambiguous WindowServer ID permits
        // observation and Cancel only, not an irreversible response.
        string identity = $"{(item.Sheet ? "sheet" : "window")}:{number}:{ax.Text(item.Element, "AXIdentifier")}";
        var dialog = new Dialog(identity, item.Sheet ? $"window:{owner}" : $"app:{pid}",
            Label(ax, item.Element), string.Join("\n", texts.Distinct()), buttons.ToArray(), topmost);
        return new Found(dialog, elements.ToArray(), number.HasValue && (!item.Sheet || owner.HasValue && owner != number));
    }

    private Found[] Discover(IAccessibility ax, Target target)
    {
        if (current(target.Pid) != target) throw new Fault(3, "STALE_TARGET");
        var app = ax.Application(target.Pid);
        var items = Candidates(ax, app, target.Pid);
        var focused = ax.Attribute(app, "AXFocusedWindow");
        var result = items.Select(item => Read(ax, item, target.Pid,
            items.Length == 1 && (focused == 0 || ax.Equal(focused, item.Element) ||
                item.Sheet && ax.Equal(focused, item.Owner)))).ToArray();
        if (current(target.Pid) != target) throw new Fault(3, "STALE_TARGET");
        if (!trusted()) throw new Fault(4, "ACCESS_DENIED");
        return result;
    }

    public Dialog[] Inspect(Target target)
    {
        using var ax = create();
        var items = Discover(ax, target);
        HasUnresolvedIdentity = items.Any(item => !item.Identified);
        return items.Select(found => found.Dialog).ToArray();
    }

    public void Press(ValidatedAction action)
    {
        using var ax = create();
        nint button;
        try
        {
            var found = Discover(ax, action.Target).SingleOrDefault(f => f.Dialog.Topmost &&
                Controller.Fingerprint(f.Dialog) == Controller.Fingerprint(action.Dialog));
            if (found == null || (!found.Identified && action.Button.Risk != "normal")) throw Unsupported();
            int index = Array.IndexOf(found.Dialog.Buttons, action.Button);
            if (index < 0) throw Unsupported();
            button = found.Buttons[index];
            ax.CheckPid(button, action.Target.Pid);
            if (Label(ax, button) != action.Button.Label || ax.Flag(button, "AXHidden") || !ax.Flag(button, "AXEnabled") ||
                !ax.CanPress(button) || !trusted() || current(action.Target.Pid) != action.Target)
                throw Unsupported();
        }
        catch (Exception) { throw new Fault(3, "PRECHECK_FAILED"); }
        ax.Press(button);
    }
}
