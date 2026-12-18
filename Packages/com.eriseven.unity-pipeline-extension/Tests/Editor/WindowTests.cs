using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Upe.Tests
{
    public sealed class WindowTests
    {
        [Test]
        public void EnumerationPreservesIdentityAndDoesNotCreateWindows()
        {
            string first;
            using (var pair = new Pair())
            {
                first = WindowCatalog.Id(pair.Target);
                var before = Resources.FindObjectsOfTypeAll<EditorWindow>();
                WindowCatalog.Snapshot();
                CollectionAssert.AreEquivalent(before, Resources.FindObjectsOfTypeAll<EditorWindow>());
                Assert.AreSame(pair.Target, WindowCatalog.Resolve(first));
                Assert.AreNotEqual(first, WindowCatalog.Id(pair.Control));
            }
            Assert.Throws<Rejection>(() => WindowCatalog.Resolve(first));
        }
    }
}
