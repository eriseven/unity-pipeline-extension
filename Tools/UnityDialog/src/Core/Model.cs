using System.Text.Json.Serialization;

namespace Upe.Dialogs;

public sealed record Target(int Pid, long Started)
{
    public static Target Unique(IEnumerable<Target> candidates, int? pid)
    {
        var matches = candidates.Where(x => pid == null || pid == x.Pid).Take(2).ToArray();
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new Fault(3, "NOT_FOUND"),
            _ => throw new Fault(3, "AMBIGUOUS_TARGET")
        };
    }
}

public sealed record Button(string ButtonId, string Label, bool Enabled)
{
    public string Risk => Label.Replace("&", "").Trim().ToLowerInvariant() switch
    {
        "cancel" or "取消" => "normal",
        "ignore" or "忽略" => "conflict",
        "reload" or "don't save" or "discard" or "overwrite" or "重新加载" or "不保存" => "data-loss",
        _ => "unclassified"
    };
}

public sealed record Dialog([property:JsonIgnore] string Identity, [property:JsonIgnore] string Owner,
    string Title, string Message, Button[] Buttons, bool Topmost)
{
    public string Kind => "native-message";
    public string DialogId { get; init; } = "";
}

public sealed class Fault(int exit, string code, bool? dispatched = false) : Exception(code)
{
    public int Exit { get; } = exit;
    public string Code { get; } = code;
    public bool? Dispatched { get; } = dispatched;
}

public interface IDialogProvider
{
    Dialog[] Inspect(Target target);
    void Press(ValidatedAction action);
}

public sealed class ValidatedAction
{
    public Target Target { get; }
    public Dialog Dialog { get; }
    public Button Button { get; }
    internal ValidatedAction(Target target, Dialog dialog, Button button) =>
        (Target, Dialog, Button) = (target, dialog, button);
}
