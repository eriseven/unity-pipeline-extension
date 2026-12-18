using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Upe
{
    public interface ISafeClose { }

    internal static partial class WindowCatalog
    {
        internal static object Inspect(string windowId)
        {
            var w = Resolve(windowId);
            var root = w.rootVisualElement;
            var p = w.position;
            var attached = root.panel != null;
            var mixed = Selector.Walk(root).Any(e => e is IMGUIContainer);
            return new
            {
                schemaVersion = 1, session = Session, sampledAtUtc = DateTime.UtcNow.ToString("O"),
                status = "ok", windowId, title = w.titleContent?.text, type = w.GetType().FullName,
                position = new { p.x, p.y, p.width, p.height }, content = ElementCatalog.Bounds(root),
                scale = EditorGUIUtility.pixelsPerPoint, attached, focused = w.hasFocus,
                docked = w.docked, ui = mixed ? "contains-imgui" : "ui-toolkit",
                actions = new[] { "focus", attached ? "tree" : null,
                    w is ISafeClose && !w.hasUnsavedChanges ? "close" : null }.Where(s => s != null).ToArray()
            };
        }

        internal static object Focus(string windowId)
        {
            var w = Resolve(windowId);
            w.Focus();
            var verified = EditorWindow.focusedWindow == w;
            return new { schemaVersion = 1, status = verified ? "verified" : "unknown", dispatched = true, verified };
        }

        internal static object Close(string windowId)
        {
            var w = Resolve(windowId);
            if (!(w is ISafeClose) || w.hasUnsavedChanges) throw new Rejection("UNSUPPORTED");
            w.Close();
            var verified = !Resources.FindObjectsOfTypeAll<EditorWindow>().Any(item => ReferenceEquals(item, w));
            return new { schemaVersion = 1, status = verified ? "verified" : "unknown", dispatched = true, verified };
        }
    }
}
