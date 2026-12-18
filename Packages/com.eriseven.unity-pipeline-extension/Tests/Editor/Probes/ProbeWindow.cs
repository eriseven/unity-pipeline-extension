using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Upe.Tests
{
    internal sealed partial class ProbeWindow : EditorWindow
    {
        internal int Count { get; private set; }
        internal int Changes { get; private set; }
        internal Action AfterSubmit;
        internal TextField Input;
        internal Label Submitted;

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            Input = new TextField("Output") { name = "output-path" };
            Input.RegisterValueChangedCallback(_ => Changes++);
            var count = new Label("0") { name = "apply-count" };
            Submitted = new Label("") { name = "applied-value" };
            void Submit()
            {
                count.text = (++Count).ToString();
                Submitted.text = Input.value;
                AfterSubmit?.Invoke();
            }
            root.Add(Input);
            root.Add(new Button(Submit) { name = "apply", text = "Apply" });
            root.Add(count);
            root.Add(Submitted);
            var disabled = new Button(Submit) { name = "disabled", text = "Disabled" };
            disabled.SetEnabled(false);
            root.Add(disabled);
            var hidden = new Button(Submit) { name = "hidden", text = "Hidden" };
            hidden.style.display = DisplayStyle.None;
            root.Add(hidden);
            for (var i = 0; i < 2; i++)
                root.Add(new Button(Submit) { name = "duplicate", text = "Duplicate" });
            Extend(root);
        }

        partial void Extend(VisualElement root);

        internal static ProbeWindow Open(float x)
        {
            var w = CreateInstance<ProbeWindow>();
            w.titleContent = new GUIContent("UPE Probe");
            w.position = new Rect(x, 90, 360, 520);
            w.ShowUtility();
            return w;
        }
    }

    internal sealed class Pair : IDisposable
    {
        internal readonly string Id = Guid.NewGuid().ToString("N");
        internal readonly ProbeWindow Target;
        internal readonly ProbeWindow Control;

        internal Pair()
        {
            Target = ProbeWindow.Open(80);
            try { Control = ProbeWindow.Open(480); }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            if (Target) Target.Close();
            if (Control) Control.Close();
        }
    }

    public sealed class FixtureTests
    {
        [Test]
        public void OpensAndClosesTwoIndependentWindows()
        {
            var pair = new Pair();
            using (pair)
            {
                Assert.AreNotSame(pair.Target, pair.Control);
                Assert.AreEqual(pair.Target.titleContent.text, pair.Control.titleContent.text);
                Assert.NotNull(pair.Target.rootVisualElement.panel);
                Assert.NotNull(pair.Control.rootVisualElement.panel);
                Assert.AreEqual(2, pair.Target.rootVisualElement.Query<Button>("duplicate").ToList().Count);
                pair.Target.Input.value = "Probe";
                Assert.AreEqual(1, pair.Target.Changes);
                Assert.IsEmpty(pair.Control.Input.value);
            }
            Assert.IsFalse(pair.Target || pair.Control);
        }
    }
}
