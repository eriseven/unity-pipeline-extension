using NUnit.Framework;
using UnityEngine.UIElements;

namespace Upe.Tests
{
    public sealed class ElementTests
    {
        private Pair pair;
        private string window;
        private ElementCatalog catalog;

        [SetUp]
        public void SetUp()
        {
            pair = new Pair();
            window = WindowCatalog.Id(pair.Target);
            catalog = new ElementCatalog();
        }

        [TearDown]
        public void TearDown() => pair.Dispose();

        private string Find(string name) => catalog.Query(window, "#" + name).matches[0].elementId;

        [Test]
        public void QueriesAreScopedAndAmbiguityDoesNotWrite()
        {
            Assert.AreEqual(0, catalog.Query(window, "#missing").matches.Length);
            Assert.AreEqual(1, catalog.Query(window, "#apply").matches.Length);
            var duplicates = catalog.Query(window, "#duplicate").matches;
            Assert.AreEqual(2, duplicates.Length);
            Assert.Throws<Rejection>(() => catalog.Click(window, duplicates[0].elementId));
            Assert.Throws<Rejection>(() => catalog.Click(window, "#apply"));
            Assert.AreEqual(0, pair.Target.Count);
        }

        [Test]
        public void StaleOrInaccessibleElementsAreRejected()
        {
            var now = 0d;
            catalog = new ElementCatalog(() => now);
            var button = Find("apply");
            Assert.Throws<Rejection>(() => catalog.Click(WindowCatalog.Id(pair.Control), button));
            now = 31;
            Assert.Throws<Rejection>(() => catalog.Click(window, button));
            foreach (var name in new[] { "disabled", "hidden" })
            {
                var id = Find(name);
                Assert.Throws<Rejection>(() => catalog.Click(window, id));
            }
            var stale = Find("apply");
            pair.Target.rootVisualElement.Q<Button>("apply").RemoveFromHierarchy();
            Assert.Throws<Rejection>(() => catalog.Click(window, stale));
            Assert.AreEqual(0, pair.Target.Count);
            Assert.AreEqual(0, pair.Control.Count);
        }

        [Test]
        public void ActualButtonReceivesOneSubmit()
        {
            catalog.Set(window, Find("output-path"), "Probe");
            var button = Find("apply");
            catalog.Click(window, button);
            Assert.Throws<Rejection>(() => catalog.Click(window, button));
            Assert.AreEqual(1, pair.Target.Changes);
            Assert.AreEqual("Probe", pair.Target.Submitted.text);
            Assert.AreEqual(1, pair.Target.Count);
            Assert.IsEmpty(pair.Control.Input.value);
            Assert.AreEqual(0, pair.Control.Count);
        }
    }
}
