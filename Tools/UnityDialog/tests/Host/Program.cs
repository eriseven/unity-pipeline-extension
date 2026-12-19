// Separate disposable process. Its independent deadline closes even a blocked test message loop.
namespace UpeTestHost;

internal static class Program
{
    // Intercept only this host's own modal window, on its UI thread.
    private sealed class TestDialog(string[] modes) : NativeWindow
    {
        private delegate bool WindowCallback(nint handle, nint state);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool EnumThreadWindows(uint thread, WindowCallback callback, nint state);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern nint GetWindow(nint window, uint relation);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool IsWindowVisible(nint window);

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern nint CreateWindowExW(int ex, string cls, string text, int style,
            int x, int y, int width, int height, nint parent, nint id, nint instance, nint data);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern nint GetDlgItem(nint hwnd, int id);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool EnableWindow(nint hwnd, bool enabled);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(nint hwnd, int mode);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool EndDialog(nint hwnd, nint result);

        public void ManualClose()
        {
            Record("manual");
            if (!EndDialog(Handle, 2)) Environment.Exit(13);
        }

        private static void Record(string line) => File.AppendAllText(
            Path.Combine(AppContext.BaseDirectory, $"slow-{Environment.ProcessId}.log"), line + Environment.NewLine);

        public void Attach(Form owner)
        {
            if (Handle != 0) return;
            EnumThreadWindows(GetCurrentThreadId(), (popup, _) =>
            {
                if (GetWindow(popup, 4) != owner.Handle || !IsWindowVisible(popup)) return true;
                AssignHandle(popup);
                if (modes.Contains("disabled")) EnableWindow(GetDlgItem(popup, 1), false);
                if (modes.Contains("password") || modes.Contains("complex"))
                {
                    bool password = modes.Contains("password");
                    var child = CreateWindowExW(0, password ? "Edit" : "ListBox",
                        password ? "UPE_SYNTHETIC_CANARY" : "", 0x50000000 | (password ? 0x20 : 0),
                        1, 1, 80, 20, popup, 42, 0, 0);
                    if (child == 0) Environment.Exit(12);
                }
                Record("ready");
                return false;
            }, 0);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x111 && (message.WParam & 0xffff) == 2) // WM_COMMAND, IDCANCEL
            {
                Record("cancel");
                if (modes.Contains("hide")) { ShowWindow(Handle, 0); return; }
                if (!modes.Contains("slow")) { base.WndProc(ref message); return; }
                Thread.Sleep(12000);
                Record("resumed");
                return; // Keep the same dialog open to detect a second click.
            }
            if (message.Msg == 0x111 && (message.WParam & 0xffff) == 1) Record("ok");
            base.WndProc(ref message);
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        using var deadline = new System.Threading.Timer(_ => Environment.Exit(11), null, 45000, -1);
        ApplicationConfiguration.Initialize();
        using var window = new Form { Text = "UPE self-closing test host", ShowInTaskbar = false };
        window.Shown += (_, _) =>
        {
            if (args.Contains("idle")) return;
            using var timer = new System.Windows.Forms.Timer { Interval = 50 };
            var slow = new TestDialog(args);
            using var close = new EventWaitHandle(false, EventResetMode.AutoReset, $"Upe.Test.Close.{Environment.ProcessId}");
            timer.Tick += (_, _) =>
            {
                slow.Attach(window);
                if (slow.Handle == 0) return;
                if (args.Contains("manual"))
                {
                    if (!close.WaitOne(0)) return;
                    slow.ManualClose();
                }
                timer.Stop();
                if (args.Contains("covered"))
                    MessageBox.Show(slow, "Cover question", "UPE Cover", MessageBoxButtons.OKCancel);
            };
            if (args.Length > 0)
            {
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, $"slow-{Environment.ProcessId}.log"), "");
                timer.Start();
            }
            MessageBox.Show(window, args.Contains("unicode") ? "中文😀 question " + new string('长', 512) : "Disposable question", "UPE Test", MessageBoxButtons.OKCancel);
            timer.Stop();
            if (args.Contains("follow"))
                MessageBox.Show(window, "Next disposable question", "UPE Next", MessageBoxButtons.OKCancel);
            // Keep process alive while clients check for remaining windows.
        };
        Application.Run(window);
    }
}
