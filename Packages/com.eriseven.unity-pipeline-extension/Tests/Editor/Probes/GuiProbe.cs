using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Upe.Tests
{
    internal sealed class GuiProbe : EditorWindow, IImguiTarget, ISafeClose
    {
        private static readonly Rect LocalButton = new(20, 30, 90, 22);
        public int Revision { get; private set; }
        public int ActivationCount { get; private set; }
        public float PixelScale { get; private set; }
        public float Zoom { get; private set; }
        public Rect ActionBounds => new(LocalButton.position * Zoom, LocalButton.size * Zoom);

        internal static GuiProbe Open(float zoom)
        {
            var window = CreateInstance<GuiProbe>();
            window.titleContent = new GUIContent("IMGUI Probe");
            window.position = new Rect(120, 120, 340, 220);
            window.Zoom = zoom;
            window.ShowUtility();
            window.Focus();
            return window;
        }

        private void OnLostFocus() => Revision++;
        private void OnGUI()
        {
            PixelScale = EditorGUIUtility.pixelsPerPoint;
            var old = GUI.matrix;
            try
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(Zoom, Zoom, 1));
                if (GUI.Button(LocalButton, "Apply")) ActivationCount++;
            }
            finally { GUI.matrix = old; }
        }
    }

    public sealed class GuiTests
    {
        [TestCase(1f)]
        [TestCase(2f)]
        public void ScaleAndFrame(float zoom)
        {
            var window = GuiProbe.Open(zoom);
            try
            {
                var id = WindowCatalog.Id(window);
                window.SendEvent(new Event { type = EventType.Layout });
                var frame = Frames.Snapshot(id);
                Assert.AreEqual(zoom, frame.zoom);
                var x = 60 * zoom;
                var y = 40 * zoom;
                Frames.Click(id, frame.frameId, x, y);
                Assert.AreEqual(1, window.ActivationCount);
                Assert.Throws<Rejection>(() => Frames.Click(id, frame.frameId, x, y));
                frame = Frames.Snapshot(id);
                Assert.Throws<Rejection>(() => Frames.Click(id, frame.frameId, -1, 0));
                frame = Frames.Snapshot(id);
                window.position = new Rect(120, 120, 450, 240);
                Assert.Throws<Rejection>(() => Frames.Click(id, frame.frameId, x, y));
                frame = Frames.Snapshot(id);
                var other = ProbeWindow.Open(500);
                try
                {
                    other.Focus();
                    Assert.Throws<Rejection>(() => Frames.Click(id, frame.frameId, x, y));
                }
                finally { other.Close(); }
                Assert.AreEqual(1, window.ActivationCount);
            }
            finally { window.Close(); }
        }
    }
}
