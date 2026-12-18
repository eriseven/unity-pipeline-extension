using Unity.Pipeline.Commands;

namespace Upe
{
    internal static class WindowCommands
    {
        [CliGroupCommand("upe.window", "List loaded editor windows.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode List(CommandContext cmd) => CommandRunner.Run(cmd, WindowCatalog.Snapshot);

        [CliGroupCommand("upe.window", "Inspect a loaded Editor window.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Inspect(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId) =>
            CommandRunner.Run(cmd, () => WindowCatalog.Inspect(windowId));

        [CliGroupCommand("upe.window", "Focus an Editor window.", Effect = CommandEffect.Idempotent)]
        internal static ExitCode Focus(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId) =>
            CommandRunner.Run(cmd, () => WindowCatalog.Focus(windowId));

        [CliGroupCommand("upe.window", "Close a safe, unmodified Editor window.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Close(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId) =>
            CommandRunner.Run(cmd, () => WindowCatalog.Close(windowId));
    }
}
