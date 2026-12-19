using Upe.Dialogs;
using Upe.Dialogs.MacOS;
using Xunit;

namespace Upe.MacTests;

public sealed class ProviderTests : IDisposable
{
    // IDs: 1 app, 2 host, 3 alert, 4 text, 5/6 buttons, 7 group.
    private sealed class Tree : IAccessibility
    {
        internal bool Sheet, Closed, Sensitive, Denied, Disabled, MissingAction, Incomplete, Hidden;
        internal bool Floating, Modal, ExtraContent;
        internal long? Window = 103;
        internal int Pressed, Scans, Disposals;
        internal nint Focused = 3;
        internal Action? OnPress;
        internal Action<int>? OnScan;

        public nint Application(int pid)
        {
            Scans++;
            OnScan?.Invoke(Scans);
            if (Denied) throw new Fault(4, "ACCESS_DENIED");
            return 1;
        }
        public nint Attribute(nint e, string name, bool required = false) =>
            name == "AXFocusedWindow" ? Focused : name == "AXModal" ? 10 : throw new InvalidOperationException();
        public nint[] Elements(nint e, string key, bool required = false) => (e, key) switch
        {
            (1, "AXWindows") when Incomplete => [],
            (1, "AXWindows") => Sheet || Closed ? [2] : [3, 2],
            (2, "AXChildren") when Floating => ExtraContent ? [8, 9, 4] : [8, 9],
            (2, "AXChildren") => Sheet && !Closed ? [3] : [],
            (3, "AXChildren") => [7],
            (7, "AXChildren") => [4, 5, 6, 6, 7],
            _ => throw new InvalidOperationException()
        };
        public string Text(nint e, string key, bool required = false) => (e, key) switch
        {
            (2, "AXRole") => "AXWindow",
            (2, "AXSubrole") when Floating => "AXDialog",
            (2, "AXTitle") or (9, "AXValue") => "Floating panel",
            (8, "AXRole") => "AXButton",
            (8, "AXSubrole") => "AXCloseButton",
            (9, "AXRole") => "AXStaticText",
            (3, "AXRole") => Sheet ? "AXSheet" : "AXWindow",
            (3, "AXSubrole") => "AXDialog",
            (4, "AXRole") => Sensitive ? "AXTextField" : "AXStaticText",
            (4, "AXValue") => "Question",
            (5 or 6, "AXRole") => "AXButton",
            (5, "AXTitle") => "Cancel",
            (6, "AXDescription") => "Save",
            (7, "AXRole") => "AXGroup",
            _ => ""
        };
        public bool Flag(nint e, string key) => key switch
        {
            "AXEnabled" => !Disabled,
            "AXHidden" => e == 5 && Hidden,
            "AXModal" => e == 2 && Modal,
            _ => false
        };
        public bool Equal(nint a, nint b) => a == b;
        public void CheckPid(nint e, int expected) => Assert.Equal(42, expected);
        public long? WindowId(nint e) => e == 2 ? 102 : Window;
        public bool CanPress(nint e) => !MissingAction;
        public void Press(nint e)
        {
            Pressed++;
            Closed = true;
            OnPress?.Invoke();
        }
        public void Dispose() => Disposals++;
    }

    private readonly Tree tree = new();
    private readonly Target target = new(42, 100);
    private readonly string receipts = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly Controller controller;
    public ProviderTests()
    {
        var provider = new MacProvider(() => tree, _ => target, () => !tree.Denied);
        controller = new Controller(provider, receipts, () => 100, _ => { });
    }
    public void Dispose()
    {
        Assert.Equal(tree.Scans, tree.Disposals);
        if (Directory.Exists(receipts)) Directory.Delete(receipts, true);
    }

    private string Token() => controller.Snapshot(target).Single().DialogId;
    private Dialog? Press(string token, string choice = "Cancel") =>
        controller.Answer(target, token, null, choice, true);

    [Fact]
    public void FloatingEditorTitleBarIsNotAMessageBox()
    {
        tree.Floating = true;
        Assert.Null(Press(Token()));
        Assert.Equal(1, tree.Pressed);
        tree.Modal = true;
        Assert.Equal("UNSUPPORTED", Assert.Throws<Fault>(() => controller.Snapshot(target)).Code);
        tree.Modal = false;
        tree.ExtraContent = true;
        Assert.Equal("UNSUPPORTED", Assert.Throws<Fault>(() => controller.Snapshot(target)).Code);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadAndRecheckWindowOrSheet(bool sheet)
    {
        tree.Sheet = sheet;
        if (sheet) tree.Focused = 2;
        var dialog = controller.Snapshot(target).Single();
        Assert.StartsWith(sheet ? "sheet:" : "window:", dialog.Identity);
        Assert.Equal("Question", dialog.Message);
        Assert.Equal(new[] { "Cancel", "Save" }, dialog.Buttons.Select(b => b.Label));
        Assert.Null(Press(dialog.DialogId, "Save"));
        Assert.Equal(1, tree.Pressed);
    }

    [Fact]
    public void HiddenOrUnsupportedControlsDoNotDispatch()
    {
        tree.Sensitive = true;
        Assert.Equal("UNSUPPORTED", Assert.Throws<Fault>(() => Token()).Code);
        tree.Sensitive = false;
        tree.Hidden = true;
        Assert.Equal("AMBIGUOUS_TARGET", Assert.Throws<Fault>(() => Press(Token())).Code);
        tree.Hidden = false;
        tree.MissingAction = true;
        Assert.Equal("BUTTON_DISABLED", Assert.Throws<Fault>(() => Press(Token())).Code);
        tree.MissingAction = false;
        tree.Focused = 2;
        Assert.Equal("STALE_TARGET", Assert.Throws<Fault>(() => Press(Token())).Code);
        Assert.Equal(0, tree.Pressed);
    }

    [Fact]
    public void WindowServerIdentityCanArriveAfterTheAXDialog()
    {
        var provider = new MacProvider(() => tree, _ => target, () => true);
        tree.Window = null;
        var initial = provider.Inspect(target).Single();
        Assert.True(provider.HasUnresolvedIdentity);
        tree.Window = 103;
        var ready = provider.Inspect(target).Single();
        Assert.False(provider.HasUnresolvedIdentity);
        Assert.NotEqual(Controller.Fingerprint(initial), Controller.Fingerprint(ready));
        Assert.Equal(0, tree.Pressed);
    }

    [Fact]
    public void AmbiguousNativeIdentityRefusesRiskEvenWithPermission()
    {
        tree.Window = null;
        Assert.Equal("PRECHECK_FAILED", Assert.Throws<Fault>(() => Press(Token(), "Save")).Code);
        Assert.Equal(0, tree.Pressed);
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("replaced")]
    [InlineData("permission")]
    public void ChangeBetweenResolveAndPressIsRejected(string reason)
    {
        tree.OnScan = scan =>
        {
            if (scan != 3) return;
            if (reason == "disabled") tree.Disabled = true;
            if (reason == "replaced") tree.Window++;
            if (reason == "permission") tree.Denied = true;
        };
        var fault = Assert.Throws<Fault>(() => Press(Token()));
        Assert.Equal("PRECHECK_FAILED", fault.Code);
        Assert.False(fault.Dispatched);
        Assert.Equal(0, tree.Pressed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IncompletePostcheckCannotProveClosure(bool denied)
    {
        tree.OnPress = () => { tree.Denied = denied; tree.Incomplete = !denied; };
        Assert.Equal("UNKNOWN_OUTCOME", Assert.Throws<Fault>(() => Press(Token())).Code);
        Assert.Equal(1, tree.Pressed);
    }
}
