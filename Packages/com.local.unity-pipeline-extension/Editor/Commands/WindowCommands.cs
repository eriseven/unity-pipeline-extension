using System;
using Unity.Pipeline.Commands;

namespace Upe
{
    internal static partial class WindowCommands
    {
        internal static ExitCode Run(CommandContext cmd, Func<object> action)
        {
            try
            {
                cmd.Result.Write(action());
                return ExitCode.Success;
            }
            catch (Rejection e)
            {
                cmd.Result.Write(new { schemaVersion = 1, status = "rejected", code = e.Message, dispatched = false });
                cmd.Log.Error(e.Message);
                return e.Message.StartsWith("STALE_") ? ExitCode.NotFound : ExitCode.InvalidUsage;
            }
        }

        [CliGroupCommand("upe.window", "List loaded editor windows.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode List(CommandContext cmd) => Run(cmd, WindowCatalog.Snapshot);
    }
}
