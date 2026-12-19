#if UNITY_EDITOR_WIN
using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Upe
{
    internal sealed class DialogSetupWindow : EditorWindow
    {
        private DialogInstaller installer;
        private Label status;
        private Button install, copy, reveal, refresh;
        private string expected, previous;
        private bool busy;
        private DialogInstaller skill;
        private Label skillStatus;
        private Button installSkill;
        private string skillExpected, skillPrevious;

        [MenuItem("Window/Unity Pipeline Extension/Unity Dialog")]
        private static void Open()
        {
            var window = GetWindow<DialogSetupWindow>(true, "Unity Dialog");
            window.minSize = new Vector2(500, 366);
            window.maxSize = new Vector2(760, 410);
            window.Focus();
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            root.style.paddingTop = root.style.paddingBottom = 14;
            root.style.paddingLeft = root.style.paddingRight = 16;
            var title = new Label("Unity Dialog   /   Windows x64");
            title.style.fontSize = 16;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            root.Add(title);
            var intro = new Label("Inspect native Unity message boxes from a terminal, even when the Editor is blocked.");
            intro.style.whiteSpace = WhiteSpace.Normal;
            intro.style.marginTop = 5;
            root.Add(intro);
            try { installer = DialogInstaller.ForCurrentUser(); }
            catch (Exception e)
            {
                root.Add(new HelpBox(e.Message, HelpBoxMessageType.Error));
                return;
            }

            var location = new TextField("Install location") { value = installer.Destination, isReadOnly = true };
            location.AddToClassList("unity-base-field__aligned");
            location.style.flexDirection = FlexDirection.Column;
            location.style.marginTop = 14;
            location.tooltip = installer.Destination;
            root.Add(location);
            var note = new Label("Current user only. No administrator rights or PATH changes required.");
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.marginTop = 4;
            root.Add(note);

            status = new Label { name = "dialog-status" };
            status.style.whiteSpace = WhiteSpace.Normal;
            status.style.marginTop = 12;
            status.style.minHeight = 36;
            root.Add(status);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            root.Add(row);
            Button Add(string id, string text, Action action)
            {
                var button = new Button(action) { name = id, text = text };
                button.style.height = 26;
                button.style.flexGrow = 1;
                row.Add(button);
                return button;
            }

            install = Add("install", "Install", Install);
            refresh = Add("refresh", "Refresh", () => Check(false));
            reveal = Add("reveal", "Show in Explorer", () => EditorUtility.RevealInFinder(installer.Destination));
            copy = Add("copy", "Copy command", () =>
            {
                EditorGUIUtility.systemCopyBuffer = installer.DoctorCommand;
                status.text = "Copied. Paste into PowerShell to run unity-dialog doctor --json.";
            });
            copy.tooltip = installer.DoctorCommand;
            AddSkillSection(root);
            Check(false);
        }

        private void AddSkillSection(VisualElement root)
        {
            var title = new Label("Agent skill · Optional");
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginTop = 16;
            root.Add(title);
            try { skill = DialogInstaller.ForAgentSkill(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)); }
            catch (Exception e)
            {
                root.Add(new HelpBox(e.Message, HelpBoxMessageType.Error));
                return;
            }

            var path = new Label(skill.Destination);
            path.style.whiteSpace = WhiteSpace.Normal;
            root.Add(path);
            skillStatus = new Label { name = "skill-status" };
            skillStatus.style.marginTop = 6;
            skillStatus.style.whiteSpace = WhiteSpace.Normal;
            skillStatus.style.flexGrow = 1;
            root.Add(skillStatus);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            root.Add(row);
            installSkill = new Button(() => CheckSkill(true)) { name = "install-skill", text = "Install skill" };
            var show = new Button(() => EditorUtility.RevealInFinder(skill.Source)) { text = "Show bundled skill" };
            installSkill.style.height = show.style.height = 26;
            installSkill.style.flexGrow = show.style.flexGrow = 1;
            row.Add(installSkill);
            row.Add(show);
        }

        private void CheckSkill(bool write)
        {
            if (skill == null) return;
            try
            {
                if (write)
                {
                    if (skillPrevious != null && !EditorUtility.DisplayDialog("Replace unity-dialog skill?",
                        "This will overwrite the existing SKILL.md, including local edits, for all projects.\n\n" +
                        skill.Destination, "Replace", "Cancel")) return;
                    skill.Install(skillExpected, skillPrevious);
                }
                skillExpected = DialogInstaller.Digest(skill.Source);
                skillPrevious = skill.InstalledDigest();
                var ready = skillExpected == skillPrevious;
                installSkill.SetEnabled(!ready);
                installSkill.text = ready ? "Skill installed" : skillPrevious == null ? "Install skill" : "Replace skill…";
                skillStatus.text = ready ? "Use $unity-dialog in Codex. Restart Codex if the skill is missing." :
                    skillPrevious == null ? "Help Codex find Unity Dialog without PATH and inspect blocked Editors." :
                    "The installed skill differs from this package. Review it before replacing.";
            }
            catch (Exception e)
            {
                installSkill.SetEnabled(false);
                skillStatus.text = e.Message;
            }
        }

        private void Install()
        {
            if (busy || expected == null || previous == expected) return;
            if (previous != null && !EditorUtility.DisplayDialog("Replace Unity Dialog?",
                "The installed executable differs from this package. Replacing it affects all projects for this user.\n\n" +
                installer.Destination, "Replace", "Cancel")) return;
            Check(true);
        }

        private async void Check(bool write)
        {
            if (busy) return;
            busy = true;
            CheckSkill(false);
            install.SetEnabled(false);
            refresh.SetEnabled(false);
            reveal.SetEnabled(false);
            copy.SetEnabled(false);
            status.text = write ? "Installing and verifying…" : "Checking SHA-256…";
            var tool = installer;
            try
            {
                var result = await Task.Run(() =>
                {
                    if (write) tool.Install(expected, previous);
                    return (bundle: tool.CheckBundle(), installed: tool.InstalledDigest());
                });
                if (!this) return;
                expected = result.bundle;
                previous = result.installed;
                var ready = previous == expected;
                status.text = ready ? "Installed and verified. Copy the PowerShell command to check the tool." :
                    previous == null ? "Ready to install. The bundled executable passed verification." :
                    "A different copy is installed. Replace it to use the bundled version.";
                install.text = ready ? "Installed" : previous == null ? "Install" : "Replace…";
                install.SetEnabled(!ready);
                reveal.SetEnabled(previous != null);
                copy.SetEnabled(ready);
            }
            catch (Exception e)
            {
                if (this) status.text = e.Message;
            }
            finally
            {
                busy = false;
                if (this) refresh.SetEnabled(true);
            }
        }
    }
}
#endif
