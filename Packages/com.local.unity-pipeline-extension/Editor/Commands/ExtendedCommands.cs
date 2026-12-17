using Unity.Pipeline.Commands;

namespace Upe
{
    internal static partial class WindowCommands
    {
        [CliGroupCommand("upe.window", "Inspect a window or control.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Inspect(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId) =>
            WindowCommands.Run(cmd, () => WindowCatalog.Inspect(windowId));

        [CliGroupCommand("upe.window", "Focus a window or control.", Effect = CommandEffect.Idempotent)]
        internal static ExitCode Focus(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId) =>
            WindowCommands.Run(cmd, () => WindowCatalog.Focus(windowId));

        [CliGroupCommand("upe.window", "Close a window or control.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Close(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId) =>
            WindowCommands.Run(cmd, () => WindowCatalog.Close(windowId));
    }

    internal static partial class UiCommands
    {
        [CliGroupCommand(Group, "Tree a window or control.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Tree(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId,
            [CliArg("root-id", "rootId", Required = false)] string rootId = "") =>
            WindowCommands.Run(cmd, () => Catalog.Tree(windowId, rootId));

        [CliGroupCommand(Group, "Select a window or control.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Select(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId,
            [CliArg("element-id", "elementId", Required = true)] string elementId,
            [CliArg("option", "option", Required = true)] string option) =>
            WindowCommands.Run(cmd, () => Catalog.Select(windowId, elementId, option));

        [CliGroupCommand(Group, "Scroll a window or control.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Scroll(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId,
            [CliArg("element-id", "elementId", Required = true)] string elementId,
            [CliArg("y", "y", Required = true)] float y) =>
            WindowCommands.Run(cmd, () => Catalog.Scroll(windowId, elementId, y));
    }
}
