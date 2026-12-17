using System;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Upe.Tests
{
    // Only created for a marked disposable project. All scene operations use this probe's own GUID.
    internal sealed class DialogProbe
    {
        private const string Disk = "UpeDiskMarker";
        private const string Memory = "UpeMemoryMarker";
        private const string External = "UpeExternalMarker";
        private readonly Pair pair;
        private readonly string mode;
        private readonly Scene original;
        private readonly string path;
        private string guid;
        private bool? answer;
        private string state = "armed";

        internal DialogProbe(Pair owner, string kind)
        {
            if (kind != "question" && kind != "save" && kind != "reload")
                throw new Rejection("INVALID_MODE");
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.sceneCount != 1 ||
                SceneManager.GetActiveScene().isDirty || owner.Target.Count != 0)
                throw new Rejection("NEED_CLEAN_BASELINE");
            pair = owner;
            mode = kind;
            original = SceneManager.GetActiveScene();
            path = $"Assets/UpeProbe_{pair.Id}.unity";
            if (File.Exists(path) || File.Exists(path + ".meta")) throw new Rejection("PATH_OCCUPIED");
            pair.Target.AfterSubmit = Schedule;
        }

        private void Schedule()
        {
            pair.Target.AfterSubmit = null;
            state = "queued";
            EditorApplication.delayCall += Trigger;
        }

        private void Trigger()
        {
            state = "running";
            try
            {
                if (mode == "question")
                    answer = EditorUtility.DisplayDialog("UPE Question", "UPE disposable " + pair.Id, "Accept", "Cancel");
                else
                {
                    if (original.isDirty || SceneManager.sceneCount != 1 || File.Exists(path))
                        throw new InvalidOperationException("Probe preconditions changed");
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    SceneManager.SetActiveScene(scene);
                    var marker = new GameObject(Disk);
                    if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Probe save failed");
                    guid = AssetDatabase.AssetPathToGUID(path);
                    marker.name = Memory;
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (mode == "save")
                        answer = EditorSceneManager.SaveModifiedScenesIfUserWantsTo(new[] {scene});
                    else
                    {
                        var before = File.ReadAllText(path);
                        var after = before.Replace("m_Name: " + Disk, "m_Name: " + External);
                        if (before == after) throw new IOException("Missing probe marker");
                        File.WriteAllText(path, after);
                        AssetDatabase.Refresh();
                    }
                }
                state = "returned";
            }
            catch (Exception e) { state = e.GetType().Name; }
        }

        internal object Report()
        {
            var scene = SceneManager.GetSceneByPath(path);
            return new
            {
                status = "ok", state, mode, answer, path, count = pair.Target.Count,
                value = pair.Target.Submitted.text, other = pair.Control.Count,
                active = SceneManager.GetActiveScene().path,
                dirty = scene.isLoaded && scene.isDirty,
                memory = scene.isLoaded ? scene.GetRootGameObjects().Select(go => go.name).ToArray() : Array.Empty<string>(),
                disk = File.Exists(path) ? File.ReadLines(path).FirstOrDefault(l => l.Contains("m_Name: Upe"))?.Trim() : null
            };
        }

        internal void Cleanup()
        {
            if (state == "running") throw new Rejection("PROBE_BUSY");
            EditorApplication.delayCall -= Trigger;
            pair.Target.AfterSubmit = null;
            if (string.IsNullOrEmpty(guid))
            {
                if (File.Exists(path) || SceneManager.GetSceneByPath(path).isLoaded)
                    throw new Rejection("UNKNOWN_PROBE_ASSET");
                return;
            }
            if (AssetDatabase.AssetPathToGUID(path) != guid || !original.isLoaded)
                throw new Rejection("STALE_ASSET");
            var scene = SceneManager.GetSceneByPath(path);
            if (!SceneManager.SetActiveScene(original) ||
                (scene.isLoaded && (scene.rootCount != 1 || !EditorSceneManager.CloseScene(scene, true))) ||
                !AssetDatabase.DeleteAsset(path) || File.Exists(path) || File.Exists(path + ".meta"))
                throw new Rejection("CLEANUP_FAILED");
        }
    }

    internal static partial class ProbeCommands
    {
        private static DialogProbe dialog;

        [CliGroupCommand("upe.probe", "Arm a disposable scene prompt on the next test submission.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Arm(CommandContext cmd,
            [CliArg("run-id", "Run ID", Required = true)] string runId,
            [CliArg("kind", "question, save or reload", Required = true)] string kind)
            => WindowCommands.Run(cmd, () =>
            {
                if (dialog != null) throw new Rejection("PROBE_BUSY");
                dialog = new DialogProbe(Get(runId), kind);
                return dialog.Report();
            });

        [CliGroupCommand("upe.probe", "Read the result of a disposable scene prompt.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Report(CommandContext cmd,
            [CliArg("run-id", "Run ID", Required = true)] string runId)
            => WindowCommands.Run(cmd, () =>
            {
                Get(runId);
                return dialog?.Report() ?? throw new Rejection("NOT_ARMED");
            });
    }
}
