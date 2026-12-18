using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Upe.Samples
{
    public sealed class GreetingWindow : EditorWindow, ISafeClose
    {
        [MenuItem("Window/Unity Pipeline Extension/Greeting")]
        public static void Open()
        {
            var window = GetWindow<GreetingWindow>(true, "UPE Greeting");
            window.minSize = new Vector2(300, 148);
            window.Focus();
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            root.style.paddingLeft = root.style.paddingRight = 14;
            root.style.paddingTop = root.style.paddingBottom = 12;

            var input = new TextField("Name") { name = "recipient", value = "Unity" };
            var result = new Label("Ready") { name = "greeting" };
            result.style.unityFontStyleAndWeight = FontStyle.Bold;
            result.style.whiteSpace = WhiteSpace.Normal;
            var apply = new Button(() => result.text = $"Hello, {input.value.Trim()}!")
            {
                name = "greet", text = "Say hello"
            };
            apply.style.marginTop = apply.style.marginBottom = 10;
            root.Add(input);
            root.Add(apply);
            root.Add(result);
        }
    }
}
