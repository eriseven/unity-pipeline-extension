using Unity.Pipeline.Commands;

namespace Upe
{
    internal static class ImguiCommands
    {
        [CliGroupCommand("upe.imgui", "Inspect the current layout of a focused adapted IMGUI window.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Snapshot(CommandContext cmd,
            [CliArg("window-id", "Window ID", Required = true)] string windowId) =>
            WindowCommands.Run(cmd, () => Frames.Snapshot(windowId));

        [CliGroupCommand("upe.imgui", "Click once at a verified point in the content area.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Click(CommandContext cmd,
            [CliArg("window-id", "Window ID", Required = true)] string windowId,
            [CliArg("frame-id", "Current frame ID", Required = true)] string frameId,
            [CliArg("x", "Horizontal GUI points", Required = true)] float x,
            [CliArg("y", "Vertical GUI points", Required = true)] float y) =>
            WindowCommands.Run(cmd, () => Frames.Click(windowId, frameId, x, y));
    }
}
