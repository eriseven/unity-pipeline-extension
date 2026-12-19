using System.Diagnostics;
using Upe.Dialogs;

// Real controller, mutex and receipt files. No Accessibility calls.
internal sealed class ReceiptProbe(bool senderProcess) : IDialogProvider
{
    private int presses;
    public Dialog[] Inspect(Target target) => presses == 0
        ? [new("fixture", "owner", "Test", "Question", [new("b0", "Cancel", true)], true)]
        : [];

    public void Press(ValidatedAction action)
    {
        presses++;
        if (!senderProcess) throw new InvalidOperationException("Observer reached dispatch");
        Console.WriteLine(action.Dialog.DialogId);
        // Pause the sender inside dispatch, with its mutex held and receipt on disk.
        if (Console.ReadLine() != "finish") Environment.Exit(12);
    }

    public static int Send(string directory, int parent)
    {
        var provider = new ReceiptProbe(true);
        var sender = new Controller(provider, directory, () => 1000, _ => { });
        var target = new Target(parent, 1);
        var token = sender.Snapshot(target).Single().DialogId;
        var next = sender.Answer(target, token, "b0", null, false);
        return next == null && provider.presses == 1 ? 0 : 1;
    }

    public static int Run()
    {
        foreach (bool interrupt in new[] { false, true })
        {
            var directory = Directory.CreateTempSubdirectory("upe-receipts-");
            try { CheckSender(directory.FullName, interrupt); }
            finally { directory.Delete(true); }
        }
        Console.WriteLine("PASS cross-process exclusion and replay after normal and interrupted dispatch");
        return 0;
    }

    private static void CheckSender(string directory, bool interrupt)
    {
        var target = new Target(Environment.ProcessId, 1);
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { typeof(ReceiptProbe).Assembly.Location, "--sender", directory, target.Pid.ToString() },
            RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false
        };
        using var child = Process.Start(start) ?? throw new InvalidOperationException("Cannot start sender");
        var provider = new ReceiptProbe(false);
        var observer = new Controller(provider, directory, () => 1001, _ => { });
        void Reject(string token, string code)
        {
            try { observer.Answer(target, token, "b0", null, false); }
            catch (Fault f) when (f.Code == code && f.Dispatched == false && provider.presses == 0) { return; }
            throw new InvalidOperationException($"Expected {code} before dispatch");
        }

        string used;
        try
        {
            used = Task.Factory.StartNew(child.StandardOutput.ReadLine, TaskCreationOptions.LongRunning)
                .WaitAsync(TimeSpan.FromSeconds(10))
                .GetAwaiter().GetResult() ?? throw new InvalidOperationException("Sender never reached dispatch");
            var fresh = observer.Snapshot(target).Single().DialogId;
            if (fresh == used) throw new InvalidOperationException("Expected two different tokens");
            Reject(fresh, "BUSY");
            if (!interrupt) child.StandardInput.WriteLine("finish");
        }
        finally
        {
            child.StandardInput.Close();
            if (!child.WaitForExit(5000)) throw new TimeoutException("Sender did not exit");
        }
        if (child.ExitCode != (interrupt ? 12 : 0)) throw new InvalidOperationException("Unexpected sender exit");
        // The same dialog still exists for the observer. Only the receipt prevents replay.
        observer.Resolve(target, used);
        Reject(used, "STALE_TARGET");
    }
}
