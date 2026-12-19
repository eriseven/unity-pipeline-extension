#if UNITY_EDITOR_WIN
using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor.PackageManager;

namespace Upe
{
    internal sealed class DialogInstaller
    {
        internal const string FileName = "unity-dialog.exe";
        internal readonly string Source;
        internal readonly string Destination;

        private static string PackageRoot()
        {
            var package = PackageInfo.FindForAssembly(typeof(DialogInstaller).Assembly);
            if (package == null) throw new InvalidOperationException("Cannot find the installed UPM package.");
            return package.resolvedPath;
        }

        internal static DialogInstaller ForCurrentUser()
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) throw new InvalidOperationException("Local AppData is unavailable.");
            return new DialogInstaller(Path.Combine(PackageRoot(), "Tools~", "win-x64"),
                Path.Combine(local, "UnityPipelineExtension", "bin"));
        }

        internal static DialogInstaller ForAgentSkill(string profile)
        {
            if (string.IsNullOrEmpty(profile) || !Path.IsPathRooted(profile))
                throw new InvalidOperationException("The user profile is unavailable.");
            return new DialogInstaller(Path.Combine(PackageRoot(), "Skills~", "unity-dialog"),
                Path.Combine(profile, ".agents", "skills", "unity-dialog"), "SKILL.md");
        }

        internal DialogInstaller(string bundle, string directory)
            : this(bundle, directory, FileName) { }

        private DialogInstaller(string bundle, string directory, string fileName)
        {
            Source = Path.Combine(bundle, fileName);
            Destination = Path.Combine(directory, fileName);
        }

        internal static string Digest(string path)
        {
            using var sha = SHA256.Create();
            using var file = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
        }

        internal string CheckBundle()
        {
            if (!File.Exists(Source) || !File.Exists(Source + ".sha256"))
                throw new FileNotFoundException("The bundled tool is missing. Reinstall Unity Pipeline Extension.");
            var expected = File.ReadAllText(Source + ".sha256").Trim();
            if (!Digest(Source).Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The bundled tool failed SHA-256 verification. Reinstall the package.");
            return expected.ToUpperInvariant();
        }

        internal string InstalledDigest() => File.Exists(Destination) ? Digest(Destination) : null;

        // Only replace the exact file the user saw when confirming the update.
        internal void Install(string expected, string previous)
        {
            var directory = Path.GetDirectoryName(Destination);
            Directory.CreateDirectory(directory);
            var temp = Path.Combine(directory, Path.GetRandomFileName());
            try
            {
                File.Copy(Source, temp);
                if (Digest(temp) != expected)
                    throw new InvalidDataException("Copy failed SHA-256 verification. No changes made.");
                if (previous == null)
                    File.Move(temp, Destination);
                else
                {
                    if (InstalledDigest() != previous)
                        throw new IOException("The installed file changed. Refresh and try again.");
                    File.Replace(temp, Destination, null);
                }
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        internal string DoctorCommand => "& '" + Destination.Replace("'", "''") + "' doctor --json";
    }
}
#endif
