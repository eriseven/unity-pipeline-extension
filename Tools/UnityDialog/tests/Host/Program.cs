// Separate disposable process. Its independent deadline closes even a blocked test message loop.
namespace UpeTestHost;

internal static class Program
{
    // Intercept only this host's own modal window, on its UI thread.
    private sealed class SlowDialog : NativeWindow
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

        private static void Record(string line) => File.AppendAllText(
            Path.Combine(AppContext.BaseDirectory, $"slow-{Environment.ProcessId}.log"), line + Environment.NewLine);

        public void Attach(Form owner)
        {
            if (Handle != 0) return;
            EnumThreadWindows(GetCurrentThreadId(), (popup, _) =>
            {
                if (GetWindow(popup, 4) != owner.Handle || !IsWindowVisible(popup)) return true;
                AssignHandle(popup);
                Record("ready");
                return false;
            }, 0);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x111 && (message.WParam & 0xffff) == 2) // WM_COMMAND, IDCANCEL
            {
                Record("cancel");
                Thread.Sleep(12000);
                Record("resumed");
                return; // Keep the same dialog open to detect a second click.
            }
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
            var slow = new SlowDialog();
            timer.Tick += (_, _) => slow.Attach(window);
            if (args.Contains("slow"))
            {
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, $"slow-{Environment.ProcessId}.log"), "");
                timer.Start();
            }
            MessageBox.Show(window, "Disposable question", "UPE Test", MessageBoxButtons.OKCancel);
            timer.Stop();
            if (args.Contains("follow"))
                MessageBox.Show(window, "Next disposable question", "UPE Next", MessageBoxButtons.OKCancel);
            // Keep process alive while clients check for remaining windows.
        };
        Application.Run(window);
    }
}
