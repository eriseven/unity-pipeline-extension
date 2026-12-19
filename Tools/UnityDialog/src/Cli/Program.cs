using System.CommandLine;
using System.Diagnostics;
using System.Management;
using System.Text.Json;
using Upe.Dialogs;
using Upe.Dialogs.Windows;

internal static class Program
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Option<int?> Pid = new("--pid");
    private static readonly Option<string> Project = new("--project-path");
    private static readonly Option<int> Timeout = new("--timeout") { DefaultValueFactory = _ => 30 };
    private static readonly Argument<string> Token = new("dialogId");
    private static readonly Option<string> ButtonId = new("--button-id");
    private static readonly Option<string> Label = new("--label");
    private static readonly Option<bool> Allow = new("--allow-data-loss");
    private static readonly RootCommand Root = new("Unity native message boxes")
    {
        new Option<bool>("--json") { Recursive = true },
        new Command("doctor"),
        new Command("list") { Pid, Project },
        new Command("inspect") { Token, Pid, Project },
        new Command("wait") { Pid, Project, Timeout },
        new Command("answer") { Token, Pid, Project, ButtonId, Label, Allow }
    };

    private static int Emit(object data, int code = 0)
    {
        Console.WriteLine(JsonSerializer.Serialize(data, Json));
        return code;
    }

    private static int Execute(ParseResult parsed, string command, int timeout)
    {
        const int schemaVersion = 1;
        const string backend = "windows-uia";
        const string coverage = "recognized-native-dialogs";
        if (command == "doctor")
            return Emit(new { schemaVersion, status = "ok", platform = "windows",
                version = typeof(Program).Assembly.GetName().Version?.ToString(3),
                architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),
                backend, interactive = Environment.UserInteractive, access = "per-target" });
        var target = EditorProcess.Resolve(parsed.GetValue(Pid), parsed.GetValue(Project));
        var state = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Upe", "used");
        var controller = new Controller(new WindowsProvider(), state);
        if (command == "answer")
        {
            var next = controller.Answer(target, parsed.GetRequiredValue(Token), parsed.GetValue(ButtonId),
                parsed.GetValue(Label), parsed.GetValue(Allow));
            return Emit(new { schemaVersion, status = next == null ? "verified" : "pending",
                code = next == null ? "DIALOG_CLOSED" : "FOLLOWUP_DIALOG", dispatched = true,
                verified = next == null, observed = new { previousClosed = next == null, nextDialogId = next?.DialogId },
                nextAction = next == null ? "verify-business-state" : "inspect" }, next == null ? 0 : 7);
        }
        var timer = Stopwatch.StartNew();
        Dialog[] dialogs;
        do
        {
            dialogs = command == "inspect"
                ? [controller.Resolve(target, parsed.GetRequiredValue(Token))]
                : controller.Snapshot(target);
            if (command != "wait" || dialogs.Length != 0) break;
            if (timer.Elapsed.TotalSeconds >= timeout) throw new Fault(6, "WAIT_TIMEOUT");
            Thread.Sleep(250);
        } while (true);
        return Emit(new { schemaVersion, status = "ok", backend, coverage, dialogs,
            target = new { pid = target.Pid, session = target.Started.ToString() } });
    }

    private static int Supervise(string[] args, string command, int timeout)
    {
        var exe = Environment.ProcessPath!;
        var start = new ProcessStartInfo(exe) { RedirectStandardOutput = true,
            UseShellExecute = false, CreateNoWindow = true };
        if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        start.ArgumentList.Add("--worker");
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var response = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(command == "wait" ? timeout * 1000 + 4000 : 9000))
        {
            process.Kill();
            if (command == "answer") throw new Fault(6, "UNKNOWN_OUTCOME", null);
            throw new Fault(6, "WAIT_TIMEOUT");
        }
        var text = response.GetAwaiter().GetResult();
        if (string.IsNullOrWhiteSpace(text))
            throw command == "answer" ? new Fault(6, "UNKNOWN_OUTCOME", null) : new Fault(8, "BACKEND_ERROR");
        Console.Write(text);
        return process.ExitCode;
    }

    [MTAThread]
    public static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        try
        {
            var worker = args.FirstOrDefault() == "--worker";
            if (worker) args = args[1..];
            var parsed = Root.Parse(args);
            if (parsed.Errors.Count > 0 || parsed.CommandResult.Command == Root)
                throw new Fault(2, "INVALID_ARGUMENT");
            var command = parsed.CommandResult.Command.Name;
            var timeout = command == "wait" ? parsed.GetValue(Timeout) : 0;
            if (timeout is < 0 or > 600) throw new Fault(2, "INVALID_ARGUMENT");
            return worker ? Execute(parsed, command, timeout) : Supervise(args, command, timeout);
        }
        catch (Fault e) { return Fail(e); }
        catch (Exception e) when (e is UnauthorizedAccessException or ManagementException ||
            e is System.ComponentModel.Win32Exception { NativeErrorCode: 5 })
        { return Fail(new Fault(4, "ACCESS_DENIED")); }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.GetType().Name);
            return Fail(new Fault(8, "BACKEND_ERROR"));
        }
    }

    private static int Fail(Fault fault) => Emit(new { schemaVersion = 1, status = "error",
        code = fault.Code, dispatched = fault.Dispatched, verified = false }, fault.Exit);
}
