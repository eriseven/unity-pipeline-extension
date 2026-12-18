using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine.UIElements;

namespace Upe
{
    internal sealed class ElementInfo
    {
        public string elementId, parentId, name, type, text;
        public string[] classes;
        public object bounds;
        public object value;
        public bool enabled, visible;
        public string[] actions;
    }

    internal sealed class QueryResult
    {
        public int schemaVersion = 1;
        public string status = "ok", session = WindowCatalog.Session, sampledAtUtc = DateTime.UtcNow.ToString("O");
        public string windowId;
        public bool truncated;
        public ElementInfo[] matches;
    }

    internal sealed class TreeResult
    {
        public int schemaVersion = 1;
        public string status = "ok", session = WindowCatalog.Session, sampledAtUtc = DateTime.UtcNow.ToString("O");
        public string windowId;
        public bool truncated;
        public ElementInfo[] nodes;
    }

    internal sealed partial class ElementCatalog
    {
        private sealed class Lease
        {
            internal string Window, Selector;
            internal WeakReference<VisualElement>[] Path;
            internal double Expires;
            internal string Binding;
            internal WeakReference<object> Source;
        }

        private readonly Func<double> clock;
        private readonly Dictionary<string, Lease> leases = new();
        internal ElementCatalog(Func<double> clock = null)
        {
            this.clock = clock ?? (() => EditorApplication.timeSinceStartup);
        }

        private static IEnumerable<VisualElement> Path(VisualElement e)
        {
            for (; e != null; e = e.hierarchy.parent) yield return e;
        }

        private static bool Protected(VisualElement e) =>
            Path(e).Any(p => p is TextField f && f.isPasswordField);

        private static bool Visible(VisualElement e) =>
            e.panel != null && e.visible && Path(e).All(p =>
                p.resolvedStyle.display != DisplayStyle.None && p.style.display.value != DisplayStyle.None &&
                p.resolvedStyle.opacity > 0);

        private static bool Writable(VisualElement e) => Visible(e) && e.enabledInHierarchy &&
            !Protected(e) && !Path(e).Any(p => p is BaseVerticalCollectionView);

        private static VisualElement Root(string id)
        {
            var root = WindowCatalog.Resolve(id).rootVisualElement;
            if (root?.panel == null) throw new Rejection("DETACHED_WINDOW");
            return root;
        }

        private void Prune()
        {
            var now = clock();
            foreach (var key in leases.Where(x => x.Value.Expires <= now).Select(x => x.Key).ToArray())
                leases.Remove(key);
            foreach (var key in leases.Keys.Take(Math.Max(0, leases.Count - 3500)).ToArray())
                leases.Remove(key);
        }

        internal static object Bounds(VisualElement e)
        {
            var b = e.worldBound;
            if (!float.IsFinite(b.x + b.y + b.width + b.height)) return null;
            return new { b.x, b.y, b.width, b.height };
        }

        internal TreeResult Tree(string id, string rootId = null)
        {
            Prune();
            var root = string.IsNullOrEmpty(rootId) ? Root(id) : Lookup(id, rootId, false);
            var nodes = new List<ElementInfo>();
            bool truncated = false;
            void Visit(VisualElement e, string parentId, int depth)
            {
                var item = Describe(e, id, null, false);
                item.parentId = parentId;
                nodes.Add(item);
                if (e is IMGUIContainer || Protected(e)) return;
                for (int i = 0; i < e.hierarchy.childCount; i++)
                {
                    if (nodes.Count >= 500 || depth == 12) { truncated = true; break; }
                    Visit(e.hierarchy[i], item.elementId, depth + 1);
                }
            }
            Visit(root, null, 0);
            return new TreeResult { windowId = id, nodes = nodes.ToArray(), truncated = truncated };
        }

        internal QueryResult Query(string id, string selector)
        {
            Prune();
            var elements = Selector.Find(Root(id), selector);
            var result = new QueryResult { windowId = id, truncated = elements.Count > 500 };
            result.matches = elements.Take(500).Select(e => Describe(e, id, selector, elements.Count == 1)).ToArray();
            return result;
        }

        private static object BindingIdentity(VisualElement e)
        {
#if UNITY_6000_0_OR_NEWER
            return e.dataSource;
#else
            // Unity 2022.3 exposes the binding instance but no VisualElement.dataSource.
            return (e as IBindable)?.binding;
#endif
        }

