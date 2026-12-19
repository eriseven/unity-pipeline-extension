#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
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
#if UNITY_EDITOR_OSX
            window.minSize = new Vector2(520, 500);
            window.maxSize = new Vector2(760, 780);
#else
            window.minSize = new Vector2(500, 366);
            window.maxSize = new Vector2(760, 410);
#endif
            window.Focus();
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
#if UNITY_EDITOR_OSX
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            rootVisualElement.Add(scroll);
            var root = scroll.contentContainer;
#else
            var root = rootVisualElement;
#endif
            root.style.paddingTop = root.style.paddingBottom = 14;
            root.style.paddingLeft = root.style.paddingRight = 16;
            var title = new Label("Unity Dialog   /   " + DialogInstaller.PlatformName);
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
            reveal = Add("reveal", DialogInstaller.RevealLabel, () => EditorUtility.RevealInFinder(installer.Destination));
            copy = Add("copy", "Copy command", () =>
            {
                EditorGUIUtility.systemCopyBuffer = installer.DoctorCommand;
                status.text = "Copied. Paste into " + DialogInstaller.Shell + " to run unity-dialog doctor --json.";
            });
            copy.tooltip = installer.DoctorCommand;
#if UNITY_EDITOR_OSX
            root.Add(MacSecurityGuide(Application.systemLanguage == SystemLanguage.ChineseSimplified ||
                Application.systemLanguage == SystemLanguage.ChineseTraditional ||
                Application.systemLanguage == SystemLanguage.Chinese));
#endif
            AddSkillSection(root);
            Check(false);
        }

#if UNITY_EDITOR_OSX
        internal static VisualElement MacSecurityGuide(bool chinese)
        {
            var guide = new VisualElement { name = "mac-security" };
            guide.style.marginTop = 14;
            var heading = new VisualElement();
            heading.style.flexDirection = FlexDirection.Row;
            heading.style.alignItems = Align.Center;
            var title = new Label();
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.flexGrow = 1;
            heading.Add(title);
            var language = new Button { name = "mac-security-language" };
            heading.Add(language);
            guide.Add(heading);

            Label AddNote(string id)
            {
                var label = new Label { name = id };
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.marginTop = 5;
                guide.Add(label);
                return label;
            }
            var warning = AddNote("mac-integrity");
            var gatekeeper = AddNote("mac-gatekeeper");
            var access = AddNote("mac-accessibility");
            void Render()
            {
                language.text = chinese ? "English" : "简体中文";
                title.text = chinese ? "macOS 首次运行与安全提示" : "macOS security on first run";
                warning.text = chinese
                    ? "此版本使用临时签名，未经 Apple 公证。若来源不明、SHA-256 不符，或系统提示文件损坏或含恶意软件，请停止运行。"
                    : "This build is ad hoc signed and has no Apple notarization. Stop if the source is unknown, SHA-256 differs, or macOS reports damage or malware.";
                gatekeeper.text = chinese
                    ? "安装后，点 Copy command 并在终端运行。若提示无法验证开发者或无法检查恶意软件，仅在确认来源可信且文件未被修改后，前往「系统设置 → 隐私与安全性 → 仍要打开」，确认后重新运行命令。"
                    : "After installation, use Copy command and run it in Terminal. If macOS cannot verify the developer or check for malware, confirm the source and file integrity first. Then choose System Settings → Privacy & Security → Open Anyway, confirm and run the command again.";
                access.text = chinese
                    ? "若返回 ACCESS_DENIED，请在「隐私与安全性 → 辅助功能」中检查实际调用应用（如终端或 VS Code）的权限，再从同一应用运行诊断。"
                    : "For ACCESS_DENIED, check Privacy & Security → Accessibility for the calling app (Terminal or VS Code, for example). Run the check again from that app.";
            }
            language.clicked += () => { chinese = !chinese; Render(); };
            Render();
            return guide;
        }
#endif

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
            if (busy || expected == null || previous == expected && installer.Executable) return;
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
                var ready = previous == expected && installer.Executable;
                status.text = ready ? "Installed. SHA-256 matches the package. Copy the command and run it in " + DialogInstaller.Shell + "." :
                    previous == null ? "Ready to install. The tool matches the bundled SHA-256." :
                    previous == expected ? "Missing execute permission. Replace the tool to repair it." :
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
