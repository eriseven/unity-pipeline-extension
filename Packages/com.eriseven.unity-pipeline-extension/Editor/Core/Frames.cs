using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Upe
{
    // Explicit adapters expose a known safe action and a monotonic layout/visibility revision.
    public interface IImguiTarget
    {
        int Revision { get; }
        int ActivationCount { get; }
        float PixelScale { get; }
        float Zoom { get; }
        Rect ActionBounds { get; }
    }

    internal sealed class Frame
    {
        public int schemaVersion = 1;
        public string status = "ok", session = WindowCatalog.Session, sampledAtUtc = DateTime.UtcNow.ToString("O");
        public string frameId = "f_" + Guid.NewGuid().ToString("N"), windowId;
        public float width, height, pixelScale, zoom;
        public int pixelWidth, pixelHeight;
        public object actionBounds;
        internal Rect Position, Hit;
        internal string Title;
        internal int Revision;
        internal double Deadline;
    }

    internal static class Frames
    {
        private static readonly Dictionary<string, Frame> Latest = new();

        internal static Frame Snapshot(string windowId)
        {
            var window = WindowCatalog.Resolve(windowId);
            if (!(window is IImguiTarget adapter) || window != EditorWindow.focusedWindow ||
                !float.IsFinite(adapter.PixelScale) || adapter.PixelScale <= 0 ||
                !float.IsFinite(adapter.Zoom) || adapter.Zoom <= 0)
                throw new Rejection("UNAVAILABLE_FRAME");
            var position = window.position;
            var bounds = adapter.ActionBounds;
            var frame = new Frame
            {
                windowId = windowId, Position = position, Hit = bounds, Title = window.titleContent.text,
                Revision = adapter.Revision, Deadline = EditorApplication.timeSinceStartup + 10,
                width = position.width, height = position.height, zoom = adapter.Zoom, pixelScale = adapter.PixelScale,
                pixelWidth = Mathf.RoundToInt(position.width * adapter.PixelScale),
                pixelHeight = Mathf.RoundToInt(position.height * adapter.PixelScale),
                actionBounds = new { bounds.x, bounds.y, bounds.width, bounds.height }
            };
            if (Latest.Count > 128) Latest.Clear();
            Latest[windowId] = frame;
            return frame;
        }

        internal static object Click(string windowId, string frameId, float x, float y)
        {
            if (!Latest.TryGetValue(windowId, out var frame) || frame.frameId != frameId)
                throw new Rejection("STALE_FRAME");
            Latest.Remove(windowId);
            var window = WindowCatalog.Resolve(windowId);
            if (!(window is IImguiTarget adapter) || EditorApplication.timeSinceStartup >= frame.Deadline ||
                window != EditorWindow.focusedWindow || frame.Title != window.titleContent.text ||
                adapter.Revision != frame.Revision || frame.Position != window.position ||
                frame.pixelScale != adapter.PixelScale || frame.zoom != adapter.Zoom || frame.Hit != adapter.ActionBounds)
                throw new Rejection("STALE_FRAME");

            var point = new Vector2(x, y);
            if (!new Rect(0, 0, frame.width, frame.height).Contains(point) || !frame.Hit.Contains(point))
                throw new Rejection("OUT_OF_BOUNDS");
            var before = adapter.ActivationCount;
            foreach (var type in new[] {EventType.MouseDown, EventType.MouseUp})
                window.SendEvent(new Event { type = type, mousePosition = point, button = 0, clickCount = 1 });
            var verified = adapter.ActivationCount == before + 1;
            return new { schemaVersion = 1, status = verified ? "verified" : "unknown",
                dispatched = true, verified, windowId, frameId };
        }
    }
}
