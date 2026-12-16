using System;
using System.Collections.Generic;
using System.IO;
using CoopGame.Editor.Core;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoopGame.Editor.PrefabRenameSync
{
    public sealed class PrefabRenameSyncWindow : EditorWindow
    {
        private static readonly List<string> WatcherModeLabels = new List<string>
        {
            "Выключено",
            "Спрашивать при переименовании",
            "Авто-синхронизация"
        };

        private Button _syncTabButton;
        private Button _guideTabButton;
        private VisualElement _syncTab;
        private VisualElement _guideTab;

        private VisualElement _prefabPickerHost;
        private ObjectField _prefabField;
        private TextField _oldNameField;
        private Button _scanButton;

        private DropdownField _watcherModeDropdown;
        private Toggle _scanAllScenesToggle;
        private Toggle _scanPrefabsToggle;
        private Toggle _normalizeDotToggle;
        private Toggle _includeCustomNamesToggle;

        private Label _summaryLabel;
        private Button _selectAllButton;
        private Button _selectNoneButton;
        private Button _applyButton;
        private ScrollView _proposalsScrollView;
        private ScrollView _guideScrollView;

        private readonly List<PrefabRenameProposal> _proposals = new List<PrefabRenameProposal>();

        private string _pendingPrefabPath;
        private string _pendingOldName;
        private List<PrefabRenameProposal> _pendingProposals;

        [MenuItem("Tools/CoopGame/Prefab Rename Sync", false, 35)]
        public static void OpenWindow()
        {
            var window = GetWindow<PrefabRenameSyncWindow>();
            window.titleContent = new GUIContent("Prefab Rename Sync");
            window.minSize = new Vector2(820f, 520f);
        }

        [MenuItem("Assets/Sync Prefab Name Everywhere", false, 2002)]
        public static void OpenForSelectedPrefab()
        {
            UnityEngine.Object active = Selection.activeObject;
            string path = active != null ? AssetDatabase.GetAssetPath(active) : string.Empty;

            var window = GetWindow<PrefabRenameSyncWindow>();
            window.titleContent = new GUIContent("Prefab Rename Sync");
            window.minSize = new Vector2(820f, 520f);
            window.SetPrefabAndScan(path, string.Empty);
        }

        [MenuItem("Assets/Sync Prefab Name Everywhere", true)]
        private static bool ValidateOpenForSelectedPrefab()
        {
            UnityEngine.Object active = Selection.activeObject;
            if (active == null)
            {
                return false;
            }

            string path = AssetDatabase.GetAssetPath(active);
            return !string.IsNullOrEmpty(path) && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
        }

        public static void OpenWithPendingProposals(
            string prefabPath,
            string oldPrefabName,
            List<PrefabRenameProposal> proposals)
        {
            var window = GetWindow<PrefabRenameSyncWindow>();
            window.titleContent = new GUIContent("Prefab Rename Sync");
            window.minSize = new Vector2(820f, 520f);
            window.LoadExternalProposals(prefabPath, oldPrefabName, proposals);
        }

        public void CreateGUI()
        {
            if (!EditorWindowUiHelper.TryLoadWindowUxml(this, "PrefabRenameSyncWindow.uxml"))
            {
                return;
            }

            BindElements();
            SetupControls();
            BuildGuideTab();

            if (_pendingProposals != null)
            {
                string path = _pendingPrefabPath;
                string oldName = _pendingOldName;
                List<PrefabRenameProposal> list = _pendingProposals;
                _pendingPrefabPath = null;
                _pendingOldName = null;
                _pendingProposals = null;
                LoadExternalProposals(path, oldName, list);
            }
            else if (!string.IsNullOrEmpty(_pendingPrefabPath))
            {
                string path = _pendingPrefabPath;
                string oldName = _pendingOldName;
                _pendingPrefabPath = null;
                _pendingOldName = null;
                SetPrefabAndScan(path, oldName);
            }
            else
            {
                RefreshProposalsList();
            }
        }

        public void SetPrefabAndScan(string prefabPath, string oldPrefabName)
        {
            if (_prefabField == null)
            {
                _pendingPrefabPath = prefabPath;
                _pendingOldName = oldPrefabName;
                return;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            _prefabField.SetValueWithoutNotify(prefab);
            _oldNameField.SetValueWithoutNotify(oldPrefabName ?? string.Empty);
            SwitchTab(showSync: true);
            ScanUsages();
        }

        public void LoadExternalProposals(
            string prefabPath,
            string oldPrefabName,
            List<PrefabRenameProposal> proposals)
        {
            if (_proposalsScrollView == null)
            {
                _pendingPrefabPath = prefabPath;
                _pendingOldName = oldPrefabName;
                _pendingProposals = proposals;
                return;
            }

            if (!string.IsNullOrEmpty(prefabPath))
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                _prefabField.SetValueWithoutNotify(prefab);
            }

            _oldNameField.SetValueWithoutNotify(oldPrefabName ?? string.Empty);
            _proposals.Clear();
            if (proposals != null)
            {
                _proposals.AddRange(proposals);
            }

            SwitchTab(showSync: true);
            RefreshProposalsList();
        }

        private void BindElements()
        {
            VisualElement root = rootVisualElement;
            _syncTabButton = root.Q<Button>("syncTabButton");
            _guideTabButton = root.Q<Button>("guideTabButton");
            _syncTab = root.Q<VisualElement>("syncTab");
            _guideTab = root.Q<VisualElement>("guideTab");

            _prefabPickerHost = root.Q<VisualElement>("prefabPickerHost");
            _oldNameField = root.Q<TextField>("oldNameField");
            _scanButton = root.Q<Button>("scanButton");

            _watcherModeDropdown = root.Q<DropdownField>("watcherModeDropdown");
            _scanAllScenesToggle = root.Q<Toggle>("scanAllScenesToggle");
            _scanPrefabsToggle = root.Q<Toggle>("scanPrefabsToggle");
            _normalizeDotToggle = root.Q<Toggle>("normalizeDotToggle");
            _includeCustomNamesToggle = root.Q<Toggle>("includeCustomNamesToggle");

            _summaryLabel = root.Q<Label>("summaryLabel");
            _selectAllButton = root.Q<Button>("selectAllButton");
            _selectNoneButton = root.Q<Button>("selectNoneButton");
            _applyButton = root.Q<Button>("applyButton");
            _proposalsScrollView = root.Q<ScrollView>("proposalsScrollView");
            _guideScrollView = root.Q<ScrollView>("guideScrollView");
        }

        private void SetupControls()
        {
            _prefabPickerHost.Clear();
            _prefabField = new ObjectField("Префаб")
            {
                objectType = typeof(GameObject),
                allowSceneObjects = false
            };
            _prefabField.AddToClassList("field-compact");
            _prefabPickerHost.Add(_prefabField);

            _watcherModeDropdown.choices = WatcherModeLabels;
            _watcherModeDropdown.value = WatcherModeLabels[(int)PrefabRenameWatcher.Mode];
            _normalizeDotToggle.value = PrefabRenameWatcher.NormalizeCopyStyleToDot;

            _syncTabButton.clicked += () => SwitchTab(showSync: true);
            _guideTabButton.clicked += () => SwitchTab(showSync: false);

            _scanButton.clicked += ScanUsages;
            _watcherModeDropdown.RegisterValueChangedCallback(evt =>
            {
                int idx = WatcherModeLabels.IndexOf(evt.newValue);
                if (idx >= 0)
                {
                    PrefabRenameWatcher.Mode = (PrefabRenameSyncMode)idx;
                }
            });

            _normalizeDotToggle.RegisterValueChangedCallback(evt =>
            {
                PrefabRenameWatcher.NormalizeCopyStyleToDot = evt.newValue;
            });

            _selectAllButton.clicked += () => SetAllSelected(true);
            _selectNoneButton.clicked += () => SetAllSelected(false);
            _applyButton.clicked += ApplySelected;
        }

        private void SwitchTab(bool showSync)
        {
            _syncTab.EnableInClassList("hidden", !showSync);
            _guideTab.EnableInClassList("hidden", showSync);
            _syncTabButton.EnableInClassList("tab-button-active", showSync);
            _guideTabButton.EnableInClassList("tab-button-active", !showSync);
        }

        private void ScanUsages()
        {
            GameObject prefab = _prefabField.value as GameObject;
            string prefabPath = prefab != null ? AssetDatabase.GetAssetPath(prefab) : string.Empty;
            if (string.IsNullOrEmpty(prefabPath) || !prefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog(
                    "Выберите префаб",
                    "Перетащите .prefab файл из окна Project в поле «Префаб».",
                    "ОК");
                return;
            }

            _proposals.Clear();
            _proposals.AddRange(PrefabRenameSyncService.FindUsages(
                prefabPath,
                _oldNameField.value,
                _scanAllScenesToggle.value,
                _scanPrefabsToggle.value,
                _includeCustomNamesToggle.value,
                _normalizeDotToggle.value));

            RefreshProposalsList();
        }

        private void RefreshProposalsList()
        {
            _proposalsScrollView.Clear();

            if (_proposals.Count == 0)
            {
                var empty = new VisualElement();
                empty.AddToClassList("empty-state");
                var msg = new Label(
                    _prefabField?.value == null
                        ? "Выберите префаб и нажмите «Найти использования» — или просто переименуйте любой .prefab в Project."
                        : "Все использования этого префаба уже имеют актуальное имя!");
                msg.AddToClassList("empty-state-label");
                empty.Add(msg);
                _proposalsScrollView.Add(empty);
            }
            else
            {
                for (int i = 0; i < _proposals.Count; i++)
                {
                    _proposalsScrollView.Add(BuildProposalRow(_proposals[i]));
                }
            }

            UpdateSummary();
        }

        private VisualElement BuildProposalRow(PrefabRenameProposal proposal)
        {
            var row = new VisualElement();
            row.AddToClassList("card-row");
            row.AddToClassList(proposal.IsCustomName ? "card-row-warn" : "card-row-ok");

            var top = new VisualElement();
            top.AddToClassList("card-top");

            var info = new VisualElement();
            info.AddToClassList("card-info");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("card-title-row");

            var toggle = new Toggle { value = proposal.ShouldApply };
            toggle.AddToClassList("toggle-compact");
            toggle.RegisterValueChangedCallback(evt =>
            {
                proposal.ShouldApply = evt.newValue;
                UpdateSummary();
            });

            string containerBadgeText = proposal.ContainerType switch
            {
                UsageContainerType.LoadedScene => "СЦЕНА (ОТКР.)",
                UsageContainerType.UnloadedScene => "СЦЕНА",
                _ => "ПРЕФАБ"
            };
            var containerBadge = new Label(containerBadgeText);
            containerBadge.AddToClassList("badge");
            containerBadge.AddToClassList(proposal.ContainerType == UsageContainerType.PrefabAsset ? "badge-warn" : "badge-ok");

            var pingContainerBtn = new Button(() =>
            {
                UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(proposal.ContainerAssetPath);
                if (asset != null)
                {
                    Selection.activeObject = asset;
                    EditorGUIUtility.PingObject(asset);
                }
            })
            {
                text = Path.GetFileName(proposal.ContainerAssetPath),
                tooltip = $"Выделить в Project:\n{proposal.ContainerAssetPath}"
            };
            pingContainerBtn.AddToClassList("link-button");

            titleRow.Add(toggle);
            titleRow.Add(containerBadge);
            titleRow.Add(pingContainerBtn);

            if (proposal.IsCustomName)
            {
                var customBadge = new Label("КАСТОМНОЕ ИМЯ");
                customBadge.AddToClassList("badge");
                customBadge.AddToClassList("badge-warn");
                titleRow.Add(customBadge);
            }

            var pathLabel = new Label($"{proposal.ContainerAssetPath}  |  Иерархия: {proposal.HierarchyPath}");
            pathLabel.AddToClassList("muted-text");

            var arrowLabel = new Label($"{proposal.CurrentName}  →  {proposal.TargetName}");
            arrowLabel.AddToClassList("arrow-text");

            info.Add(titleRow);
            info.Add(pathLabel);
            info.Add(arrowLabel);

            top.Add(info);
            row.Add(top);

            var bottom = new VisualElement();
            bottom.AddToClassList("card-bottom");

            var targetNameField = new TextField("Новое имя") { value = proposal.TargetName };
            targetNameField.AddToClassList("field-compact");
            targetNameField.RegisterValueChangedCallback(evt =>
            {
                proposal.TargetName = evt.newValue?.Trim() ?? string.Empty;
                arrowLabel.text = $"{proposal.CurrentName}  →  {proposal.TargetName}";
            });

            bottom.Add(targetNameField);
            row.Add(bottom);

            return row;
        }

        private void SetAllSelected(bool selected)
        {
            for (int i = 0; i < _proposals.Count; i++)
            {
                _proposals[i].ShouldApply = selected;
            }

            RefreshProposalsList();
        }

        private void UpdateSummary()
        {
            int selectedCount = 0;
            var scenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var prefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < _proposals.Count; i++)
            {
                PrefabRenameProposal p = _proposals[i];
                if (!p.ShouldApply)
                {
                    continue;
                }

                selectedCount++;
                if (p.ContainerType == UsageContainerType.PrefabAsset)
                {
                    prefabs.Add(p.ContainerAssetPath);
                }
                else
                {
                    scenes.Add(p.ContainerAssetPath);
                }
            }

            _summaryLabel.text =
                $"Найдено: {_proposals.Count} | Отмечено: {selectedCount} (сцен: {scenes.Count}, префабов: {prefabs.Count})";
            _applyButton.text = $"Применить ({selectedCount})";
            _applyButton.SetEnabled(selectedCount > 0);
        }

        private void ApplySelected()
        {
            int selectedCount = 0;
            for (int i = 0; i < _proposals.Count; i++)
            {
                if (_proposals[i].ShouldApply)
                {
                    selectedCount++;
                }
            }

            if (selectedCount == 0)
            {
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "Синхронизация имён префаба",
                    $"Будет переименовано инстансов: {selectedCount}.\n" +
                    "Вложенные префабы и закрытые сцены будут обновлены и сохранены автоматически. " +
                    "Изменения в открытых сценах поддерживают Undo (Ctrl+Z).",
                    "Применить",
                    "Отмена"))
            {
                return;
            }

            PrefabRenameSyncService.ApplyProposals(
                _proposals,
                out int renamed,
                out int modPrefabs,
                out int modScenes,
                out List<string> errors);

            if (errors.Count > 0)
            {
                EditorUtility.DisplayDialog(
                    "Результат синхронизации",
                    $"Переименовано инстансов: {renamed}\n" +
                    $"Обновлено сцен: {modScenes}, префабов: {modPrefabs}\n" +
                    $"Ошибок: {errors.Count}\n\n" +
                    string.Join("\n", errors.GetRange(0, Math.Min(6, errors.Count))),
                    "ОК");
            }
            else
            {
                EditorUtility.DisplayDialog(
                    "Готово",
                    $"Переименовано инстансов: {renamed}\nОбновлено сцен: {modScenes}, префабов: {modPrefabs}.",
                    "ОК");
            }

            if (_prefabField.value != null)
            {
                ScanUsages();
            }
            else
            {
                _proposals.Clear();
                RefreshProposalsList();
            }
        }

        private void BuildGuideTab()
        {
            _guideScrollView.Clear();

            VisualElement autoSection = EditorWindowUiHelper.CreateSection(
                _guideScrollView,
                "1. Автоматический режим при переименовании префаба");
            EditorWindowUiHelper.AddBullet(autoSection, "• Как только вы переименовываете любой .prefab (в окне Project или через Asset Naming Checker), PrefabRenameWatcher отслеживает старое и новое имя.");
            EditorWindowUiHelper.AddBullet(autoSection, "• В режиме «Спрашивать при переименовании» (по умолчанию) окно откроется само, только если в сценах или других префабах нашлись инстансы со старым именем.");
            EditorWindowUiHelper.AddBullet(autoSection, "• В режиме «Авто-синхронизация» все инстансы со старым именем обновятся молча во всех сценах и префабах, а отчёт выведется в Console.");
            EditorWindowUiHelper.AddBullet(autoSection, "• Инстансы с кастомными именами (например, BossChair для pf_chair) в авто-режиме не трогаются, а в окне помечаются бейджем «КАСТОМНОЕ ИМЯ» и сняты с галочки по умолчанию.");

            VisualElement manualSection = EditorWindowUiHelper.CreateSection(
                _guideScrollView,
                "2. Ручная синхронизация уже переименованного префаба");
            EditorWindowUiHelper.AddBullet(manualSection, "• Нажмите ПКМ по любому .prefab в Project -> Sync Prefab Name Everywhere (или откройте Tools -> CoopGame -> Prefab Rename Sync).");
            EditorWindowUiHelper.AddBullet(manualSection, "• Оставьте поле «Старое имя» пустым, чтобы найти все инстансы этого префаба, чьё имя расходится с именем файла префаба.");
            EditorWindowUiHelper.AddBullet(manualSection, "• Суффиксы копий сохраняются (.1, .2 и т.д.), а с галочкой «Приводить копии к стилю .1 / .2» старые (1) и _01 автоматически приводятся к проектному стилю.");
        }
    }
}
