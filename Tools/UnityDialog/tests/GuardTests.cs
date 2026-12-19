using Upe.Dialogs;
using Xunit;

namespace Upe.Tests;

public class GuardTests : IDisposable
{
    internal sealed class Fake : IDialogProvider
    {
        internal int Calls;
        internal bool Timeout;
        internal bool TimeoutAfterClose;
        internal bool LostAccess;
        internal bool Followup;
        internal bool PrecheckFailed;
        internal Dialog[] Items = [Sample("one")];
        internal static Dialog Sample(string id) => new(id, "parent", "Probe", "Question",
            [new("b0", "Cancel", true), new("b1", "Reload", true)], true);
        public Dialog[] Inspect(Target target) =>
            LostAccess && Calls > 0 ? throw new Fault(4, "ACCESS_DENIED") : Items;
        public void Press(ValidatedAction action)
        {
            if (PrecheckFailed) throw new Fault(3, "PRECHECK_FAILED");
            Interlocked.Increment(ref Calls);
            if (Timeout) throw new TimeoutException();
            Items = Followup ? [Sample("second")] : [];
            if (TimeoutAfterClose) throw new TimeoutException();
        }
    }

    readonly Target target = new(41, 50);
    readonly Fake fake = new();
    readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    long now = 10000;
    public void Dispose()
    {
        if (!Directory.Exists(folder)) return;
        foreach (string receipt in Directory.GetFiles(folder, "*.used")) File.Delete(receipt);
        Directory.Delete(folder);
    }

    [Fact]
    public void DuplicateLabelsDisabledAndUnknownActionsFailClosed()
    {
        fake.Items = [Fake.Sample("one") with { Buttons =
            [new("b0", "Cancel", false), new("b1", "Cancel", true), new("b2", "Install", true)] }];
        var token = Token();
        Assert.Equal("AMBIGUOUS_TARGET", Assert.Throws<Fault>(() =>
            Controller().Answer(target, token, null, "Cancel", true)).Code);
        Assert.Equal("BUTTON_DISABLED", Assert.Throws<Fault>(() => Answer(token)).Code);
        Assert.Equal("CONFIRMATION_REQUIRED", Assert.Throws<Fault>(() => Answer(token, "b2")).Code);
        Assert.Equal(0, fake.Calls);
    }
    Controller Controller() => new(fake, folder, () => now, ms => now += ms);
    string Token() => Controller().Snapshot(target).Single().DialogId;
    void Answer(string token, string id = "b0") => Controller().Answer(target, token, id, null, false);

    [Fact]
    public void AmbiguousAndWrongPidAreRejected()
    {
        var targets = new[] { target, new Target(2, 72) };
        Assert.Throws<Fault>(() => Target.Unique(targets, null));
        Assert.Throws<Fault>(() => Target.Unique(targets, 17));
        Assert.Equal(target, Target.Unique(targets, 41));
        var token = Token();
        Assert.Throws<Fault>(() => Controller().Answer(new(41, 51), token, "b0", null, false));
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public void ExpiredAndChangedAndCoveredTargetsAreRejected()
    {
        var token = Token();
        now += 30001;
        Assert.Throws<Fault>(() => Answer(token));
        token = Token();
        fake.Items = [Fake.Sample("other")];
        Assert.Throws<Fault>(() => Answer(token));
        fake.Items = [Fake.Sample("one") with { Topmost = false }];
        Assert.Throws<Fault>(() => Answer(token));
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public void OneDispatchEvenWhenTimedOutOrRepeated()
    {
        fake.Timeout = true;
        var token = Token();
        Assert.Equal("UNKNOWN_OUTCOME", Assert.Throws<Fault>(() => Answer(token)).Code);
        Assert.Throws<Fault>(() => Answer(token));
        Assert.Equal(1, fake.Calls);
    }

    [Fact]
    public void LateTimeoutCanStillVerifyClosureWithoutFallback()
    {
        fake.TimeoutAfterClose = true;
        Answer(Token());
        Assert.Equal(1, fake.Calls);
    }

    [Fact]
    public void ParallelAnswerAndReplayOnlyDispatchOnce()
    {
        var token = Token();
        Parallel.For(0, 6, _ => { try { Answer(token); } catch (Fault) { } });
        fake.Items = [Fake.Sample("one")];
        Assert.Throws<Fault>(() => Answer(token));
        Assert.Equal(1, fake.Calls);
    }

    [Fact]
    public void HighRiskAndUnknownButtonsRequireExplicitIntent()
    {
        var token = Token();
        Assert.Equal("CONFIRMATION_REQUIRED", Assert.Throws<Fault>(() => Answer(token, "b1")).Code);
        Assert.Throws<Fault>(() => Answer(token, "missing"));
        Assert.Equal(0, fake.Calls);
        Controller().Answer(target, token, null, "Reload", true);
        Assert.Equal(1, fake.Calls);
    }

    [Fact]
    public void ReadFailureAfterPressIsNotProofOfClosure()
    {
        fake.LostAccess = true;
        var fault = Assert.Throws<Fault>(() => Answer(Token()));
        Assert.Equal("UNKNOWN_OUTCOME", fault.Code);
        Assert.Null(fault.Dispatched);
        Assert.Equal(1, fake.Calls);
    }

    [Fact]
    public void FollowupIsReturnedWithoutPressingAgain()
    {
        fake.Followup = true;
        var next = Controller().Answer(target, Token(), "b0", null, false);
        Assert.Equal("second", next?.Identity);
        Assert.NotEmpty(next!.DialogId);
        Assert.Equal(1, fake.Calls);
    }

    [Fact]
    public void ProviderRecheckCanRefuseWithoutDispatch()
    {
        fake.PrecheckFailed = true;
        var fault = Assert.Throws<Fault>(() => Answer(Token()));
        Assert.Equal("PRECHECK_FAILED", fault.Code);
        Assert.False(fault.Dispatched);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public void PrecheckCannotBeVerifiedByManualClosure()
    {
        var token = Token();
        fake.PrecheckFailed = true;
        var c = new Controller(fake, folder, () => now, _ => { fake.Items = []; now += 250; });
        var fault = Assert.Throws<Fault>(() => c.Answer(target, token, "b0", null, false));
        Assert.Equal("PRECHECK_FAILED", fault.Code);
        Assert.False(fault.Dispatched);
        Assert.Single(fake.Items);
        Assert.Equal(0, fake.Calls);
        fake.PrecheckFailed = false;
        Assert.Equal("STALE_TARGET", Assert.Throws<Fault>(() => Answer(token)).Code);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public void TokenClockBoundariesAndCorruptInput()
    {
        var token = Token();
        now--;
        Assert.Throws<Fault>(() => Answer(token));
        now += 30001;
        Assert.Equal(token, Controller().Resolve(target, token).DialogId);
        foreach (string invalid in new[] { "", "GG", "0", "7B", new string('0', 1026) })
            Assert.Equal("STALE_TARGET", Assert.Throws<Fault>(() => Answer(invalid)).Code);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public void LateObservationDoesNotVerifyClosure()
    {
        var token = Token();
        var controller = new Controller(fake, folder, () => now, _ => now += 5001);
        var fault = Assert.Throws<Fault>(() => controller.Answer(target, token, "b0", null, false));
        Assert.Equal("UNKNOWN_OUTCOME", fault.Code);
        Assert.Equal(1, fake.Calls);
    }
}
