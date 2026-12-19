#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
using System;
using System.IO;
using NUnit.Framework;
#if UNITY_EDITOR_OSX
using UnityEngine.UIElements;
#endif

namespace Upe.Tests
{
    public sealed class DialogInstallerTests
    {
        private string temp;
        private DialogInstaller installer;

        [SetUp]
        public void SetUp()
        {
            temp = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Upe-" + Guid.NewGuid().ToString("N"))).FullName;
            installer = new DialogInstaller(temp, Path.Combine(temp, "User's Tools"));
            WriteBundle("version 1");
        }

        private void WriteBundle(string value)
        {
            File.WriteAllText(installer.Source, value);
            File.WriteAllText(installer.Source + ".sha256", DialogInstaller.Digest(installer.Source));
        }

#if UNITY_EDITOR_OSX
        [TestCase(true)]
        [TestCase(false)]
        public void MacGuideSeparatesFirstLaunchFromAccessibility(bool chinese)
        {
            var guide = DialogSetupWindow.MacSecurityGuide(chinese);
            var warning = guide.Q<Label>("mac-integrity").text;
            StringAssert.Contains("SHA-256", warning);
            StringAssert.Contains(chinese ? "停止运行" : "Stop", warning);
            StringAssert.Contains(chinese ? "仍要打开" : "Open Anyway", guide.Q<Label>("mac-gatekeeper").text);
            var access = guide.Q<Label>("mac-accessibility").text;
            StringAssert.Contains("ACCESS_DENIED", access);
            StringAssert.Contains(chinese ? "辅助功能" : "Accessibility", access);
            Assert.AreEqual(chinese ? "English" : "简体中文", guide.Q<Button>("mac-security-language").text);
        }
#endif

        [TearDown]
        public void TearDown() => Directory.Delete(temp, true);

        [Test]
        public void InstallAndReplaceOnlyKnownFiles()
        {
            var first = installer.CheckBundle();
            Assert.IsNull(installer.InstalledDigest());
            installer.Install(first, null);
            Assert.AreEqual(first, installer.InstalledDigest());
#if UNITY_EDITOR_OSX
            StringAssert.Contains("User'\\''s Tools", installer.DoctorCommand);
            Assert.IsTrue(installer.Executable);
#else
            StringAssert.Contains("User''s Tools", installer.DoctorCommand);
#endif
            Assert.Throws<IOException>(() => installer.Install(first, null));
            WriteBundle("version 2");
            var second = installer.CheckBundle();
            installer.Install(second, first);
            Assert.AreEqual(second, installer.InstalledDigest());
            Assert.Throws<IOException>(() => installer.Install(second, first));
            Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(installer.Destination)).Length);
        }

        [Test]
        public void ChangedExecutableSurvivesStaleConfirmation()
        {
            var first = installer.CheckBundle();
            installer.Install(first, null);
            WriteBundle("version 2");
            var next = installer.CheckBundle();
            File.WriteAllText(installer.Destination, "local edits");
            Assert.Throws<IOException>(() => installer.Install(next, first));
            Assert.AreEqual("local edits", File.ReadAllText(installer.Destination));
            CollectionAssert.AreEqual(new[] { installer.Destination },
                Directory.GetFiles(Path.GetDirectoryName(installer.Destination)));
        }

#if UNITY_EDITOR_WIN
        [Test]
        public void ReadSharedLockProtectsExecutableUntilNewUpgrade()
        {
            var first = installer.CheckBundle();
            installer.Install(first, null);
            WriteBundle("version 2");
            var next = installer.CheckBundle();
            using (File.OpenRead(installer.Destination))
            {
                Assert.AreEqual(first, installer.InstalledDigest());
                Assert.Catch<IOException>(() => installer.Install(next, first));
                Assert.AreEqual(first, installer.InstalledDigest());
                CollectionAssert.AreEqual(new[] { installer.Destination },
                    Directory.GetFiles(Path.GetDirectoryName(installer.Destination)));
            }
            installer.Install(installer.CheckBundle(), installer.InstalledDigest());
            Assert.AreEqual(next, installer.InstalledDigest());
        }
#endif

        [Test]
        public void MissingOrInvalidChecksumAndMissingSourcePreserveInstallation()
        {
            var first = installer.CheckBundle();
            installer.Install(first, null);
            WriteBundle("version 2");
            var second = installer.CheckBundle();
            var checksum = installer.Source + ".sha256";
            File.WriteAllText(checksum, first);
            Assert.Throws<InvalidDataException>(() => installer.CheckBundle());
            File.Delete(checksum);
            Assert.Throws<FileNotFoundException>(() => installer.CheckBundle());
            File.Delete(installer.Source);
            Assert.Throws<FileNotFoundException>(() => installer.Install(second, first));
            Assert.AreEqual(first, installer.InstalledDigest());
            Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(installer.Destination)).Length);
        }

        [Test]
        public void CorruptBundleCannotReplaceExistingFile()
        {
            var first = installer.CheckBundle();
            installer.Install(first, null);
            WriteBundle("version 2");
            var second = installer.CheckBundle();
            File.AppendAllText(installer.Source, "changed");
            Assert.Throws<InvalidDataException>(() => installer.CheckBundle());
            Assert.Throws<InvalidDataException>(() => installer.Install(second, first));
            Assert.AreEqual(first, installer.InstalledDigest());
        }

        [Test]
        public void SkillIsOptInAndPreservesChangesMadeAfterInspection()
        {
            var skill = DialogInstaller.ForAgentSkill(temp);
            Assert.AreEqual(Path.Combine(temp, ".agents", "skills", "unity-dialog", "SKILL.md"), skill.Destination);
            Assert.IsNull(skill.InstalledDigest());
            var expected = DialogInstaller.Digest(skill.Source);
            skill.Install(expected, null);
            Assert.AreEqual(expected, skill.InstalledDigest());
            Assert.IsNull(installer.InstalledDigest());
            File.WriteAllText(skill.Destination, "local edits");
            Assert.Throws<IOException>(() => skill.Install(expected, expected));
            Assert.AreEqual("local edits", File.ReadAllText(skill.Destination));
            skill.Install(expected, skill.InstalledDigest());
            Assert.AreEqual(expected, skill.InstalledDigest());
        }

        [Test]
        public void ActualPackagePayloadInstallsOfflineInTemporaryDirectory()
        {
            var package = DialogInstaller.ForCurrentUser();
            var test = new DialogInstaller(Path.GetDirectoryName(package.Source), temp + "/offline");
            var hash = test.CheckBundle();
            test.Install(hash, null);
            Assert.AreEqual(hash, test.InstalledDigest());
            Assert.IsTrue(test.Executable);
#if UNITY_EDITOR_OSX
            StringAssert.EndsWith("/Library/Application Support/UnityPipelineExtension/bin/unity-dialog", package.Destination);
            StringAssert.EndsWith("/Tools~/osx-arm64/unity-dialog", package.Source);
#endif
        }
    }
}
#endif
