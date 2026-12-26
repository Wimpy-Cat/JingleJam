using System;
using System.Collections.Generic;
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

            string folderPath = Path.GetDirectoryName(scriptPath)?.Replace('\\', '/');
            string uxmlPath = $"{folderPath}/{uxmlFileName}";
            VisualTreeAsset uxmlAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
            if (uxmlAsset == null)
            {
                window.rootVisualElement.Add(new Label(
                    $"Не найден файл разметки {uxmlFileName} по пути {uxmlPath}."));
                return false;
            }

            uxmlAsset.CloneTree(window.rootVisualElement);

            if (ensureCommonStylesheet)
            {
                string editorRoot = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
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
            VisualElement section = new VisualElement();
            section.AddToClassList("rules-section");

            Label title = new Label(titleText);
            title.AddToClassList("section-title");
            section.Add(title);

            parent.Add(section);
            return section;
        }

        public static void AddBullet(VisualElement section, string text)
        {
            Label label = new Label(text);
            label.AddToClassList("section-text");
            section.Add(label);
        }

        public static void PingAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            string normalized = assetPath.Replace('\\', '/').TrimEnd('/');
            UnityEngine.Object loadedObject = AssetDatabase.LoadMainAssetAtPath(normalized);
            if (loadedObject == null)
            {
                loadedObject = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(normalized);
            }

            if (loadedObject != null)
            {
                EditorUtility.FocusProjectWindow();
                Selection.activeObject = loadedObject;
                EditorGUIUtility.PingObject(loadedObject);
            }
        }

        public static Button CreateAssetLinkButton(
            string displayText,
            string assetPath,
            string tooltip = null,
            bool subtle = false)
        {
            Button linkButton = new Button(delegate
            {
                PingAssetPath(assetPath);
            })
            {
                text = displayText,
                tooltip = string.IsNullOrEmpty(tooltip) ? $"Открыть в Project / Inspector:\n{assetPath}" : tooltip
            };
            linkButton.AddToClassList(subtle ? "link-button-subtle" : "link-button");
            return linkButton;
        }

        public static void AttachVersionBadge(VisualElement root, string versionText)
        {
            if (root == null || string.IsNullOrWhiteSpace(versionText))
            {
                return;
            }

            Label titleLabel = root.Q<Label>(className: "header-title");
            if (titleLabel == null || titleLabel.parent == null)
            {
                return;
            }

            if (titleLabel.parent.Q<Label>("toolVersionBadge") != null)
            {
                return;
            }

            VisualElement titleParent = titleLabel.parent;
            int titleIndex = titleParent.IndexOf(titleLabel);

            VisualElement titleLine = new VisualElement();
            titleLine.AddToClassList("header-title-row");
            titleParent.Remove(titleLabel);
            titleLine.Add(titleLabel);

            Label versionBadge = new Label($"v{versionText}")
            {
                name = "toolVersionBadge",
                tooltip = $"Версия инструмента: v{versionText} (Suite v{EditorToolVersions.SuiteVersion})"
            };
            versionBadge.AddToClassList("version-badge");
            titleLine.Add(versionBadge);

            titleParent.Insert(titleIndex, titleLine);
        }

        public static void ScheduleDebounced(
            VisualElement hostElement,
            ref IVisualElementScheduledItem scheduledItem,
            Action callback,
            long delayMilliseconds = 140)
        {
            if (hostElement == null || callback == null)
            {
                return;
            }

            if (scheduledItem != null)
            {
                scheduledItem.Pause();
            }

            scheduledItem = hostElement.schedule.Execute(callback).StartingIn(delayMilliseconds);
        }

        public static void PingObject(UnityEngine.Object targetObject)
        {
            if (targetObject == null)
            {
                return;
            }

            Selection.activeObject = targetObject;
            EditorGUIUtility.PingObject(targetObject);
        }

        public static void RegisterDragAndDropZone(
            VisualElement targetElement,
            VisualElement highlightElement,
            Func<IReadOnlyList<UnityEngine.Object>, IReadOnlyList<string>, bool> canAccept,
            Action<IReadOnlyList<UnityEngine.Object>, IReadOnlyList<string>> handleDrop)
        {
            if (targetElement == null || canAccept == null || handleDrop == null)
            {
                return;
            }

            VisualElement activeZone = highlightElement ?? targetElement;

            targetElement.RegisterCallback<DragEnterEvent>(delegate
            {
                if (canAccept(DragAndDrop.objectReferences, DragAndDrop.paths))
                {
                    activeZone.AddToClassList("drop-zone-active");
                }
            });

            targetElement.RegisterCallback<DragLeaveEvent>(delegate
            {
                activeZone.RemoveFromClassList("drop-zone-active");
            });

            targetElement.RegisterCallback<DragUpdatedEvent>(delegate(DragUpdatedEvent dragEvent)
            {
                if (canAccept(DragAndDrop.objectReferences, DragAndDrop.paths))
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    activeZone.AddToClassList("drop-zone-active");
                    dragEvent.StopPropagation();
                }
            });

            targetElement.RegisterCallback<DragPerformEvent>(delegate(DragPerformEvent dragEvent)
            {
                activeZone.RemoveFromClassList("drop-zone-active");
                if (!canAccept(DragAndDrop.objectReferences, DragAndDrop.paths))
                {
                    return;
                }

                DragAndDrop.AcceptDrag();
                handleDrop(DragAndDrop.objectReferences, DragAndDrop.paths);
                dragEvent.StopPropagation();
            });
        }
    }
}
