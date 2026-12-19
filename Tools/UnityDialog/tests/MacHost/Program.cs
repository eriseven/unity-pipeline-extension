using Upe.Dialogs;
using Upe.Dialogs.MacOS;

static void Check(bool condition)
{
    if (!condition) throw new InvalidOperationException("Mac probe assertion failed");
}

if (args is ["--supervisor"]) return SupervisorProbe.Run();
if (args is ["--worker", var mode]) return SupervisorProbe.Worker(mode);
if (args is ["--receipts"]) return ReceiptProbe.Run();
if (args is ["--sender", var directory, var parent]) return ReceiptProbe.Send(directory, int.Parse(parent));

if (args.Length == 2)
{
    var editor = EditorProcess.Resolve(int.Parse(args[0]), null);
    Check(editor == EditorProcess.Resolve(null, args[1]));
    Check(editor == EditorProcess.Resolve(editor.Pid, args[1]));
    try
    {
        EditorProcess.Resolve(Environment.ProcessId, args[1]);
        throw new InvalidOperationException("Mismatched descriptor accepted");
    }
    catch (Fault e) when (e.Code == "STALE_TARGET") { }
    using var cg = new Accessibility();
    cg.ReadWindowIds(editor.Pid);
    Console.WriteLine("PASS Editor PID, start time, session, project and descriptor conflict");
    return 0;
}

int pid = int.Parse(args.Single());
var target = EditorProcess.Resolve(pid, null);
Check(target == EditorProcess.Current(pid));
var provider = new MacProvider();
try
{
    provider.Inspect(target with { Started = target.Started - 1 });
    throw new InvalidOperationException("Reused PID accepted");
}
catch (Fault fault) when (fault.Code == "STALE_TARGET") { }
for (int i = 0; i < 100; ++i)
{
    try
    {
        using var cf = new Accessibility();
        var label = cf.Key("取消 – Test");
        Check(Accessibility.StringValue(label) == "取消 – Test");
        Check(cf.Equal(label, cf.Key("取消 – Test")));
        cf.ReadWindowIds(pid);
        if (i % 2 == 0) throw new InvalidDataException("Exercise unwind");
    }
    catch (InvalidDataException) { }
    Check(Accessibility.Live == 0);
}
Console.WriteLine("PASS CF reads and exception cleanup 100/100");
if (!MacProvider.Trusted)
{
    try { provider.Inspect(target); }
    catch (Fault f) when (f.Code == "ACCESS_DENIED" && Accessibility.Live == 0)
    {
        Console.WriteLine("PASS access rejection, AX enumeration BLOCKED");
        return 4;
    }
    throw new InvalidOperationException("Expected ACCESS_DENIED");
}
for (int i = 0; i < 100; ++i)
{
    var dialog = provider.Inspect(target).Single();
    Check(dialog.Message.Contains("Disposable question") && dialog.Buttons.Length == 2);
    Check(Accessibility.Live == 0);
}
Console.WriteLine("PASS AX enumeration 100/100");
return 0;
