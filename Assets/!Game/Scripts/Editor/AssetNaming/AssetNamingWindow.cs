using System;
using System.Collections.Generic;
using System.IO;
using CoopGame.Editor.Core;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoopGame.Editor.AssetNaming
{
    public sealed class AssetNamingWindow : EditorWindow
    {
        private enum WindowTab
        {
            Checker,
            Exclusions,
            Settings,
            Rules
        }

        private const string DefaultRootFolder = "Assets/!Game";
        private const string AllCategoriesOption = "Все типы";

        private Button _checkerTabButton;
        private Button _exclusionsTabButton;
        private Button _settingsTabButton;
        private Button _rulesTabButton;
        private VisualElement _checkerTab;
        private VisualElement _exclusionsTab;
        private VisualElement _settingsTab;
        private VisualElement _rulesTab;

        private TextField _rootFolderField;
        private Button _browseFolderButton;
        private Button _scanButton;
        private TextField _searchField;
        private DropdownField _categoryFilterDropdown;
        private Toggle _showValidToggle;

        private Label _summaryLabel;
        private Button _setAllAutoButton;
        private Button _setAllIgnoreButton;
        private Button _applyButton;

        private VisualElement _exclusionObjectPickerHost;
        private ObjectField _exclusionObjectField;
        private Button _addPickedExclusionButton;
        private Button _addExcludedFolderButton;
        private Button _addExcludedAssetButton;
        private Button _addSelectedExclusionsButton;
        private Button _clearExclusionsButton;
        private VisualElement _exclusionsDropZone;
        private Label _exclusionsSummaryLabel;
        private ScrollView _exclusionsScrollView;

        private Toggle _ignoreTextureChannelSuffixToggle;
        private Label _textureSuffixSettingHint;
        private Button _resetSettingsButton;

        private ScrollView _issuesScrollView;
        private ScrollView _rulesScrollView;

        private readonly AssetNamingExclusionStore _exclusionStore = new AssetNamingExclusionStore();
        private readonly AssetNamingSettingsStore _settingsStore = new AssetNamingSettingsStore();
        private readonly List<AssetAuditItem> _allItems = new List<AssetAuditItem>();
        private readonly List<AssetAuditItem> _filteredItems = new List<AssetAuditItem>();
        private List<string> _categoryChoiceLabels;
        private int _excludedCount;

        private string _pendingInitialFolder;

        [MenuItem("Tools/CoopGame/Asset Naming Checker", false, 10)]
        public static void OpenWindow()
        {
            var window = GetWindow<AssetNamingWindow>();
            window.titleContent = new GUIContent("Asset Naming");
            window.minSize = new Vector2(760f, 520f);
        }

        [MenuItem("Assets/Check Asset Naming", false, 2000)]
        public static void OpenForSelectedFolder()
        {
            string selectedFolder = GetSelectedAssetsFolder();
            var window = GetWindow<AssetNamingWindow>();
            window.titleContent = new GUIContent("Asset Naming");
            window.minSize = new Vector2(760f, 520f);
            window.SetRootAndScan(selectedFolder);
        }

        [MenuItem("Assets/Check Asset Naming", true)]
        private static bool ValidateOpenForSelectedFolder()
        {
            return !string.IsNullOrEmpty(GetSelectedAssetsFolder());
        }

        [MenuItem("Assets/Exclude from Asset Naming", false, 2001)]
        public static void ExcludeSelectedFromProject()
        {
            var store = new AssetNamingExclusionStore();
            store.Load();

            int added = 0;
            UnityEngine.Object[] selected = Selection.objects;
            for (int i = 0; i < selected.Length; i++)
            {
                string path = AssetDatabase.GetAssetPath(selected[i]);
                if (store.AddPath(path))
                {
                    added++;
                }
            }

            AssetNamingWindow[] openWindows = Resources.FindObjectsOfTypeAll<AssetNamingWindow>();
            for (int i = 0; i < openWindows.Length; i++)
            {
                openWindows[i].ReloadExclusionsAndRescan();
            }

            if (added > 0)
            {
                Debug.Log($"[AssetNaming] Добавлено в исключения: {added}.");
            }
        }

        [MenuItem("Assets/Exclude from Asset Naming", true)]
        private static bool ValidateExcludeSelectedFromProject()
        {
            UnityEngine.Object[] selected = Selection.objects;
            for (int i = 0; i < selected.Length; i++)
            {
                string path = AssetNamingExclusionStore.NormalizeAssetPath(AssetDatabase.GetAssetPath(selected[i]));
                if (AssetNamingExclusionStore.IsValidProjectPath(path))
                {
                    return true;
                }
            }

            return false;
        }

        public void CreateGUI()
        {
            if (!EditorWindowUiHelper.TryLoadWindowUxml(
                    this,
                    "AssetNamingWindow.uxml",
                    ensureCommonStylesheet: false))
            {
                return;
            }

            _exclusionStore.Load();
            _settingsStore.Load();

            BindElements();
            SetupExclusionPicker();
            SetupFilterOptions();
            RegisterCallbacks();
            RefreshSettingsTab();
            BuildRulesTab();
            RefreshExclusionsTab();

            string startFolder = !string.IsNullOrEmpty(_pendingInitialFolder)
                ? _pendingInitialFolder
                : (AssetDatabase.IsValidFolder(DefaultRootFolder) ? DefaultRootFolder : "Assets");
            _pendingInitialFolder = null;

            _rootFolderField.value = startFolder;
            RunScan();
        }

        public void SetRootAndScan(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath))
            {
                return;
            }

            if (_rootFolderField == null)
            {
                _pendingInitialFolder = folderPath;
                return;
            }

            _rootFolderField.value = folderPath;
            SwitchTab(WindowTab.Checker);
            RunScan();
        }

        private void ReloadExclusionsAndRescan()
        {
            _exclusionStore.Load();
            if (_exclusionsScrollView != null)
            {
                RefreshExclusionsTab();
            }

            if (_rootFolderField != null)
            {
                RunScan();
            }
        }

        private void BindElements()
        {
            VisualElement root = rootVisualElement;

            _checkerTabButton = root.Q<Button>("checkerTabButton");
            _exclusionsTabButton = root.Q<Button>("exclusionsTabButton");
            _settingsTabButton = root.Q<Button>("settingsTabButton");
            _rulesTabButton = root.Q<Button>("rulesTabButton");
            _checkerTab = root.Q<VisualElement>("checkerTab");
            _exclusionsTab = root.Q<VisualElement>("exclusionsTab");
            _settingsTab = root.Q<VisualElement>("settingsTab");
            _rulesTab = root.Q<VisualElement>("rulesTab");

            _rootFolderField = root.Q<TextField>("rootFolderField");
            _browseFolderButton = root.Q<Button>("browseFolderButton");
            _scanButton = root.Q<Button>("scanButton");
            _searchField = root.Q<TextField>("searchField");
            _categoryFilterDropdown = root.Q<DropdownField>("categoryFilterDropdown");
            _showValidToggle = root.Q<Toggle>("showValidToggle");

            _summaryLabel = root.Q<Label>("summaryLabel");
            _setAllAutoButton = root.Q<Button>("setAllAutoButton");
            _setAllIgnoreButton = root.Q<Button>("setAllIgnoreButton");
            _applyButton = root.Q<Button>("applyButton");

            _exclusionObjectPickerHost = root.Q<VisualElement>("exclusionObjectPickerHost");
            _addPickedExclusionButton = root.Q<Button>("addPickedExclusionButton");
            _addExcludedFolderButton = root.Q<Button>("addExcludedFolderButton");
            _addExcludedAssetButton = root.Q<Button>("addExcludedAssetButton");
            _addSelectedExclusionsButton = root.Q<Button>("addSelectedExclusionsButton");
            _clearExclusionsButton = root.Q<Button>("clearExclusionsButton");
            _exclusionsDropZone = root.Q<VisualElement>("exclusionsDropZone");
            _exclusionsSummaryLabel = root.Q<Label>("exclusionsSummaryLabel");
            _exclusionsScrollView = root.Q<ScrollView>("exclusionsScrollView");

            _ignoreTextureChannelSuffixToggle = root.Q<Toggle>("ignoreTextureChannelSuffixToggle");
            _textureSuffixSettingHint = root.Q<Label>("textureSuffixSettingHint");
            _resetSettingsButton = root.Q<Button>("resetSettingsButton");

            _issuesScrollView = root.Q<ScrollView>("issuesScrollView");
            _rulesScrollView = root.Q<ScrollView>("rulesScrollView");
        }

        private void SetupExclusionPicker()
        {
            _exclusionObjectPickerHost.Clear();
            _exclusionObjectField = new ObjectField("Папка / Ассет")
            {
                objectType = typeof(UnityEngine.Object),
                allowSceneObjects = false
            };
            _exclusionObjectField.AddToClassList("exclusion-object-field");
            _exclusionObjectPickerHost.Add(_exclusionObjectField);
        }

        private void SetupFilterOptions()
        {
            _categoryChoiceLabels = new List<string>(AssetNamingRules.AllRules.Length);
            var filterChoices = new List<string>(AssetNamingRules.AllRules.Length + 1)
            {
                AllCategoriesOption
            };

            for (int i = 0; i < AssetNamingRules.AllRules.Length; i++)
            {
                NamingRuleDefinition rule = AssetNamingRules.AllRules[i];
                string label = FormatCategoryLabel(rule);
                _categoryChoiceLabels.Add(label);
                filterChoices.Add(label);
            }

            _categoryFilterDropdown.choices = filterChoices;
            _categoryFilterDropdown.value = AllCategoriesOption;
        }

        private void RegisterCallbacks()
        {
            _checkerTabButton.clicked += () => SwitchTab(WindowTab.Checker);
            _exclusionsTabButton.clicked += () => SwitchTab(WindowTab.Exclusions);
            _settingsTabButton.clicked += () => SwitchTab(WindowTab.Settings);
            _rulesTabButton.clicked += () => SwitchTab(WindowTab.Rules);

            _browseFolderButton.clicked += BrowseForAssetsFolder;
            _scanButton.clicked += RunScan;

            _searchField.RegisterValueChangedCallback(_ => RefreshList());
            _categoryFilterDropdown.RegisterValueChangedCallback(_ => RefreshList());
            _showValidToggle.RegisterValueChangedCallback(_ => RefreshList());

            _setAllAutoButton.clicked += SetAllFilteredAuto;
            _setAllIgnoreButton.clicked += SetAllFilteredIgnore;
            _applyButton.clicked += ApplySelectedActions;

            _addPickedExclusionButton.clicked += AddPickedExclusionObject;
            _addExcludedFolderButton.clicked += BrowseAndAddExcludedFolder;
            _addExcludedAssetButton.clicked += BrowseAndAddExcludedAsset;
            _addSelectedExclusionsButton.clicked += AddProjectSelectionToExclusions;
            _clearExclusionsButton.clicked += ClearAllExclusions;

            _ignoreTextureChannelSuffixToggle.RegisterValueChangedCallback(evt =>
            {
                _settingsStore.SetIgnoreTextureChannelSuffix(evt.newValue);
                OnSettingsChanged();
            });
            _resetSettingsButton.clicked += ResetSettingsToDefaults;

            RegisterExclusionsDragAndDrop(_exclusionsDropZone);
            RegisterExclusionsDragAndDrop(_exclusionsScrollView);
        }

        private void SwitchTab(WindowTab tab)
        {
            bool showChecker = tab == WindowTab.Checker;
            bool showExclusions = tab == WindowTab.Exclusions;
            bool showSettings = tab == WindowTab.Settings;
            bool showRules = tab == WindowTab.Rules;

            _checkerTab.EnableInClassList("hidden", !showChecker);
            _exclusionsTab.EnableInClassList("hidden", !showExclusions);
            _settingsTab.EnableInClassList("hidden", !showSettings);
            _rulesTab.EnableInClassList("hidden", !showRules);

            _checkerTabButton.EnableInClassList("tab-button-active", showChecker);
            _exclusionsTabButton.EnableInClassList("tab-button-active", showExclusions);
            _settingsTabButton.EnableInClassList("tab-button-active", showSettings);
            _rulesTabButton.EnableInClassList("tab-button-active", showRules);

            if (showExclusions)
            {
                _exclusionStore.RefreshMovedPaths(saveIfChanged: true);
                RefreshExclusionsTab();
            }
            else if (showSettings)
            {
                RefreshSettingsTab();
            }
        }

        private void BrowseForAssetsFolder()
        {
            string startDir = Application.dataPath;
            string current = _rootFolderField.value?.Trim() ?? string.Empty;
            if (current.StartsWith("Assets/", StringComparison.Ordinal))
            {
                string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
                string candidate = string.IsNullOrEmpty(projectRoot)
                    ? string.Empty
                    : Path.Combine(projectRoot, current);
                if (Directory.Exists(candidate))
                {
                    startDir = candidate;
                }
            }

            string picked = EditorUtility.OpenFolderPanel(
                "Выберите папку внутри Assets",
                startDir,
                string.Empty);

            if (string.IsNullOrEmpty(picked))
            {
                return;
            }

            string normalizedPicked = picked.Replace('\\', '/');
            string normalizedDataPath = Application.dataPath.Replace('\\', '/');

            if (!normalizedPicked.StartsWith(normalizedDataPath, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog(
                    "Неверная папка",
                    "Нужно выбрать папку внутри каталога Assets текущего проекта.",
                    "ОК");
                return;
            }

            string relative = "Assets" + normalizedPicked.Substring(normalizedDataPath.Length);
            _rootFolderField.value = relative.TrimEnd('/');
            RunScan();
        }

        private void RunScan()
        {
            string folder = _rootFolderField.value?.Trim().Replace('\\', '/').TrimEnd('/');
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder))
            {
                _allItems.Clear();
                _excludedCount = 0;
                RefreshList();
                _summaryLabel.text = $"Папка не найдена: {folder}";
                return;
            }

            _allItems.Clear();
            _allItems.AddRange(AssetNamingScanner.ScanFolder(
                folder,
                _exclusionStore,
                _settingsStore.RequireTextureChannelSuffix,
                out _excludedCount));
            RefreshExclusionsTab();
            RefreshList();
        }

        private void RefreshList()
        {
            _filteredItems.Clear();
            _issuesScrollView.Clear();

            string search = _searchField.value?.Trim() ?? string.Empty;
            string selectedCategoryFilter = _categoryFilterDropdown.value ?? AllCategoriesOption;
            bool showValid = _showValidToggle.value;

            int invalidCount = 0;

            for (int i = 0; i < _allItems.Count; i++)
            {
                AssetAuditItem item = _allItems[i];
                if (!item.IsValid)
                {
                    invalidCount++;
                }

                if (!showValid && item.IsValid)
                {
                    continue;
                }

                if (selectedCategoryFilter != AllCategoriesOption)
                {
                    string itemCategoryLabel = FormatCategoryLabel(AssetNamingRules.GetRule(item.Category));
                    if (!string.Equals(itemCategoryLabel, selectedCategoryFilter, StringComparison.Ordinal))
                    {
                        continue;
                    }
                }

                if (!string.IsNullOrEmpty(search) &&
                    item.AssetPath.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    item.SuggestedName.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                _filteredItems.Add(item);
            }

            if (_filteredItems.Count == 0)
            {
                var empty = new VisualElement();
                empty.AddToClassList("empty-state");

                string message = _allItems.Count == 0
                    ? "В выбранной папке не найдено целевых ассетов."
                    : (invalidCount == 0
                        ? "Все проверенные файлы названы по правилам!"
                        : "Нет файлов, подходящих под текущий фильтр.");

                var label = new Label(message);
                label.AddToClassList("empty-state-label");
                empty.Add(label);
                _issuesScrollView.Add(empty);
            }
            else
            {
                for (int i = 0; i < _filteredItems.Count; i++)
                {
                    _issuesScrollView.Add(BuildIssueRow(_filteredItems[i]));
                }
            }

            UpdateSummaryAndApplyButton(invalidCount);
        }

        private VisualElement BuildIssueRow(AssetAuditItem item)
        {
            var row = new VisualElement();
            row.AddToClassList("issue-row");
            row.AddToClassList(item.IsValid ? "issue-row-valid" : "issue-row-invalid");

            // Top section: file info + category dropdown
            var top = new VisualElement();
            top.AddToClassList("issue-top");

            var info = new VisualElement();
            info.AddToClassList("issue-file-info");

            var nameRow = new VisualElement();
            nameRow.AddToClassList("issue-name-row");

            var linkButton = new Button(() => PingAndSelectAsset(item.AssetPath))
            {
                text = item.FileNameWithoutExt + item.Extension,
                tooltip = "Нажать, чтобы выделить файл в Project"
            };
            linkButton.AddToClassList("asset-link-button");

            var badge = new Label(item.IsValid ? "OK" : "ОШИБКА");
            badge.AddToClassList("status-badge");
            badge.AddToClassList(item.IsValid ? "badge-ok" : "badge-err");

            nameRow.Add(badge);
            nameRow.Add(linkButton);

            var pathLabel = new Label(item.FolderPath);
            pathLabel.AddToClassList("issue-path-label");

            var reasonLabel = new Label(item.IsValid
                ? "Соответствует правилам именования"
                : $"Причина: {item.ErrorReason}");
            if (!item.IsValid)
            {
                reasonLabel.AddToClassList("issue-reason-label");
            }
            else
            {
                reasonLabel.AddToClassList("issue-path-label");
            }

            info.Add(nameRow);
            info.Add(pathLabel);
            info.Add(reasonLabel);

            var rightControls = new VisualElement();
            rightControls.AddToClassList("issue-right-controls");

            var categoryDropdown = new DropdownField(
                _categoryChoiceLabels,
                Array.FindIndex(AssetNamingRules.AllRules, r => r.Category == item.Category));
            categoryDropdown.AddToClassList("issue-category-dropdown");
            categoryDropdown.tooltip = "При необходимости смените тип ассета (например, Модель -> Коллизия или Звук -> Музыка)";

            var excludeAssetBtn = new Button(() => ExcludePathAndRescan(item.AssetPath))
            {
                text = "Искл. файл",
                tooltip = $"Исключить этот файл из проверки:\n{item.AssetPath}"
            };
            excludeAssetBtn.AddToClassList("exclude-inline-btn");

            rightControls.Add(categoryDropdown);
            rightControls.Add(excludeAssetBtn);

            if (!string.IsNullOrEmpty(item.FolderPath))
            {
                var excludeFolderBtn = new Button(() => ExcludePathAndRescan(item.FolderPath))
                {
                    text = "Искл. папку",
                    tooltip = $"Исключить всю папку и её подпапки из проверки:\n{item.FolderPath}"
                };
                excludeFolderBtn.AddToClassList("exclude-inline-btn");
                rightControls.Add(excludeFolderBtn);
            }

            top.Add(info);
            top.Add(rightControls);
            row.Add(top);

            if (item.IsValid)
            {
                categoryDropdown.RegisterValueChangedCallback(evt =>
                {
                    int idx = _categoryChoiceLabels.IndexOf(evt.newValue);
                    if (idx >= 0)
                    {
                        item.SetCategory(AssetNamingRules.AllRules[idx].Category);
                        RefreshList();
                    }
                });
                return row;
            }

            // Bottom section: user choice (Ignore / Auto / Manual)
            var bottom = new VisualElement();
            bottom.AddToClassList("issue-bottom");

            var actionGroup = new VisualElement();
            actionGroup.AddToClassList("action-group");

            var ignoreBtn = new Button { text = "Ничего" };
            var autoBtn = new Button { text = "Авто" };
            var manualBtn = new Button { text = "Вручную" };

            ignoreBtn.AddToClassList("action-btn");
            autoBtn.AddToClassList("action-btn");
            manualBtn.AddToClassList("action-btn");

            actionGroup.Add(ignoreBtn);
            actionGroup.Add(autoBtn);
            actionGroup.Add(manualBtn);

            var autoPreviewLabel = new Label($"→ {item.SuggestedName}{item.Extension}");
            autoPreviewLabel.AddToClassList("suggestion-preview");

            var manualContainer = new VisualElement();
            manualContainer.AddToClassList("manual-container");

            var manualField = new TextField { value = item.ManualName };
            manualField.AddToClassList("manual-input");

            var manualValidationLabel = new Label();
            manualContainer.Add(manualField);
            manualContainer.Add(manualValidationLabel);

            void UpdateManualValidation()
            {
                string candidate = item.ManualName?.Trim() ?? string.Empty;
                bool valid = AssetNamingRules.ValidateName(
                    candidate,
                    item.Category,
                    item.IsSdfFont,
                    _settingsStore.RequireTextureChannelSuffix,
                    out string err);

                manualValidationLabel.RemoveFromClassList("manual-validation-ok");
                manualValidationLabel.RemoveFromClassList("manual-validation-err");

                if (valid)
                {
                    manualValidationLabel.text = "Имя корректно";
                    manualValidationLabel.AddToClassList("manual-validation-ok");
                }
                else
                {
                    manualValidationLabel.text = err;
                    manualValidationLabel.AddToClassList("manual-validation-err");
                }
            }

            void SyncActionVisuals()
            {
                ignoreBtn.EnableInClassList(
                    "action-btn-ignore-active",
                    item.Action == ResolutionAction.Ignore);
                autoBtn.EnableInClassList(
                    "action-btn-auto-active",
                    item.Action == ResolutionAction.AutoRename);
                manualBtn.EnableInClassList(
                    "action-btn-manual-active",
                    item.Action == ResolutionAction.ManualRename);

                autoPreviewLabel.EnableInClassList(
                    "hidden",
                    item.Action == ResolutionAction.ManualRename);
                manualContainer.EnableInClassList(
                    "hidden",
                    item.Action != ResolutionAction.ManualRename);

                if (item.Action == ResolutionAction.ManualRename)
                {
                    UpdateManualValidation();
                }

                UpdateSummaryAndApplyButton();
            }

            ignoreBtn.clicked += () =>
            {
                item.Action = ResolutionAction.Ignore;
                SyncActionVisuals();
            };

            autoBtn.clicked += () =>
            {
                item.Action = ResolutionAction.AutoRename;
                SyncActionVisuals();
            };

            manualBtn.clicked += () =>
            {
                item.Action = ResolutionAction.ManualRename;
                if (string.IsNullOrWhiteSpace(item.ManualName))
                {
                    item.ManualName = item.SuggestedName;
                    manualField.SetValueWithoutNotify(item.ManualName);
                }

                SyncActionVisuals();
            };

            manualField.RegisterValueChangedCallback(evt =>
            {
                item.ManualName = evt.newValue;
                UpdateManualValidation();
            });

            categoryDropdown.RegisterValueChangedCallback(evt =>
            {
                int idx = _categoryChoiceLabels.IndexOf(evt.newValue);
                if (idx >= 0)
                {
                    item.SetCategory(AssetNamingRules.AllRules[idx].Category);
                    RefreshList();
                }
            });

            bottom.Add(actionGroup);
            bottom.Add(autoPreviewLabel);
            bottom.Add(manualContainer);
            row.Add(bottom);

            SyncActionVisuals();
            return row;
        }

        private void SetAllFilteredAuto()
        {
            for (int i = 0; i < _filteredItems.Count; i++)
            {
                if (!_filteredItems[i].IsValid)
                {
                    _filteredItems[i].Action = ResolutionAction.AutoRename;
                }
            }

            RefreshList();
        }

        private void SetAllFilteredIgnore()
        {
            for (int i = 0; i < _filteredItems.Count; i++)
            {
                _filteredItems[i].Action = ResolutionAction.Ignore;
            }

            RefreshList();
        }

        private void UpdateSummaryAndApplyButton(int? knownInvalidCount = null)
        {
            int invalidCount = knownInvalidCount ?? 0;
            if (!knownInvalidCount.HasValue)
            {
                for (int i = 0; i < _allItems.Count; i++)
                {
                    if (!_allItems[i].IsValid)
                    {
                        invalidCount++;
                    }
                }
            }

            int pendingRenames = 0;
            for (int i = 0; i < _allItems.Count; i++)
            {
                if (_allItems[i].Action != ResolutionAction.Ignore)
                {
                    pendingRenames++;
                }
            }

            string excludedSuffix = _excludedCount > 0 ? $" | Исключено: {_excludedCount}" : string.Empty;
            _summaryLabel.text =
                $"Всего: {_allItems.Count} | С ошибками: {invalidCount} | К переименованию: {pendingRenames}{excludedSuffix}";
            _applyButton.text = $"Применить выбранные ({pendingRenames})";
            _applyButton.SetEnabled(pendingRenames > 0);
        }

        private void ExcludePathAndRescan(string assetOrFolderPath)
        {
            if (_exclusionStore.AddPath(assetOrFolderPath))
            {
                RunScan();
            }
        }

        private void AddPickedExclusionObject()
        {
            UnityEngine.Object picked = _exclusionObjectField?.value;
            if (picked == null)
            {
                return;
            }

            string path = AssetDatabase.GetAssetPath(picked);
            if (!AssetNamingExclusionStore.IsValidProjectPath(AssetNamingExclusionStore.NormalizeAssetPath(path)))
            {
                EditorUtility.DisplayDialog(
                    "Неверный объект",
                    "Выберите папку или ассет внутри каталога Assets.",
                    "ОК");
                return;
            }

            _exclusionObjectField.value = null;
            if (_exclusionStore.AddPath(path))
            {
                RunScan();
            }
            else
            {
                RefreshExclusionsTab();
            }
        }

        private void BrowseAndAddExcludedFolder()
        {
            string startDir = GetDefaultBrowseDirectory();
            string picked = EditorUtility.OpenFolderPanel(
                "Выберите папку для исключения",
                startDir,
                string.Empty);

            if (string.IsNullOrEmpty(picked))
            {
                return;
            }

            if (!TryConvertDiskPathToAssetsPath(picked, out string relativePath))
            {
                EditorUtility.DisplayDialog(
                    "Неверная папка",
                    "Нужно выбрать папку внутри каталога Assets текущего проекта.",
                    "ОК");
                return;
            }

            if (_exclusionStore.AddPath(relativePath))
            {
                RunScan();
            }
            else
            {
                RefreshExclusionsTab();
            }
        }

        private void BrowseAndAddExcludedAsset()
        {
            string startDir = GetDefaultBrowseDirectory();
            string picked = EditorUtility.OpenFilePanel(
                "Выберите ассет для исключения",
                startDir,
                string.Empty);

            if (string.IsNullOrEmpty(picked))
            {
                return;
            }

            if (!TryConvertDiskPathToAssetsPath(picked, out string relativePath))
            {
                EditorUtility.DisplayDialog(
                    "Неверный файл",
                    "Нужно выбрать файл внутри каталога Assets текущего проекта.",
                    "ОК");
                return;
            }

            if (_exclusionStore.AddPath(relativePath))
            {
                RunScan();
            }
            else
            {
                RefreshExclusionsTab();
            }
        }

        private void AddProjectSelectionToExclusions()
        {
            UnityEngine.Object[] selected = Selection.objects;
            int added = 0;

            for (int i = 0; i < selected.Length; i++)
            {
                string path = AssetDatabase.GetAssetPath(selected[i]);
                if (_exclusionStore.AddPath(path))
                {
                    added++;
                }
            }

            if (added > 0)
            {
                RunScan();
            }
            else if (selected.Length == 0)
            {
                EditorUtility.DisplayDialog(
                    "Ничего не выделено",
                    "Выделите одну или несколько папок/файлов в окне Project и нажмите кнопку снова.",
                    "ОК");
            }
        }

        private void ClearAllExclusions()
        {
            if (_exclusionStore.Entries.Count == 0)
            {
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "Очистить исключения",
                $"Удалить все исключения ({_exclusionStore.Entries.Count})?",
                "Очистить",
                "Отмена");

            if (!confirmed)
            {
                return;
            }

            _exclusionStore.Clear();
            RunScan();
        }

        private void RegisterExclusionsDragAndDrop(VisualElement target)
        {
            target.RegisterCallback<DragEnterEvent>(_ =>
            {
                if (HasValidDraggedProjectPaths())
                {
                    _exclusionsDropZone.AddToClassList("drop-zone-active");
                }
            });

            target.RegisterCallback<DragLeaveEvent>(_ =>
            {
                _exclusionsDropZone.RemoveFromClassList("drop-zone-active");
            });

            target.RegisterCallback<DragUpdatedEvent>(evt =>
            {
                if (HasValidDraggedProjectPaths())
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    _exclusionsDropZone.AddToClassList("drop-zone-active");
                    evt.StopPropagation();
                }
            });

            target.RegisterCallback<DragPerformEvent>(evt =>
            {
                _exclusionsDropZone.RemoveFromClassList("drop-zone-active");
                if (!HasValidDraggedProjectPaths())
                {
                    return;
                }

                DragAndDrop.AcceptDrag();
                int added = AddDraggedProjectPaths();
                if (added > 0)
                {
                    RunScan();
                }

                evt.StopPropagation();
            });
        }

        private static bool HasValidDraggedProjectPaths()
        {
            UnityEngine.Object[] refs = DragAndDrop.objectReferences;
            if (refs != null)
            {
                for (int i = 0; i < refs.Length; i++)
                {
                    string path = AssetNamingExclusionStore.NormalizeAssetPath(AssetDatabase.GetAssetPath(refs[i]));
                    if (AssetNamingExclusionStore.IsValidProjectPath(path))
                    {
                        return true;
                    }
                }
            }

            string[] paths = DragAndDrop.paths;
            if (paths != null)
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    string normalized = AssetNamingExclusionStore.NormalizeAssetPath(paths[i]);
                    if (AssetNamingExclusionStore.IsValidProjectPath(normalized))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private int AddDraggedProjectPaths()
        {
            int added = 0;
            UnityEngine.Object[] refs = DragAndDrop.objectReferences;
            if (refs != null)
            {
                for (int i = 0; i < refs.Length; i++)
                {
                    string path = AssetDatabase.GetAssetPath(refs[i]);
                    if (_exclusionStore.AddPath(path))
                    {
                        added++;
                    }
                }
            }

            string[] paths = DragAndDrop.paths;
            if (paths != null)
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    if (_exclusionStore.AddPath(paths[i]))
                    {
                        added++;
                    }
                }
            }

            return added;
        }

        private void OnSettingsChanged()
        {
            RefreshSettingsTab();

            bool requireTextureSuffix = _settingsStore.RequireTextureChannelSuffix;
            for (int i = 0; i < _allItems.Count; i++)
            {
                _allItems[i].Recalculate(requireTextureSuffix);
            }

            BuildRulesTab();
            RefreshList();
        }

        private void ResetSettingsToDefaults()
        {
            _settingsStore.ResetToDefaults();
            OnSettingsChanged();
        }

        private void RefreshSettingsTab()
        {
            bool ignoreSuffix = _settingsStore.Settings.ignoreTextureChannelSuffix;
            _ignoreTextureChannelSuffixToggle?.SetValueWithoutNotify(ignoreSuffix);

            if (_textureSuffixSettingHint != null)
            {
                _textureSuffixSettingHint.text = ignoreSuffix
                    ? "Сейчас включено: текстурам (t_) достаточно префикса t_ и snake_case (например, t_wood_wall). «Авто» не добавляет _bc/_n принудительно, но сохраняет суффикс, если он уже есть в названии."
                    : "Сейчас выключено (строгий режим): текстуры t_ обязаны иметь суффикс канала (_bc, _n, _ms и т.д.). Если суффикса нет, «Авто» подставит _bc или _n.";
            }
        }

        private void RefreshExclusionsTab()
        {
            IReadOnlyList<AssetNamingExclusionEntry> entries = _exclusionStore.Entries;
            _exclusionsTabButton.text = entries.Count > 0
                ? $"Исключения ({entries.Count})"
                : "Исключения";

            _clearExclusionsButton.SetEnabled(entries.Count > 0);
            _exclusionsScrollView.Clear();

            int folderCount = 0;
            int assetCount = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].isFolder)
                {
                    folderCount++;
                }
                else
                {
                    assetCount++;
                }
            }

            _exclusionsSummaryLabel.text = entries.Count == 0
                ? "Исключений нет"
                : $"Всего исключений: {entries.Count} | Папок: {folderCount} | Ассетов: {assetCount}";

            if (entries.Count == 0)
            {
                var empty = new VisualElement();
                empty.AddToClassList("empty-state");
                var label = new Label("Список исключений пуст. Добавьте папку/ассет выше, перетащите из Project или нажмите «Искл. файл / Искл. папку» в списке проверки.");
                label.AddToClassList("empty-state-label");
                empty.Add(label);
                _exclusionsScrollView.Add(empty);
                return;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                int entryIndex = i;
                AssetNamingExclusionEntry entry = entries[i];
                bool exists = _exclusionStore.ExistsInProject(entry);

                var row = new VisualElement();
                row.AddToClassList("exclusion-row");
                if (!exists)
                {
                    row.AddToClassList("exclusion-row-missing");
                }
                else
                {
                    row.AddToClassList(entry.isFolder ? "exclusion-row-folder" : "exclusion-row-asset");
                }

                var info = new VisualElement();
                info.AddToClassList("exclusion-row-info");

                var typeBadge = new Label(entry.isFolder ? "ПАПКА" : "АССЕТ");
                typeBadge.AddToClassList("status-badge");
                typeBadge.AddToClassList(entry.isFolder ? "badge-folder" : "badge-asset");
                info.Add(typeBadge);

                if (!exists)
                {
                    var missingBadge = new Label("НЕ НАЙДЕН");
                    missingBadge.AddToClassList("status-badge");
                    missingBadge.AddToClassList("badge-missing");
                    info.Add(missingBadge);
                }

                var pathButton = new Button(() => PingAndSelectAsset(entry.path))
                {
                    text = entry.path,
                    tooltip = exists ? "Нажать, чтобы выделить в Project" : "Объект не найден в проекте (возможно удалён)"
                };
                pathButton.AddToClassList("asset-link-button");
                info.Add(pathButton);

                var removeButton = new Button(() =>
                {
                    if (_exclusionStore.RemoveAt(entryIndex))
                    {
                        RunScan();
                    }
                })
                {
                    text = "Убрать",
                    tooltip = "Вернуть в проверку именования"
                };
                removeButton.AddToClassList("exclusion-remove-btn");

                row.Add(info);
                row.Add(removeButton);
                _exclusionsScrollView.Add(row);
            }
        }

        private string GetDefaultBrowseDirectory()
        {
            string current = _rootFolderField?.value?.Trim() ?? string.Empty;
            if (current.StartsWith("Assets/", StringComparison.Ordinal))
            {
                string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
                string candidate = string.IsNullOrEmpty(projectRoot)
                    ? string.Empty
                    : Path.Combine(projectRoot, current);
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }

            return Application.dataPath;
        }

        private static bool TryConvertDiskPathToAssetsPath(string diskPath, out string relativeAssetsPath)
        {
            relativeAssetsPath = string.Empty;
            if (string.IsNullOrEmpty(diskPath))
            {
                return false;
            }

            string normalizedPicked = diskPath.Replace('\\', '/');
            string normalizedDataPath = Application.dataPath.Replace('\\', '/');

            if (!normalizedPicked.StartsWith(normalizedDataPath, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            relativeAssetsPath = ("Assets" + normalizedPicked.Substring(normalizedDataPath.Length)).TrimEnd('/');
            return true;
        }

        private void ApplySelectedActions()
        {
            int autoCount = 0;
            int manualCount = 0;
            int ignoreCount = 0;
            var invalidManualNames = new List<string>();

            for (int i = 0; i < _allItems.Count; i++)
            {
                AssetAuditItem item = _allItems[i];
                switch (item.Action)
                {
                    case ResolutionAction.AutoRename:
                        autoCount++;
                        break;
                    case ResolutionAction.ManualRename:
                        manualCount++;
                        string candidate = item.ManualName?.Trim() ?? string.Empty;
                        if (!AssetNamingRules.ValidateName(
                            candidate,
                            item.Category,
                            item.IsSdfFont,
                            _settingsStore.RequireTextureChannelSuffix,
                            out _))
                        {
                            invalidManualNames.Add($"{item.FileNameWithoutExt} -> «{candidate}»");
                        }

                        break;
                    default:
                        if (!item.IsValid)
                        {
                            ignoreCount++;
                        }

                        break;
                }
            }

            int totalToRename = autoCount + manualCount;
            if (totalToRename == 0)
            {
                return;
            }

            if (invalidManualNames.Count > 0)
            {
                string previewList = string.Join("\n", invalidManualNames.GetRange(0, Math.Min(5, invalidManualNames.Count)));
                bool proceedWithInvalidManual = EditorUtility.DisplayDialog(
                    "Некоторые ручные имена не по правилам",
                    $"Следующие имена, заданные вручную, не проходят проверку:\n\n{previewList}\n\nВсё равно переименовать?",
                    "Всё равно переименовать",
                    "Вернуться и поправить");

                if (!proceedWithInvalidManual)
                {
                    return;
                }
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "Подтверждение переименования",
                $"Будет переименовано файлов: {totalToRename}\n" +
                $"• Автоматически по правилам: {autoCount}\n" +
                $"• Вручную: {manualCount}\n" +
                $"• Пропущено (Ничего): {ignoreCount}\n\n" +
                "Ссылки внутри сцен, префабов и материалов сохранятся (используется AssetDatabase.RenameAsset).",
                "Применить",
                "Отмена");

            if (!confirmed)
            {
                return;
            }

            AssetNamingScanner.ApplyRenames(
                _allItems,
                out int renamedCount,
                out int failedCount,
                out List<string> errors);

            if (failedCount > 0)
            {
                string errorSummary = string.Join("\n", errors.GetRange(0, Math.Min(8, errors.Count)));
                EditorUtility.DisplayDialog(
                    "Результат переименования",
                    $"Успешно переименовано: {renamedCount}\nОшибок: {failedCount}\n\n{errorSummary}",
                    "ОК");
            }
            else
            {
                EditorUtility.DisplayDialog(
                    "Готово",
                    $"Успешно переименовано файлов: {renamedCount}.",
                    "ОК");
            }

            RunScan();
        }

        private void BuildRulesTab()
        {
            _rulesScrollView.Clear();

            // Section 1: How to use the tool (step-by-step)
            var usageSection = CreateRulesSection("1. Как пользоваться инструментом (инструкция)");
            AddRuleBullet(usageSection, "• Шаг 1 — Папка: выберите корневую папку (по умолчанию Assets/!Game) или нажмите ПКМ по любой папке в Project -> Check Asset Naming, затем «Сканировать».");
            AddRuleBullet(usageSection, "• Шаг 2 — Тип файла: инструмент сам определяет тип (модель, коллизия, префаб, Box Volume, текстура, звук, музыка и др.). Если автодетект ошибся, смените тип в выпадающем списке справа в строке — подсказка имени сразу пересчитается.");
            AddRuleBullet(usageSection, "• Шаг 3 — Выбор действия по каждому файлу:");
            AddRuleBullet(usageSection, "    — «Ничего»: оставить файл как есть (стоит по умолчанию, без вашего решения ничего не меняется).");
            AddRuleBullet(usageSection, "    — «Авто»: переименовать в предложенное имя по правилам (с транслитерацией, удалением старых суффиксов _Model/_Prefab и добавлением нужного префикса/суффикса).");
            AddRuleBullet(usageSection, "    — «Вручную»: открыть поле ввода и задать своё имя с живой проверкой корректности.");
            AddRuleBullet(usageSection, "• Шаг 4 — Применение: нажмите «Применить выбранные» и подтвердите список в диалоге. Переименование идёт через AssetDatabase.RenameAsset — ссылки в сценах, префабах и материалах сохраняются.");
            AddRuleBullet(usageSection, "• Навигация: клик по имени файла в списке подсветит и выделит его в окне Project.");
            AddRuleBullet(usageSection, "• Исключения: чтобы пропускать сторонние паки, тестовые папки или отдельные файлы, нажмите «Искл. файл» / «Искл. папку» прямо в строке, используйте ПКМ в Project -> Exclude from Asset Naming или настройте список во вкладке «Исключения» (поддерживается Drag & Drop). Список хранится в ProjectSettings/AssetNamingExclusions.json.");
            _rulesScrollView.Add(usageSection);

            // Section 2: General formula & snake_case rules
            var generalSection = CreateRulesSection("2. Общий формат и базовые правила snake_case");
            var formula = new Label("<префикс>_<объект_или_тема>_<уточнение>_<суффикс>");
            formula.AddToClassList("formula-box");
            generalSection.Add(formula);

            AddRuleBullet(generalSection, "• Стиль: строгий snake_case — только строчные латинские буквы a-z, цифры 0-9 и нижнее подчёркивание _. Запрещены заглавные буквы, пробелы, дефисы, точки, скобки (1) и кириллица.");
            AddRuleBullet(generalSection, "• Порядок: от общего к частному (сначала объект/система, затем уточнение, в конце роль/номер), например: mdl_crate_wood_01, sfx_crate_break_01.");
            AddRuleBullet(generalSection, "• Нумерация: с ведущим нулём (_01, _02, _03), чтобы сортировка не ломалась после _09.");
            AddRuleBullet(generalSection, "• Коллизии (col_): упрощённые меши коллизий именуются с префиксом col_ (например, col_crate_wood рядом с mdl_crate_wood).");
            AddRuleBullet(generalSection, "• Volume: профиль постобработки (VolumeProfile) получает vp_ (vp_hall), а префаб с Volume / Box Volume — уточнение префаба pf_vol_ (pf_vol_hall).");
            string textureSuffixRuleText = _settingsStore.RequireTextureChannelSuffix
                ? "• Текстуры (t_) vs Спрайты (spr_) vs Атласы (atl_): если картинка идёт в 3D-материал/шейдер — это t_ с обязательным суффиксом канала (_bc, _n, _ms и т.д.). Если Texture Type = Sprite (UI / 2D) — это spr_. Для Unity SpriteAtlas — atl_."
                : "• Текстуры (t_) vs Спрайты (spr_) vs Атласы (atl_): если картинка идёт в 3D-материал/шейдер — это t_ (суффикс канала _bc, _n, _ms сейчас необязателен — настраивается во вкладке «Настройки»). Если Texture Type = Sprite (UI / 2D) — это spr_. Для Unity SpriteAtlas — atl_.";
            AddRuleBullet(generalSection, textureSuffixRuleText);
            AddRuleBullet(generalSection, "• Важно: C#-скрипты (.cs) в snake_case НЕ переименовываются — они должны оставаться в PascalCase под имя класса.");
            _rulesScrollView.Add(generalSection);

            // Section 3: Asset prefixes table
            var prefixesSection = CreateRulesSection($"3. Префиксы по типам файлов ({AssetNamingRules.AllRules.Length} категорий без пересечений)");
            for (int i = 0; i < AssetNamingRules.AllRules.Length; i++)
            {
                NamingRuleDefinition rule = AssetNamingRules.AllRules[i];
                var row = new VisualElement();
                row.AddToClassList("rule-table-row");
                if (i % 2 == 1)
                {
                    row.AddToClassList("rule-table-row-alt");
                }

                var colPrefix = new Label(rule.Prefix);
                colPrefix.AddToClassList("rule-col-prefix");

                var colType = new Label(rule.DisplayName);
                colType.AddToClassList("rule-col-type");

                var colDesc = new Label(rule.Description);
                colDesc.AddToClassList("rule-col-desc");

                var colExample = new Label(rule.Examples);
                colExample.AddToClassList("rule-col-example");

                row.Add(colPrefix);
                row.Add(colType);
                row.Add(colDesc);
                row.Add(colExample);
                prefixesSection.Add(row);
            }

            _rulesScrollView.Add(prefixesSection);

            // Section 4: Texture, Font & extra suffixes
            var suffixSection = CreateRulesSection("4. Суффиксы для текстур (t_), шрифтов (fnt_) и вариантов");
            for (int i = 0; i < AssetNamingRules.TextureChannelSuffixes.Length; i++)
            {
                SuffixDefinition suffix = AssetNamingRules.TextureChannelSuffixes[i];
                var row = new VisualElement();
                row.AddToClassList("rule-table-row");
                if (i % 2 == 1)
                {
                    row.AddToClassList("rule-table-row-alt");
                }

                var colSuffix = new Label(suffix.Suffix);
                colSuffix.AddToClassList("rule-col-prefix");

                var colMeaning = new Label(suffix.Meaning);
                colMeaning.AddToClassList("rule-col-desc");

                var colExample = new Label(suffix.Example);
                colExample.AddToClassList("rule-col-example");

                row.Add(colSuffix);
                row.Add(colMeaning);
                row.Add(colExample);
                suffixSection.Add(row);
            }

            var fontRow = new VisualElement();
            fontRow.AddToClassList("rule-table-row");
            var fntSuffix = new Label("_sdf");
            fntSuffix.AddToClassList("rule-col-prefix");
            var fntMeaning = new Label("TextMeshPro / TextCore FontAsset (в отличие от исходника .ttf/.otf)");
            fntMeaning.AddToClassList("rule-col-desc");
            var fntExample = new Label("fnt_roboto_regular_sdf");
            fntExample.AddToClassList("rule-col-example");
            fontRow.Add(fntSuffix);
            fontRow.Add(fntMeaning);
            fontRow.Add(fntExample);
            suffixSection.Add(fontRow);

            var lodRow = new VisualElement();
            lodRow.AddToClassList("rule-table-row");
            lodRow.AddToClassList("rule-table-row-alt");
            var lodSuffix = new Label("_lod0 / _01");
            lodSuffix.AddToClassList("rule-col-prefix");
            var lodMeaning = new Label("Уровни детализации модели (_lod0, _lod1) и вариации ассетов (_01, _02)");
            lodMeaning.AddToClassList("rule-col-desc");
            var lodExample = new Label("mdl_rock_lod0, sfx_step_01");
            lodExample.AddToClassList("rule-col-example");
            lodRow.Add(lodSuffix);
            lodRow.Add(lodMeaning);
            lodRow.Add(lodExample);
            suffixSection.Add(lodRow);

            _rulesScrollView.Add(suffixSection);

            // Section 5: Bundle example + folders note
            var bundleSection = CreateRulesSection("5. Пример связки одного объекта (деревянный ящик) и папок");
            AddRuleBullet(bundleSection, "• mdl_crate_wood.fbx -> Art/Models/Objects/Crates/Wooden (визуальная 3D-модель)");
            AddRuleBullet(bundleSection, "• col_crate_wood.fbx -> Art/Models/Objects/Crates/Wooden (упрощённый меш коллизии)");
            AddRuleBullet(bundleSection, "• pf_crate_wood.prefab -> Art/Prefabs/Objects/Crates/Wooden (готовый префаб)");
            AddRuleBullet(bundleSection, "• mat_crate_wood.mat -> Art/Materials/Objects/Crates/Wooden (материал)");
            AddRuleBullet(bundleSection, "• t_crate_wood_bc.png / _n.png / _ms.png -> Art/Textures/Objects/Crates/Wooden (текстуры)");
            AddRuleBullet(bundleSection, "• sfx_crate_wood_hit_01.wav -> Art/Audio/Sounds/Objects/Crates/Wooden (звук удара)");
            AddRuleBullet(bundleSection, "• data_crate_wood.asset -> Data/Objects/Crates/Wooden (конфиг ScriptableObject)");
            AddRuleBullet(bundleSection, "• Для автоматической раскладки связанных файлов по таким папкам используйте Tools -> CoopGame -> Asset Folder Organizer.");
            _rulesScrollView.Add(bundleSection);
        }

        private static VisualElement CreateRulesSection(string titleText)
        {
            var section = new VisualElement();
            section.AddToClassList("rules-section");

            var title = new Label(titleText);
            title.AddToClassList("section-title");
            section.Add(title);
            return section;
        }

        private static void AddRuleBullet(VisualElement parent, string text)
        {
            var label = new Label(text);
            label.AddToClassList("section-text");
            parent.Add(label);
        }

        private static string FormatCategoryLabel(NamingRuleDefinition rule)
        {
            return $"{rule.DisplayName} ({rule.Prefix})";
        }

        private static void PingAndSelectAsset(string assetPath)
        {
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (asset != null)
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }

        private static string GetSelectedAssetsFolder()
        {
            UnityEngine.Object active = Selection.activeObject;
            if (active == null)
            {
                return string.Empty;
            }

            string path = AssetDatabase.GetAssetPath(active);
            if (string.IsNullOrEmpty(path))
            {
                return string.Empty;
            }

            if (AssetDatabase.IsValidFolder(path))
            {
                return path;
            }

            string dir = Path.GetDirectoryName(path)?.Replace('\\', '/');
            return AssetDatabase.IsValidFolder(dir) ? dir : string.Empty;
        }
    }
}
