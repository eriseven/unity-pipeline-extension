using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Upe
{
    internal sealed class Rejection : Exception
    {
        internal Rejection(string code) : base(code) { }
    }

    internal static partial class WindowCatalog
    {
        internal static readonly string Session = Guid.NewGuid().ToString("N");

        // Never resolve a recycled instance ID to a different window.
        private static readonly Dictionary<string, WeakReference<EditorWindow>> Windows = new();

        internal static string Id(EditorWindow window)
        {
            foreach (var pair in Windows.ToArray())
            {
                if (!pair.Value.TryGetTarget(out var current) || !current)
                    Windows.Remove(pair.Key);
                else if (ReferenceEquals(window, current))
                    return pair.Key;
            }
            var id = "w_" + Session + "_" + Guid.NewGuid().ToString("N");
            Windows.Add(id, new WeakReference<EditorWindow>(window));
            return id;
        }

        internal static EditorWindow Resolve(string id)
        {
            if (string.IsNullOrEmpty(id) || !Windows.TryGetValue(id, out var slot) ||
                !slot.TryGetTarget(out var target) || !target)
                throw new Rejection("STALE_WINDOW");
            return target;
        }

        internal static object Snapshot()
        {
            var items = Resources.FindObjectsOfTypeAll<EditorWindow>()
                .Where(w => w)
                .Select(w => new
                {
                    windowId = Id(w), type = w.GetType().FullName,
                    title = w.titleContent?.text ?? "",
                    focused = EditorWindow.focusedWindow == w, docked = w.docked,
                    attached = w.rootVisualElement?.panel != null
                }).ToArray();
            return new { schemaVersion = 1, status = "ok", session = Session,
                sampledAtUtc = DateTime.UtcNow.ToString("O"), windows = items };
        }
    }
}
