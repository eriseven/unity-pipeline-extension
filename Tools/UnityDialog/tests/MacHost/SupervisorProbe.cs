using System.Diagnostics;
using System.Reflection;
using Upe.Dialogs;

// Supervise launches the current executable. Calling it from MacProbe lets us
// control the child without adding test commands or hooks to the shipping CLI.
internal static class SupervisorProbe
{
    private const int Size = 1024 * 1024;

    public static int Worker(string mode)
    {
        if (mode == "large") Console.Write(new string('x', Size));
        else if (mode == "stalled") Thread.Sleep(15000);
        else return 2;
        return 0;
    }

    public static int Run()
    {
        var entry = Assembly.Load("unity-dialog").EntryPoint!.DeclaringType!;
        var supervise = entry.GetMethod("Supervise", BindingFlags.Static | BindingFlags.NonPublic)!
            .CreateDelegate<Func<string[], string, int, int>>();
        var output = Console.Out;
        using var text = new StringWriter();
        try
        {
            Console.SetOut(text);
            if (supervise(["large"], "list", 0) != 0 || text.ToString() != new string('x', Size))
                throw new InvalidOperationException("Incomplete worker response");
        }
        finally { Console.SetOut(output); }
        Console.WriteLine("PASS drained 1 MiB worker response");

        var timer = Stopwatch.StartNew();
        try { supervise(["stalled"], "answer", 0); }
        catch (Fault f) when (f.Code == "UNKNOWN_OUTCOME" && f.Exit == 6 && f.Dispatched == null &&
            timer.Elapsed.TotalSeconds is >= 8.9 and < 13)
        {
            Console.WriteLine($"PASS stalled answer stopped after {timer.Elapsed.TotalSeconds:F2}s");
            return 0;
        }
        throw new InvalidOperationException("Expected bounded, uncertain outcome");
    }
}
