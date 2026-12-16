using System;
using System.Collections.Generic;
using System.IO;
using CoopGame.Editor.AssetNaming;
using CoopGame.Editor.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoopGame.Editor.ScenePrefabBuilder
{
    public sealed class ScenePrefabBuilderWindow : EditorWindow
    {
        private Button _builderTabButton;
        private Button _guideTabButton;
        private VisualElement _builderTab;
        private VisualElement _guideTab;

        private TextField _searchField;
        private Button _scanSceneButton;
        private Toggle _onlyModelsToggle;
        private Toggle _hideEmptyContainersToggle;
        private Toggle _groupDuplicatesToggle;
        private Toggle _overwriteToggle;

        private Label _summaryLabel;
        private Button _selectAllButton;
        private Button _selectNoneButton;
        private Button _createAllButton;
        private ScrollView _groupsScrollView;
        private ScrollView _guideScrollView;

        private readonly List<ScenePrefabGroup> _groups = new List<ScenePrefabGroup>();

        [MenuItem("Tools/CoopGame/Scene Prefab Builder", false, 30)]
        public static void OpenWindow()
        {
            var window = GetWindow<ScenePrefabBuilderWindow>();
            window.titleContent = new GUIContent("Scene Prefab Builder");
            window.minSize = new Vector2(820f, 540f);
        }

        public void CreateGUI()
        {
            if (!EditorWindowUiHelper.TryLoadWindowUxml(this, "ScenePrefabBuilderWindow.uxml"))
            {
                return;
            }

            BindElements();
            RegisterCallbacks();
            BuildGuideTab();
            ScanScene();
        }

        private void BindElements()
        {
            VisualElement root = rootVisualElement;
            _builderTabButton = root.Q<Button>("builderTabButton");
            _guideTabButton = root.Q<Button>("guideTabButton");
            _builderTab = root.Q<VisualElement>("builderTab");
            _guideTab = root.Q<VisualElement>("guideTab");

            _searchField = root.Q<TextField>("searchField");
            _scanSceneButton = root.Q<Button>("scanSceneButton");
            _onlyModelsToggle = root.Q<Toggle>("onlyModelsToggle");
            _hideEmptyContainersToggle = root.Q<Toggle>("hideEmptyContainersToggle");
            _groupDuplicatesToggle = root.Q<Toggle>("groupDuplicatesToggle");
            _overwriteToggle = root.Q<Toggle>("overwriteToggle");

            _summaryLabel = root.Q<Label>("summaryLabel");
            _selectAllButton = root.Q<Button>("selectAllButton");
            _selectNoneButton = root.Q<Button>("selectNoneButton");
            _createAllButton = root.Q<Button>("createAllButton");
            _groupsScrollView = root.Q<ScrollView>("groupsScrollView");
            _guideScrollView = root.Q<ScrollView>("guideScrollView");
        }

        private void RegisterCallbacks()
        {
            _builderTabButton.clicked += () => SwitchTab(showBuilder: true);
            _guideTabButton.clicked += () => SwitchTab(showBuilder: false);

            _scanSceneButton.clicked += ScanScene;
            _searchField.RegisterValueChangedCallback(_ => ScanScene());
            _onlyModelsToggle.RegisterValueChangedCallback(_ => ScanScene());
            _hideEmptyContainersToggle.RegisterValueChangedCallback(_ => ScanScene());
            _groupDuplicatesToggle.RegisterValueChangedCallback(_ => ScanScene());

            _selectAllButton.clicked += () => SetAllSelected(true);
            _selectNoneButton.clicked += () => SetAllSelected(false);
            _createAllButton.clicked += BuildAndReplaceSelected;
        }

        private void ScanScene()
        {
            _groups.Clear();
            _groups.AddRange(ScenePrefabScanner.ScanActiveScene(
                _searchField.value,
                _onlyModelsToggle.value,
                _groupDuplicatesToggle.value,
                _hideEmptyContainersToggle.value));
            RefreshList();
        }

        private void RefreshList()
        {
            _groupsScrollView.Clear();

            if (_groups.Count == 0)
            {
                var empty = new VisualElement();
                empty.AddToClassList("empty-state");
                var msg = new Label(
                    "На активной сцене не найдено объектов без префаба под текущий фильтр.");
                msg.AddToClassList("empty-state-label");
                empty.Add(msg);
                _groupsScrollView.Add(empty);
            }
            else
            {
                for (int i = 0; i < _groups.Count; i++)
                {
                    _groupsScrollView.Add(BuildGroupRow(_groups[i]));
                }
            }

            UpdateSummary();
        }

        private VisualElement BuildGroupRow(ScenePrefabGroup group)
        {
            bool prefabAlreadyExists = File.Exists(group.TargetPrefabPath);

            var row = new VisualElement();
            row.AddToClassList("card-row");
            row.AddToClassList(prefabAlreadyExists ? "card-row-warn" : "card-row-ok");

            var top = new VisualElement();
            top.AddToClassList("card-top");

            var info = new VisualElement();
            info.AddToClassList("card-info");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("card-title-row");

            var selectToggle = new Toggle { value = group.IsSelected };
            selectToggle.AddToClassList("toggle-compact");
            selectToggle.RegisterValueChangedCallback(evt =>
            {
                group.IsSelected = evt.newValue;
                UpdateSummary();
            });

            var kindBadge = new Label(group.KindLabel);
            kindBadge.AddToClassList("badge");
            kindBadge.AddToClassList(group.IsModelAsset ? "badge-ok" : "badge-warn");

            var countBadge = new Label($"{group.Instances.Count} шт.");
            countBadge.AddToClassList("badge");
            countBadge.AddToClassList("badge-ok");

            var pingTemplateButton = new Button(() =>
            {
                SceneInstanceEntry t = group.TemplateEntry;
                if (t != null && t.GameObject != null)
                {
                    Selection.activeGameObject = t.GameObject;
                    EditorGUIUtility.PingObject(t.GameObject);
                }
            })
            {
                text = $"Эталон: {group.TemplateEntry?.GameObject.name ?? "-"}",
                tooltip = "Нажмите, чтобы выделить объект в Hierarchy"
            };
            pingTemplateButton.AddToClassList("link-button");

            titleRow.Add(selectToggle);
            titleRow.Add(kindBadge);
            titleRow.Add(countBadge);
            titleRow.Add(pingTemplateButton);

            var existsBadge = new Label("ПРЕФАБ УЖЕ ЕСТЬ");
            existsBadge.AddToClassList("badge");
            existsBadge.AddToClassList("badge-warn");
            existsBadge.EnableInClassList("hidden", !prefabAlreadyExists);
            titleRow.Add(existsBadge);

            string hierarchyInfo = group.TemplateEntry != null
                ? $"Иерархия: {group.TemplateEntry.HierarchyPath}"
                : string.Empty;
            string sourceInfo = group.IsModelAsset
                ? $"Исходник: {group.SourceAssetPath} | {hierarchyInfo}"
                : hierarchyInfo;
            var sourceLabel = new Label(sourceInfo);
            sourceLabel.AddToClassList("muted-text");

            var targetPreviewLabel = new Label($"Создастся с (0,0,0): {group.TargetPrefabPath}");
            targetPreviewLabel.AddToClassList("arrow-text");

            var validationLabel = new Label();

            void SyncValidationAndPreview()
            {
                bool exists = File.Exists(group.TargetPrefabPath);
                existsBadge.EnableInClassList("hidden", !exists);
                row.EnableInClassList("card-row-warn", exists);
                row.EnableInClassList("card-row-ok", !exists);

                targetPreviewLabel.text = $"Создастся с (0,0,0): {group.TargetPrefabPath}";

                bool valid = AssetNamingRules.ValidateName(
                    group.PrefabName,
                    group.TargetCategory,
                    isSdfFontAsset: false,
                    out string err);

                validationLabel.RemoveFromClassList("manual-validation-ok");
                validationLabel.RemoveFromClassList("manual-validation-err");
                if (valid)
                {
                    validationLabel.text = "Имя по стандарту";
                    validationLabel.AddToClassList("manual-validation-ok");
                }
                else
                {
                    validationLabel.text = $"Имя: {err}";
                    validationLabel.AddToClassList("manual-validation-err");
                }
            }

            info.Add(titleRow);
            info.Add(sourceLabel);
            info.Add(targetPreviewLabel);
            info.Add(validationLabel);

            var singleBuildBtn = new Button(() => BuildSingleGroup(group))
            {
                text = $"Создать и заменить ({group.Instances.Count})"
            };
            singleBuildBtn.AddToClassList("accent-button");

            top.Add(info);
            top.Add(singleBuildBtn);
            row.Add(top);

            // Per-object editable form: template, prefab name, target folder + browse button
            var bottom = new VisualElement();
            bottom.AddToClassList("card-bottom");

            if (group.Instances.Count > 1)
            {
                var templateChoices = new List<string>(group.Instances.Count);
                for (int i = 0; i < group.Instances.Count; i++)
                {
                    templateChoices.Add(group.Instances[i].DisplayLabel);
                }

                var templateDropdown = new DropdownField("Эталон", templateChoices, group.SelectedTemplateIndex);
                templateDropdown.AddToClassList("dropdown-compact");
                templateDropdown.RegisterValueChangedCallback(evt =>
                {
                    int idx = templateChoices.IndexOf(evt.newValue);
                    if (idx >= 0)
                    {
                        group.SelectedTemplateIndex = idx;
                        pingTemplateButton.text = $"Эталон: {group.TemplateEntry?.GameObject.name ?? "-"}";
                        sourceLabel.text = group.IsModelAsset
                            ? $"Исходник: {group.SourceAssetPath} | Иерархия: {group.TemplateEntry?.HierarchyPath}"
                            : $"Иерархия: {group.TemplateEntry?.HierarchyPath}";
                    }
                });
                bottom.Add(templateDropdown);
            }

            var nameField = new TextField("Имя") { value = group.PrefabName };
            nameField.AddToClassList("field-compact");
            nameField.RegisterValueChangedCallback(evt =>
            {
                group.PrefabName = evt.newValue?.Trim() ?? string.Empty;
                SyncValidationAndPreview();
            });

            var folderField = new TextField("Папка") { value = group.TargetFolder };
            folderField.AddToClassList("field-compact");
            folderField.RegisterValueChangedCallback(evt =>
            {
                group.TargetFolder = evt.newValue?.Trim() ?? string.Empty;
                SyncValidationAndPreview();
            });

            var browseFolderBtn = new Button(() =>
            {
                string picked = BrowseTargetFolder(group.TargetFolder);
                if (!string.IsNullOrEmpty(picked))
                {
                    group.TargetFolder = picked;
                    folderField.SetValueWithoutNotify(picked);
                    SyncValidationAndPreview();
                }
            })
            {
                text = "...",
                tooltip = "Выбрать папку внутри Assets для сохранения префаба"
            };
            browseFolderBtn.AddToClassList("toolbar-button");

            bottom.Add(nameField);
            bottom.Add(folderField);
            bottom.Add(browseFolderBtn);
            row.Add(bottom);

            SyncValidationAndPreview();
            return row;
        }

        private static string BrowseTargetFolder(string currentRelativeFolder)
        {
            string startDir = Application.dataPath;
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            if (!string.IsNullOrEmpty(currentRelativeFolder) &&
                currentRelativeFolder.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(projectRoot))
            {
                string candidate = Path.Combine(projectRoot, currentRelativeFolder);
                if (Directory.Exists(candidate))
                {
                    startDir = candidate;
                }
            }

            string picked = EditorUtility.OpenFolderPanel("Выберите папку внутри Assets", startDir, string.Empty);
            if (string.IsNullOrEmpty(picked))
            {
                return string.Empty;
            }

            string normalizedPicked = picked.Replace('\\', '/');
            string normalizedDataPath = Application.dataPath.Replace('\\', '/');
            if (!normalizedPicked.StartsWith(normalizedDataPath, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog(
                    "Неверная папка",
                    "Нужно выбрать папку внутри каталога Assets текущего проекта.",
                    "ОК");
                return string.Empty;
            }

            return ("Assets" + normalizedPicked.Substring(normalizedDataPath.Length)).TrimEnd('/');
        }

        private void SetAllSelected(bool selected)
        {
            for (int i = 0; i < _groups.Count; i++)
            {
                _groups[i].IsSelected = selected;
            }

            RefreshList();
        }

        private void UpdateSummary()
        {
            int selectedGroups = 0;
            int totalInstancesToReplace = 0;

            for (int i = 0; i < _groups.Count; i++)
            {
                if (_groups[i].IsSelected)
                {
                    selectedGroups++;
                    totalInstancesToReplace += _groups[i].Instances.Count;
                }
            }

            _summaryLabel.text =
                $"Групп на сцене: {_groups.Count} | Отмечено: {selectedGroups} ({totalInstancesToReplace} объектов)";
            _createAllButton.text = $"Создать префабы и заменить ({selectedGroups})";
            _createAllButton.SetEnabled(selectedGroups > 0);
        }

        private void BuildSingleGroup(ScenePrefabGroup group)
        {
            if (!ValidateGroupBeforeBuild(group))
            {
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "Создать префаб и заменить на сцене",
                    $"Будет создан префаб (0,0,0):\n{group.TargetPrefabPath}\n\n" +
                    $"Эталон: {group.TemplateEntry?.GameObject.name}\n" +
                    $"Будет заменено объектов на сцене: {group.Instances.Count}",
                    "Создать и заменить",
                    "Отмена"))
            {
                return;
            }

            if (!ScenePrefabScanner.BuildPrefabAndReplace(group, _overwriteToggle.value, out string err))
            {
                EditorUtility.DisplayDialog("Ошибка", err, "ОК");
                return;
            }

            ScanScene();
        }

        private void BuildAndReplaceSelected()
        {
            var selected = new List<ScenePrefabGroup>();
            int totalObjects = 0;
            for (int i = 0; i < _groups.Count; i++)
            {
                if (_groups[i].IsSelected)
                {
                    if (!ValidateGroupBeforeBuild(_groups[i]))
                    {
                        return;
                    }

                    selected.Add(_groups[i]);
                    totalObjects += _groups[i].Instances.Count;
                }
            }

            if (selected.Count == 0)
            {
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "Пакетное создание префабов",
                    $"Будет создано/использовано префабов: {selected.Count}\n" +
                    $"Будет заменено объектов на сцене: {totalObjects}\n\n" +
                    "Все префабы сохраняются с трансформом (0,0,0), а положение копий на сцене сохранится. Копии получат имена в стиле Name, Name.1, Name.2. Действие поддерживает Undo (Ctrl+Z).",
                    "Выполнить",
                    "Отмена"))
            {
                return;
            }

            int ok = 0;
            var errors = new List<string>();
            for (int i = 0; i < selected.Count; i++)
            {
                if (ScenePrefabScanner.BuildPrefabAndReplace(selected[i], _overwriteToggle.value, out string err))
                {
                    ok++;
                }
                else
                {
                    errors.Add($"{selected[i].PrefabName}: {err}");
                }
            }

            if (errors.Count > 0)
            {
                EditorUtility.DisplayDialog(
                    "Результат",
                    $"Успешно обработано групп: {ok}\nОшибок: {errors.Count}\n\n" +
                    string.Join("\n", errors.GetRange(0, Math.Min(6, errors.Count))),
                    "ОК");
            }
            else
            {
                EditorUtility.DisplayDialog("Готово", $"Обработано префабов: {ok}.", "ОК");
            }

            ScanScene();
        }

        private void SwitchTab(bool showBuilder)
        {
            _builderTab.EnableInClassList("hidden", !showBuilder);
            _guideTab.EnableInClassList("hidden", showBuilder);
            _builderTabButton.EnableInClassList("tab-button-active", showBuilder);
            _guideTabButton.EnableInClassList("tab-button-active", !showBuilder);
        }

        private void BuildGuideTab()
        {
            _guideScrollView.Clear();

            VisualElement usage = EditorWindowUiHelper.CreateSection(
                _guideScrollView,
                "1. Как пользоваться инструментом (инструкция)");
            EditorWindowUiHelper.AddBullet(usage, "• Шаг 1 — Поиск на сцене: инструмент находит ВСЕ объекты на активной сцене, которые ещё не являются Regular/Variant префабами (включая модели, меши, Volume, свет, камеры, UI, скрипты и контейнеры).");
            EditorWindowUiHelper.AddBullet(usage, "• Шаг 2 — Группировка копий: одинаковые объекты в стиле Name, Name.1, Name.2 (а также Name (1)) автоматически группируются. В качестве эталона выбирается исходный объект без счётчика.");
            EditorWindowUiHelper.AddBullet(usage, "• Шаг 3 — Индивидуальная форма: у каждого объекта/группы есть своя карточка с типом, путём в иерархии, выбором эталона, полем «Имя» с проверкой стандарта и полем «Папка» с кнопкой «...».");
            EditorWindowUiHelper.AddBullet(usage, "• Шаг 4 — Создание и замена: нажмите «Создать и заменить» на нужной карточке или отметьте несколько и нажмите «Создать префабы и заменить». Служебные объекты (камеры, свет, пустые контейнеры) по умолчанию сняты с галочки для безопасности.");

            VisualElement behavior = EditorWindowUiHelper.CreateSection(
                _guideScrollView,
                "2. Что происходит при создании префаба");
            EditorWindowUiHelper.AddBullet(behavior, "• Префаб сохраняется на диск строго с трансформом Position (0,0,0), Rotation (0,0,0), Scale (1,1,1).");
            EditorWindowUiHelper.AddBullet(behavior, "• Все найденные копии на сцене заменяются инстансами нового префаба с сохранением позиции, поворота, масштаба, родителя, слоя, тега и Static-флагов.");
            EditorWindowUiHelper.AddBullet(behavior, "• Копии получают имена в проектном стиле: pf_name, pf_name.1, pf_name.2 и т.д.");
            EditorWindowUiHelper.AddBullet(behavior, "• Операция поддерживает отмену через Undo (Ctrl+Z).");
        }

        private static bool ValidateGroupBeforeBuild(ScenePrefabGroup group)
        {
            if (!AssetNamingRules.ValidateName(
                    group.PrefabName,
                    group.TargetCategory,
                    isSdfFontAsset: false,
                    out string err))
            {
                return EditorUtility.DisplayDialog(
                    "Имя префаба не по правилам",
                    $"Имя «{group.PrefabName}» нарушает стандарт ({err}).\nВсё равно продолжить?",
                    "Продолжить",
                    "Отмена");
            }

            return true;
        }
    }
}
