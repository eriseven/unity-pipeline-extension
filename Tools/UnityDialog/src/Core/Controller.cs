using System.Security.Cryptography;
using System.Text.Json;

namespace Upe.Dialogs;

public sealed class Controller(IDialogProvider provider, string stateDirectory,
    Func<long>? milliseconds = null, Action<int>? delay = null)
{
    private const int Lifetime = 30000;
    private readonly Func<long> clock = milliseconds ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    private readonly Action<int> sleep = delay ?? Thread.Sleep;

    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

    public static string Fingerprint(Dialog d) => Hash(JsonSerializer.SerializeToUtf8Bytes(new FingerprintInput(
        d.Identity, d.Owner, d.Title, d.Message, d.Buttons), TokenJson.Default.FingerprintInput));

    public Dialog[] Snapshot(Target target) => provider.Inspect(target).Select(d =>
        d with { DialogId = Convert.ToHexString(JsonSerializer.SerializeToUtf8Bytes(
            new Claims(target, clock(), Fingerprint(d)), TokenJson.Default.Claims)) }).ToArray();

    public Dialog Resolve(Target target, string token)
    {
        var stale = new Fault(3, "STALE_TARGET");
        if (token.Length > 1024) throw stale;
        Claims claims;
        try
        {
            claims = JsonSerializer.Deserialize(Convert.FromHexString(token), TokenJson.Default.Claims) ?? throw stale;
        }
        catch (Exception ex) when (ex is FormatException or JsonException) { throw stale; }
        if (claims.Target != target || clock() - claims.Time is < 0 or > Lifetime) throw stale;
        var found = Snapshot(target).Where(d => Fingerprint(d) == claims.Fingerprint).ToArray();
        return found.Length == 1 ? found[0] with { DialogId = token } : throw stale;
    }

    private void Reserve(string token)
    {
        Directory.CreateDirectory(stateDirectory);
        // CreateNew is the cross-process compare-and-set. A crashed sender still consumes its token.
        foreach (var path in Directory.EnumerateFiles(stateDirectory, "*.used"))
            if (File.GetLastWriteTimeUtc(path) < DateTime.UtcNow.AddMinutes(-2))
                try { File.Delete(path); } catch (IOException) { }
        var marker = Path.Combine(stateDirectory, Hash(Convert.FromHexString(token)) + ".used");
        try { using var file = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None); }
        catch (IOException) when (File.Exists(marker)) { throw new Fault(3, "STALE_TARGET"); }
    }

    public Dialog? Answer(Target target, string token, string? buttonId, string? label, bool allowRisk)
    {
        if ((buttonId == null) == (label == null)) throw new Fault(2, "INVALID_ARGUMENT");
        using var mutex = new Mutex(false, $"Upe.Dialog.{target.Pid}.{target.Started}");
        try { if (!mutex.WaitOne(0)) throw new Fault(3, "BUSY"); }
        catch (AbandonedMutexException) { /* Ownership passes to this thread. Revalidate before use. */ }
        try
        {
            var dialog = Resolve(target, token);
            if (!dialog.Topmost) throw new Fault(3, "STALE_TARGET");
            var candidates = dialog.Buttons.Where(b =>
                buttonId != null ? b.ButtonId == buttonId : b.Label == label).ToArray();
            if (candidates.Length != 1) throw new Fault(3, "AMBIGUOUS_TARGET");
            var button = candidates[0];
            if (!button.Enabled) throw new Fault(3, "BUTTON_DISABLED");
            if (button.Risk != "normal" && !allowRisk) throw new Fault(4, "CONFIRMATION_REQUIRED");
            Reserve(token);
            try
            {
                provider.Press(new ValidatedAction(target, dialog, button));
            }
            catch (Fault ex) when (ex.Dispatched == false && ex.Code == "PRECHECK_FAILED") { throw; }
            catch (Exception)
            {
                // UIA or AX can time out after executing the action. Only observe from here.
            }
            try
            {
                // Allow a replacement dialog to appear before declaring the old one gone.
                var start = clock();
                for (int i = 0; i < 20 && clock() - start <= 4750; i++)
                {
                    sleep(250);
                    var after = Snapshot(target);
                    if (clock() - start > 5000) break;
                    if (after.Length == 0) return null;
                    var next = after.FirstOrDefault(d => d.Topmost);
                    if (next != null && Fingerprint(next) != Fingerprint(dialog)) return next;
                }
            }
            catch (Exception) { /* Never replay after entering the dispatch path. */ }
            throw new Fault(6, "UNKNOWN_OUTCOME", null);
        }
        finally { mutex.ReleaseMutex(); }
    }
}