        private ElementInfo Describe(VisualElement e, string windowId, string selector, bool unique)
        {
            var key = "e_" + Guid.NewGuid().ToString("N");
            var allowed = unique && Writable(e);
            var actions = new List<string>();
            if (allowed && e is Button) actions.Add("click");
            if (allowed && e is TextField f && !f.isReadOnly && !f.isDelayed) actions.Add("set");
            if (allowed && e is Toggle) actions.Add("set");
            if (allowed && e is DropdownField) actions.Add("select");
            if (allowed && e is ScrollView) actions.Add("scroll");
            if (unique || selector == null)
            {
                var source = BindingIdentity(e);
                leases[key] = new Lease
                {
                    Window = windowId, Selector = selector, Expires = clock() + 30,
                    Binding = (e as IBindable)?.bindingPath,
                    Source = source == null ? null : new WeakReference<object>(source),
                    Path = Path(e).Select(x => new WeakReference<VisualElement>(x)).ToArray()
                };
            }
            var secret = Protected(e);
            return new ElementInfo
            {
                elementId = key, name = e.name, type = e.GetType().Name, enabled = e.enabledInHierarchy,
                classes = e.GetClasses().ToArray(), bounds = Bounds(e),
                visible = Visible(e), actions = actions.ToArray(), text = secret ? null : (e as TextElement)?.text,
                value = secret ? null : ReadValue(e)
            };
        }

        private static object ReadValue(VisualElement e) => e switch
        {
            TextField field => field.value,
            Toggle toggle => toggle.value,
            DropdownField drop => drop.value,
            ScrollView scroll => scroll.scrollOffset.y,
            _ => null
        };

        private VisualElement Lookup(string id, string key, bool write)
        {
            if (string.IsNullOrEmpty(key) || !leases.TryGetValue(key, out var lease) || id != lease.Window ||
                clock() >= lease.Expires || !lease.Path[0].TryGetTarget(out var e))
                throw new Rejection("STALE_ELEMENT");
            var root = Root(id);
            var chain = Path(e).ToArray();
            if (!chain.Contains(root) || chain.Length != lease.Path.Length ||
                chain.Where((node, i) => !lease.Path[i].TryGetTarget(out var old) || node != old).Any())
                throw new Rejection("STALE_ELEMENT");
            if (!write) return e;
            var currentSource = BindingIdentity(e);
            if (lease.Selector == null || (e as IBindable)?.bindingPath != lease.Binding ||
                (lease.Source == null ? currentSource != null :
                 !lease.Source.TryGetTarget(out var source) || !ReferenceEquals(source, currentSource)))
                throw new Rejection("STALE_ELEMENT");
            var matches = Selector.Find(root, lease.Selector);
            if (matches.Count != 1 || matches[0] != e) throw new Rejection("STALE_ELEMENT");
            if (!Writable(e)) throw new Rejection("ELEMENT_UNAVAILABLE");
            leases.Remove(key);
            return e;
        }

        internal object Set(string windowId, string elementId, string value)
        {
            var control = Lookup(windowId, elementId, true);
            object expected;
            if (control is TextField field && !field.isReadOnly && !field.isDelayed)
            {
                expected = value;
                field.value = value;
            }
            else if (control is Toggle toggle && bool.TryParse(value, out var state))
            {
                expected = state;
                toggle.value = state;
            }
            else throw new Rejection("UNSUPPORTED");
            var actual = Protected(control) ? null : ReadValue(control);
            var verified = Equals(actual, expected);
            return new { schemaVersion = 1, status = verified ? "verified" : "unknown",
                windowId, elementId, dispatched = true, verified, value = actual };
        }

        internal object Select(string windowId, string elementId, string option)
        {
            if (!(Lookup(windowId, elementId, true) is DropdownField drop) ||
                drop.choices.Count(c => c == option) != 1) throw new Rejection("INVALID_OPTION");
            var index = drop.choices.IndexOf(option);
            drop.index = index;
            var verified = drop.index == index && drop.value == option;
            return new { schemaVersion = 1, status = verified ? "verified" : "unknown",
                windowId, elementId, dispatched = true, verified, drop.value, drop.index };
        }

        internal object Scroll(string windowId, string elementId, float y)
        {
            if (!(Lookup(windowId, elementId, true) is ScrollView view) || !float.IsFinite(y) ||
                y < 0 || y > view.verticalScroller.highValue) throw new Rejection("INVALID_OFFSET");
            foreach (var key in leases.Where(item => item.Value.Window == windowId).Select(item => item.Key).ToArray())
                leases.Remove(key);
            view.scrollOffset = new UnityEngine.Vector2(view.scrollOffset.x, y);
            return new { schemaVersion = 1, status = "dispatched", windowId, elementId,
                dispatched = true, verified = false, y = view.scrollOffset.y };
        }

        internal object Click(string windowId, string elementId)
        {
            if (!(Lookup(windowId, elementId, true) is Button button))
                throw new Rejection("UNSUPPORTED");
            // Let the control handle submit. Never invoke its delegates or synthesize a second click.
            using (var evt = NavigationSubmitEvent.GetPooled())
            {
                evt.target = button;
                button.SendEvent(evt);
            }
            return new { schemaVersion = 1, status = "dispatched", windowId, elementId,
                dispatched = true, verified = false };
        }
    }
}
