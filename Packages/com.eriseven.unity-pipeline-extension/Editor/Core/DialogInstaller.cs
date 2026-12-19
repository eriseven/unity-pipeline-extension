#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
using System;
using System.IO;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using UnityEditor.PackageManager;

namespace Upe
{
    internal sealed class DialogInstaller
    {
#if UNITY_EDITOR_OSX
        internal const string FileName = "unity-dialog";
        internal const string PlatformName = "macOS Apple Silicon";
        internal const string RevealLabel = "Show in Finder";
        internal const string Shell = "Terminal";
        [DllImport("libc", SetLastError = true)]
        private static extern int chmod(string path, ushort mode);
        [DllImport("libc", SetLastError = true)]
        private static extern int access(string path, int mode);
        internal bool Executable => access(Destination, 1) == 0;
#else
        internal const string FileName = "unity-dialog.exe";
        internal const string PlatformName = "Windows x64";
        internal const string RevealLabel = "Show in Explorer";
        internal const string Shell = "PowerShell";
        internal bool Executable => File.Exists(Destination);
        internal int ReplaceAttempts { get; private set; }
#endif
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
#if UNITY_EDITOR_OSX
            if (RuntimeInformation.ProcessArchitecture != Architecture.Arm64)
                throw new PlatformNotSupportedException("Unity Dialog requires a native Apple Silicon Editor.");
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrEmpty(profile) || !Path.IsPathRooted(profile))
                throw new InvalidOperationException("The user profile is unavailable.");
            return new DialogInstaller(Path.Combine(PackageRoot(), "Tools~", "osx-arm64"),
                Path.Combine(profile, "Library", "Application Support", "UnityPipelineExtension", "bin"));
#else
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) throw new InvalidOperationException("Local AppData is unavailable.");
            return new DialogInstaller(Path.Combine(PackageRoot(), "Tools~", "win-x64"),
                Path.Combine(local, "UnityPipelineExtension", "bin"));
#endif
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
#if UNITY_EDITOR_WIN
            ReplaceAttempts = 0;
#endif
            var directory = Path.GetDirectoryName(Destination);
            Directory.CreateDirectory(directory);
            var temp = Path.Combine(directory, Path.GetRandomFileName());
            try
            {
                File.Copy(Source, temp);
                if (Digest(temp) != expected)
                    throw new InvalidDataException("Copy failed SHA-256 verification. No changes made.");
#if UNITY_EDITOR_OSX
                // UPM archives may drop the source execute bit. Set 0700 on the
                // verified temporary tool only, before replacing any old version.
                if (Path.GetFileName(Destination) == FileName && (chmod(temp, 448) != 0 || access(temp, 1) != 0))
                    throw new IOException("Cannot enable execution. The installed tool has not changed.");
#endif
                if (previous == null)
                    File.Move(temp, Destination);
                else
                {
                    ReplaceVerified(temp, expected, previous);
                }
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private void ReplaceVerified(string temp, string expected, string previous)
        {
            void CheckDestination()
            {
                if (InstalledDigest() != previous)
                    throw new IOException("The installed file changed. Refresh and try again.");
            }
            void Replace() => File.Replace(temp, Destination, null);

#if UNITY_EDITOR_WIN
            // Keep retries inside this one confirmed install. Windows error 1175
            // leaves both paths in place. Never retry a partial rename or a lock.
            const int unableToRemoveReplaced = unchecked((int)0x80070497);
            bool backgroundTool = System.Threading.Thread.CurrentThread.IsThreadPoolThread &&
                Path.GetFileName(Destination) == FileName;
            for (int attempt = 1; ; attempt++)
            {
                CheckDestination();
                ReplaceAttempts = attempt;
                try
                {
                    Replace();
                    return;
                }
                catch (IOException e) when (backgroundTool && e.HResult == unableToRemoveReplaced && attempt < 3)
                {
                    System.Threading.Thread.Sleep(attempt == 1 ? 75 : 225);
                    if (Digest(temp) != expected)
                        throw new InvalidDataException("The temporary tool changed. No changes made.", e);
                }
            }
#else
            CheckDestination();
            Replace();
#endif
        }

#if UNITY_EDITOR_OSX
        internal string DoctorCommand => "'" + Destination.Replace("'", "'\\''") + "' doctor --json";
#else
        internal string DoctorCommand => "& '" + Destination.Replace("'", "''") + "' doctor --json";
#endif
    }
}
#endif
