using System;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;

namespace Upe.Tests
{
    internal sealed class ModalProbe : EditorWindow
    {
        private double deadline;
        internal static bool Running;
        internal static bool Closed;

        public static void Schedule(bool modal)
        {
            if (Running) throw new Rejection("PROBE_BUSY");
            Closed = false;
            Running = true;
            EditorApplication.delayCall += () =>
            {
                var w = CreateInstance<ModalProbe>();
                w.titleContent = new GUIContent("UPE timed probe");
                w.deadline = EditorApplication.timeSinceStartup + (modal ? 14 : 2);
                if (modal) w.ShowModalUtility();
                else w.ShowUtility();
            };
        }

        private void OnGUI()
        {
            GUILayout.Label("Disposable probe. Closes automatically.");
            if (GUILayout.Button("Close") || EditorApplication.timeSinceStartup >= deadline)
            {
                Close();
                GUIUtility.ExitGUI();
            }
            if (Event.current.type == EventType.Repaint) Repaint();
        }

        private void Update()
        {
            if (EditorApplication.timeSinceStartup >= deadline) Close();
            else Repaint();
        }

        private void OnDestroy()
        {
            Running = false;
            Closed = true;
        }
    }

    internal static partial class ProbeCommands
    {
        [CliGroupCommand("upe.probe", "Open a timed window in a test lab.", Effect = CommandEffect.Additive)]
        internal static ExitCode Timed(CommandContext cmd,
            [CliArg("modal", "Show a modal window")] bool modal = false) => WindowCommands.Run(cmd, () =>
        {
            RequireLab();
            ModalProbe.Schedule(modal);
            return new { status = "dispatched" };
        });

        [CliGroupCommand("upe.probe", "Confirm that the timed window closed.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode TimedStatus(CommandContext cmd) => WindowCommands.Run(cmd, () =>
        {
            RequireLab();
            return new { status = "ok", running = ModalProbe.Running, closed = ModalProbe.Closed };
        });

        [CliGroupCommand("upe.probe", "Show an adapted IMGUI test window.", Effect = CommandEffect.Additive)]
        internal static ExitCode Gui(CommandContext cmd,
            [CliArg("zoom", "GUI scale")] float zoom = 1) => WindowCommands.Run(cmd, () =>
        {
            RequireLab();
            if (zoom != 1 && zoom != 2) throw new Rejection("INVALID_SCALE");
            var w = GuiProbe.Open(zoom);
            return new { status = "ok", windowId = WindowCatalog.Id(w) };
        });
    }
}
