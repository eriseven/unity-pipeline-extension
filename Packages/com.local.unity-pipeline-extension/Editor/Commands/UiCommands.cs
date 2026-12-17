using Unity.Pipeline.Commands;

namespace Upe
{
    internal static partial class UiCommands
    {
        private const string Group = "upe.ui";
        private static readonly ElementCatalog Catalog = new();

        [CliGroupCommand(Group, "Query controls in a window.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Query(CommandContext cmd,
            [CliArg("window-id", "Window ID", Required = true)] string windowId,
            [CliArg("selector", "Element selector", Required = true)] string selector) =>
            WindowCommands.Run(cmd, () => Catalog.Query(windowId, selector));

        [CliGroupCommand(Group, "Set a control value.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Set(CommandContext cmd,
            [CliArg("window-id", "Window ID", Required = true)] string windowId,
            [CliArg("element-id", "Single-use element ID", Required = true)] string elementId,
            [CliArg("value", "New value", Required = true)] string value) =>
            WindowCommands.Run(cmd, () => Catalog.Set(windowId, elementId, value));

        [CliGroupCommand(Group, "Submit a button once.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Click(CommandContext cmd,
            [CliArg("window-id", "Window ID", Required = true)] string windowId,
            [CliArg("element-id", "Single-use element ID", Required = true)] string elementId) =>
            WindowCommands.Run(cmd, () => Catalog.Click(windowId, elementId));
    }
}
