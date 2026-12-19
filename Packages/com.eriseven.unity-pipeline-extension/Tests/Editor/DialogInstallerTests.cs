#if UNITY_EDITOR_WIN
using System;
using System.IO;
using NUnit.Framework;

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

        [TearDown]
        public void TearDown() => Directory.Delete(temp, true);

        [Test]
        public void InstallAndReplaceOnlyKnownFiles()
        {
            var first = installer.CheckBundle();
            Assert.IsNull(installer.InstalledDigest());
            installer.Install(first, null);
            Assert.AreEqual(first, installer.InstalledDigest());
            StringAssert.Contains("User''s Tools", installer.DoctorCommand);
            Assert.Throws<IOException>(() => installer.Install(first, null));
            WriteBundle("version 2");
            var second = installer.CheckBundle();
            installer.Install(second, first);
            Assert.AreEqual(second, installer.InstalledDigest());
            Assert.Throws<IOException>(() => installer.Install(second, first));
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
        }
    }
}
#endif
