using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Upe.Tests
{
    internal sealed partial class ProbeWindow : ISafeClose
    {
        internal bool ToggleState;
        internal string Selected;
        internal ListView Rows;

        partial void Extend(VisualElement root)
        {
            var controls = new VisualElement { name = "options" };
            controls.AddToClassList("options-panel");
            root.Add(controls);
            var toggle = new Toggle("Enabled") { name = "enabled" };
            toggle.RegisterValueChangedCallback(e => ToggleState = e.newValue);
            controls.Add(toggle);
            var choice = new DropdownField("Platform", new() { "Desktop", "Mobile" }, 0) { name = "platform" };
            choice.RegisterValueChangedCallback(e => Selected = e.newValue);
            controls.Add(choice);
            controls.Add(new TextField("Secret") { name = "secret", isPasswordField = true, value = "NeverExport" });
            controls.Add(new IMGUIContainer(() => GUILayout.Label("IMGUI probe")) { name = "immediate" });
            var scroll = new ScrollView { name = "scroll", style = { height = 46 } };
            scroll.Add(new Label("Tall") { style = { height = 480 } });
            root.Add(scroll);
            Rows = new ListView(Enumerable.Range(0, 100).ToList(), 20, () => new Button(),
                (row, i) => { row.name = "row-" + i; ((Button)row).text = i.ToString(); })
                { name = "rows", style = { height = 60 } };
            root.Add(Rows);
        }
    }

    public sealed class ExtendedTests
    {
        private Pair pair;
        private string window;
        private ElementCatalog catalog;
        [SetUp]
        public void Before()
        {
            pair = new Pair();
            window = WindowCatalog.Id(pair.Target);
            catalog = new ElementCatalog();
        }
        [TearDown]
        public void After() => pair.Dispose();
        private string One(string name) => catalog.Query(window, name).matches.Single().elementId;

        [Test]
        public void TypedActionsAndSelectors()
        {
            catalog.Set(window, One(".options-panel > Toggle"), "true");
            Assert.IsTrue(pair.Target.ToggleState);
            catalog.Select(window, One("#options DropdownField"), "Mobile");
            Assert.AreEqual("Mobile", pair.Target.Selected);
            Assert.Throws<Rejection>(() => catalog.Select(window, One("#platform"), "Unknown"));
            Assert.Throws<Rejection>(() => catalog.Query(window, "Button:disabled"));
            Assert.Throws<Rejection>(() => catalog.Set(window, One("#secret"), "unsafe"));
            Assert.IsNull(catalog.Query(window, "#secret").matches[0].value);
        }

        [Test]
        public void MixedBoundedTraversalAndMaskedDescendants()
        {
            var tree = catalog.Tree(window);
            Assert.IsTrue(tree.nodes.Any(n => n.name == "immediate" && n.type == "IMGUIContainer"));
            Assert.IsFalse(tree.nodes.Any(n => n.text == "NeverExport" || n.value as string == "NeverExport"));
            var root = pair.Target.rootVisualElement;
            var branch = new VisualElement { name = "branch" };
            root.Insert(0, branch);
            for (var i = 0; i < 18; i++) { var child = new VisualElement(); branch.Add(child); branch = child; }
            branch.name = "leaf";
            var limited = catalog.Tree(window);
            Assert.IsTrue(limited.truncated);
            Assert.IsFalse(limited.nodes.Any(n => n.name == "leaf"));
            var tail = catalog.Tree(window, limited.nodes[12].elementId);
            Assert.IsTrue(tail.nodes.Any(n => n.name == "leaf"));
            for (var i = 0; i < 505; i++) root.Add(new Label());
            var large = catalog.Tree(window);
            Assert.AreEqual(500, large.nodes.Length);
            Assert.IsTrue(large.truncated);
        }

        [Test]
        public void VirtualItemsNeverExposeUnstableWrites()
        {
            var button = new Button { name = "reused" };
            pair.Target.Rows.hierarchy.Add(button);
            var id = One("#reused");
            Assert.IsEmpty(catalog.Query(window, "#reused").matches[0].actions);
            button.userData = "different item";
            Assert.Throws<Rejection>(() => catalog.Click(window, id));
        }

        [Test]
        public void NonAdaptedWindowsCannotBeClosed()
        {
            var scene = UnityEditor.SceneView.lastActiveSceneView;
            if (!scene) Assert.Fail("Scene view required for this integration test");
            Assert.Throws<Rejection>(() => WindowCatalog.Close(WindowCatalog.Id(scene)));
            Assert.IsTrue(scene);
        }

        [Test]
        public void AdaptedWindowCanBeFocusedAndClosed()
        {
            WindowCatalog.Focus(window);
            Assert.AreSame(pair.Target, UnityEditor.EditorWindow.focusedWindow);
            WindowCatalog.Close(window);
            Assert.Throws<Rejection>(() => WindowCatalog.Resolve(window));
            Assert.IsTrue(pair.Control);
        }
    }
}
