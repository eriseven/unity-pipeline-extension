using System.IO;
using Unity.Pipeline.Commands;
using UnityEngine;

namespace Upe.Tests
{
    internal static partial class ProbeCommands
    {
        private static Pair current;

        private static void RequireLab()
        {
            if (!File.Exists(Path.Combine(Application.dataPath, "../Library/UpeTestLab")))
                throw new Rejection("LAB_REQUIRED");
        }

        private static Pair Get(string runId)
        {
            RequireLab();
            if (current == null || current.Id != runId) throw new Rejection("STALE_RUN");
            return current;
        }

        [CliGroupCommand("upe.probe", "Open a disposable pair of test windows.", Effect = CommandEffect.Additive)]
        internal static ExitCode Setup(CommandContext cmd) => WindowCommands.Run(cmd, () =>
        {
            RequireLab();
            if (current != null) throw new Rejection("PROBE_BUSY");
            current = new Pair();
            return new { status = "ok", runId = current.Id,
                targetId = WindowCatalog.Id(current.Target), controlId = WindowCatalog.Id(current.Control) };
        });

        [CliGroupCommand("upe.probe", "Close this test run only.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Cleanup(CommandContext cmd,
            [CliArg("run-id", "Test run ID.", Required = true)] string runId)
            => WindowCommands.Run(cmd, () =>
            {
                var pair = Get(runId);
                dialog?.Cleanup();
                dialog = null;
                pair.Dispose();
                if (pair.Target || pair.Control) throw new Rejection("CLEANUP_FAILED");
                current = null;
                return new { status = "verified" };
            });
    }
}
