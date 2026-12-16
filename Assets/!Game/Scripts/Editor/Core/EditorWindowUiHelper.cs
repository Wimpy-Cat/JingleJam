using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoopGame.Editor.Core
{
    public static class EditorWindowUiHelper
    {
        public static bool TryLoadWindowUxml(
            EditorWindow window,
            string uxmlFileName,
            bool ensureCommonStylesheet = true)
        {
            if (window == null)
            {
                return false;
            }

            MonoScript script = MonoScript.FromScriptableObject(window);
            string scriptPath = AssetDatabase.GetAssetPath(script);
            if (string.IsNullOrEmpty(scriptPath))
            {
                return false;
            }

            string folder = Path.GetDirectoryName(scriptPath)?.Replace('\\', '/');
            string uxmlPath = $"{folder}/{uxmlFileName}";
            VisualTreeAsset uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
            if (uxml == null)
            {
                window.rootVisualElement.Add(new Label(
                    $"Не найден файл разметки {uxmlFileName} по пути {uxmlPath}."));
                return false;
            }

            uxml.CloneTree(window.rootVisualElement);

            if (ensureCommonStylesheet)
            {
                string editorRoot = Path.GetDirectoryName(folder)?.Replace('\\', '/');
                string commonUssPath = $"{editorRoot}/Core/EditorToolCommon.uss";
                StyleSheet commonSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(commonUssPath);
                if (commonSheet != null && !window.rootVisualElement.styleSheets.Contains(commonSheet))
                {
                    window.rootVisualElement.styleSheets.Add(commonSheet);
                }
            }

            return true;
        }

        public static VisualElement CreateSection(VisualElement parent, string titleText)
        {
            var section = new VisualElement();
            section.AddToClassList("rules-section");

            var title = new Label(titleText);
            title.AddToClassList("section-title");
            section.Add(title);

            parent.Add(section);
            return section;
        }

        public static void AddBullet(VisualElement section, string text)
        {
            var label = new Label(text);
            label.AddToClassList("section-text");
            section.Add(label);
        }
    }
}
