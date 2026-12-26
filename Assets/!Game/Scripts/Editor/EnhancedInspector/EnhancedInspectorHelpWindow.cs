using CoopGame.Editor.Core;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.EnhancedInspector
{
    internal sealed class EnhancedInspectorHelpWindow : EditorWindow
    {
        private int _selectedTab;
        private Vector2 _scrollPosition;

        [MenuItem("Tools/Enhanced Hierarchy/Guide & Help", false, 32)]
        private static void OpenHierarchyHelpMenu()
        {
            Open(0);
        }

        [MenuItem("Tools/Enhanced Inspector/Guide & Help", false, 36)]
        private static void OpenInspectorHelpMenu()
        {
            Open(1);
        }

        public static void Open(int tabIndex = 0)
        {
            EnhancedInspectorHelpWindow window = GetWindow<EnhancedInspectorHelpWindow>(true, "Enhanced Inspector & Hierarchy — Справка");
            window.minSize = new Vector2(440f, 360f);
            window._selectedTab = Mathf.Clamp(tabIndex, 0, 1);
            window.ShowUtility();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            _selectedTab = GUILayout.Toolbar(_selectedTab, new[] { "Enhanced Hierarchy", "MonoBehaviour Inspector" });
            GUILayout.Label($"v{EditorToolVersions.EnhancedInspector}", EditorStyles.miniLabel, GUILayout.Width(48f));
            GUILayout.EndHorizontal();
            EditorGUILayout.Space(6f);

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);
            if (_selectedTab == 0)
            {
                DrawHierarchyHelp();
            }
            else
            {
                DrawInspectorHelp();
            }

            EditorGUILayout.EndScrollView();
        }

        private static void DrawHierarchyHelp()
        {
            EditorGUILayout.LabelField("Enhanced Hierarchy — Справка и инструкция", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Улучшенная иерархия включает два режима: лёгкий оверлей поверх стандартного окна Hierarchy (Tools/Enhanced Hierarchy/Native Overlay Enabled) " +
                "и отдельное расширенное окно (Tools/Enhanced Hierarchy/Hierarchy Window).",
                MessageType.Info);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("1. Организация и папки:", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "• Папки: назовите объект как [Имя] или ---Имя, или создайте через GameObject -> Create Folder / Create Folder From Selection.\n" +
                "• Папки отображаются баннерами с количеством дочерних объектов и не используют тег EditorOnly (безопасно для билдов).\n" +
                "• На каждой строке справа доступны быстрые переключатели: замок (блокировка выделения в Scene, Alt+Click — только для одного объекта), глаз (видимость) и зелёная точка (activeSelf).",
                EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("2. Поиск, фильтры и навигация:", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "• Строка поиска (Ctrl+F) поддерживает префиксы: t:Type (по типу компонента), l:Layer (по слою), tag:Tag (по тегу).\n" +
                "• Кнопки фильтров: категория объектов, группировка по категориям, только активные (Act), только с отсутствующими скриптами (Issues).\n" +
                "• Закладки (Bookmarks): нажмите B на выделенном объекте, чтобы закрепить его сверху; СКМ по закладке удаляет её.\n" +
                "• Изоляция: Shift+I скрывает остальные объекты в Scene View; Alt+Left/Right — история выделения; F2 — переименование.",
                EditorStyles.wordWrappedLabel);
        }

        private static void DrawInspectorHelp()
        {
            EditorGUILayout.LabelField("Enhanced MonoBehaviour Inspector — Справка", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Автоматически расширяет стандартный Inspector для всех MonoBehaviour-компонентов (переключение: Tools/Enhanced Inspector/Enabled).",
                MessageType.Info);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Основные возможности:", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "• Шапка компонента: клик по имени .cs-файла подсвечивает скрипт в Project, двойной клик открывает в IDE. Справа — переключатель Enabled, счётчики модифицированных свойств (mod) и пустых ссылок (null).\n" +
                "• Панель инструментов: поиск по полям (Ctrl+F), фильтры Modified / Nulls / Debug (просмотр приватных несериализованных полей), Copy / Paste значений в JSON (Ctrl+Shift+C / V).\n" +
                "• Keep (в Play Mode): сохраняет текущие значения компонента и автоматически применяет их обратно после выхода из Play Mode.\n" +
                "• Меню (Menu): 2 слота временных снимков (Snapshots), Sticky Note (заметка к объекту), Compact Mode, сворачивание/раскрытие всех [Header]-секций.\n" +
                "• Контекстное меню поля (ПКМ по свойству): Pin (закрепить поле сверху), Revert, Copy/Paste значения, Auto-Find компонента, математика для чисел/векторов, сортировка/очистка/разворот массивов.",
                EditorStyles.wordWrappedLabel);
        }
    }
}
