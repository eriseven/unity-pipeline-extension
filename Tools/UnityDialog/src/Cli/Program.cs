using System.CommandLine;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Upe.Dialogs;

internal static class Program
{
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

    private static int Emit<T>(T data, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type, int code = 0)
    {
        Console.WriteLine(JsonSerializer.Serialize(data, type));
        return code;
    }

    private static int Execute(ParseResult parsed, string command, int timeout)
    {
        const int schemaVersion = 1;
        if (!Platform.Supported) throw new Fault(5, "UNSUPPORTED");
        const string backend = Platform.Backend;
        const string coverage = "recognized-native-dialogs";
        if (command == "doctor")
        {
            var access = Platform.Access;
            var version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion.Split('+')[0];
            var architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString();
            var interactive = Environment.UserInteractive;
            if (access == "denied")
                return Emit(new DeniedResponse(schemaVersion, "error", "ACCESS_DENIED", false, false,
                    Platform.Name, version, architecture, backend, interactive, access,
                    "System Settings > Privacy & Security > Accessibility"), WebJson.Default.DeniedResponse, 4);
            return Emit(new DoctorResponse(schemaVersion, "ok", Platform.Name, version,
                architecture, backend, interactive, access), WebJson.Default.DoctorResponse);
        }
#if UPE_READ_ONLY
        if (command == "answer") throw new Fault(5, "UNSUPPORTED");
#endif
#if UPE_AOT && !UPE_CLI_ONLY
        using var client = new Upe.Dialogs.Windows.AutomationClient();
#endif
        var target = Platform.Resolve(parsed.GetValue(Pid), parsed.GetValue(Project));
        var provider = Platform.Provider();
        var controller = new Controller(provider, Platform.State);
        if (command == "answer")
        {
            var next = controller.Answer(target, parsed.GetRequiredValue(Token), parsed.GetValue(ButtonId),
                parsed.GetValue(Label), parsed.GetValue(Allow));
            return Emit(new AnswerResponse(schemaVersion, next == null ? "verified" : "pending",
                next == null ? "DIALOG_CLOSED" : "FOLLOWUP_DIALOG", true, next == null,
                new(next == null, next?.DialogId), next == null ? "verify-business-state" : "inspect"),
                WebJson.Default.AnswerResponse, next == null ? 0 : 7);
        }
        var timer = Stopwatch.StartNew();
        Dialog[] dialogs;
#if UPE_MACOS
        (string Fingerprint, bool Topmost)[] previous = [];
        var stableSince = TimeSpan.Zero;
#endif
        do
        {
            dialogs = command == "inspect"
                ? [controller.Resolve(target, parsed.GetRequiredValue(Token))]
                : controller.Snapshot(target);
            if (command != "wait") break;
#if UPE_MACOS
            // AX and WindowServer can expose different presentation frames.
            // An alert can appear in AX several polls before it has a window ID.
            // Give a stable, unidentified dialog up to one second to acquire one.
            // A permanent ambiguity still permits observation, never risky actions.
            var sample = dialogs.Select(d => (Controller.Fingerprint(d), d.Topmost)).ToArray();
            bool stable = sample.SequenceEqual(previous);
            if (!stable) stableSince = timer.Elapsed;
            if (sample.Length != 0 && (timeout == 0 || stable &&
                (!provider.HasUnresolvedIdentity || (timer.Elapsed - stableSince).TotalSeconds >= 1))) break;
            previous = sample;
#else
            if (dialogs.Length != 0) break;
#endif
            if (timer.Elapsed.TotalSeconds >= timeout) throw new Fault(6, "WAIT_TIMEOUT");
            Thread.Sleep(250);
        } while (true);
        return Emit(new ListResponse(schemaVersion, "ok", backend, coverage, dialogs,
            new(target.Pid, target.Started.ToString())), WebJson.Default.ListResponse);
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
#if UPE_MACOS
        // Avoid the async Unix pipe path (SocketAsyncContext crashed on arm64).
        // Drain concurrently so even a full pipe cannot block the timeout watchdog.
        var response = Task.Factory.StartNew(process.StandardOutput.ReadToEnd, TaskCreationOptions.LongRunning);
#else
        var response = process.StandardOutput.ReadToEndAsync();
#endif
        if (!process.WaitForExit(command == "wait" ? timeout * 1000 + 4000 : 9000))
        {
            try { process.Kill(); }
            catch (InvalidOperationException) when (process.HasExited) { }
            if (command == "answer") throw new Fault(6, "UNKNOWN_OUTCOME", null);
            throw new Fault(6, "WAIT_TIMEOUT");
        }
        var text = response.GetAwaiter().GetResult();
        if (string.IsNullOrWhiteSpace(text) || process.ExitCode is < 0 or > 8)
            throw command == "answer" ? new Fault(6, "UNKNOWN_OUTCOME", null) : new Fault(8, "BACKEND_ERROR");
        Console.Write(text);
        return process.ExitCode;
    }

#if WINDOWS
    [MTAThread]
#endif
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
        catch (Exception e) when (e is UnauthorizedAccessException || Platform.Denied(e))
        { return Fail(new Fault(4, "ACCESS_DENIED")); }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.GetType().Name);
            return Fail(new Fault(8, "BACKEND_ERROR"));
        }
    }

    private static int Fail(Fault fault) => Emit(
        new ErrorResponse(1, "error", fault.Code, fault.Dispatched, false), WebJson.Default.ErrorResponse, fault.Exit);
}
