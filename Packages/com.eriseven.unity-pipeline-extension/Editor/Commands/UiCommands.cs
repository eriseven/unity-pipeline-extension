using Unity.Pipeline.Commands;

namespace Upe
{
    internal static class UiCommands
    {
        private const string Group = "upe.ui";
        private static readonly ElementCatalog Catalog = new();

        [CliGroupCommand(Group, "Query controls in a window.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Query(CommandContext cmd,
            [CliArg("window-id", "Window ID", Required = true)] string windowId,
            [CliArg("selector", "Element selector", Required = true)] string selector) =>
            CommandRunner.Run(cmd, () => Catalog.Query(windowId, selector));

        [CliGroupCommand(Group, "Set a control value.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Set(CommandContext cmd,
            [CliArg("window-id", "Window ID", Required = true)] string windowId,
            [CliArg("element-id", "Single-use element ID", Required = true)] string elementId,
            [CliArg("value", "New value", Required = true)] string value) =>
            CommandRunner.Run(cmd, () => Catalog.Set(windowId, elementId, value));

        [CliGroupCommand(Group, "Submit a button once.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Click(CommandContext cmd,
            [CliArg("window-id", "Window ID", Required = true)] string windowId,
            [CliArg("element-id", "Single-use element ID", Required = true)] string elementId) =>
            CommandRunner.Run(cmd, () => Catalog.Click(windowId, elementId));

        [CliGroupCommand(Group, "Read a UI Toolkit element tree.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Tree(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId,
            [CliArg("root-id", "rootId", Required = false)] string rootId = "") =>
            CommandRunner.Run(cmd, () => Catalog.Tree(windowId, rootId));

        [CliGroupCommand(Group, "Select a dropdown option.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Select(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId,
            [CliArg("element-id", "elementId", Required = true)] string elementId,
            [CliArg("option", "option", Required = true)] string option) =>
            CommandRunner.Run(cmd, () => Catalog.Select(windowId, elementId, option));

        [CliGroupCommand(Group, "Set a vertical scroll offset.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Scroll(CommandContext cmd,
            [CliArg("window-id", "windowId", Required = true)] string windowId,
            [CliArg("element-id", "elementId", Required = true)] string elementId,
            [CliArg("y", "y", Required = true)] float y) =>
            CommandRunner.Run(cmd, () => Catalog.Scroll(windowId, elementId, y));
    }
}
