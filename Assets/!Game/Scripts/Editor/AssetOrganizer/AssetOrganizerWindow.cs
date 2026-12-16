using System;
using System.Collections.Generic;
using CoopGame.Editor.AssetNaming;
using CoopGame.Editor.Core;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoopGame.Editor.AssetOrganizer
{
    public sealed class AssetOrganizerWindow : EditorWindow
    {
        private static readonly List<string> WatcherModeLabels = new List<string>
        {
            "Выключено",
            "Спрашивать при переносе",
            "Авто-перенос связанных"
        };

        private Button _organizerTabButton;
        private Button _standardTabButton;
        private Button _guideTabButton;
        private VisualElement _organizerTab;
        private VisualElement _standardTab;
        private VisualElement _guideTab;

        private ObjectField _anchorAssetField;
        private Button _findRelatedButton;
        private Button _scanDriftButton;
        private DropdownField _watcherModeDropdown;
        private Toggle _includeTestToggle;
        private TextField _searchField;

        private Label _summaryLabel;
        private Button _selectAllMoveButton;
        private Button _selectNoneButton;
        private Button _applyMovesButton;

        private ScrollView _proposalsScrollView;
        private ScrollView _standardScrollView;
        private ScrollView _guideScrollView;

        private readonly List<FolderMoveProposal> _proposals = new List<FolderMoveProposal>();
        private readonly List<FolderMoveProposal> _filteredProposals = new List<FolderMoveProposal>();
        private List<FolderMoveProposal> _pendingExternalProposals;
        private string _pendingAnchorPath;

        [MenuItem("Tools/CoopGame/Asset Folder Organizer", false, 20)]
        public static void OpenWindow()
        {
            var window = GetWindow<AssetOrganizerWindow>();
            window.titleContent = new GUIContent("Asset Organizer");
            window.minSize = new Vector2(780f, 520f);
        }

        [MenuItem("Assets/Organize Related Assets", false, 2001)]
        public static void OpenForSelectedAsset()
        {
            UnityEngine.Object active = Selection.activeObject;
            string path = active != null ? AssetDatabase.GetAssetPath(active) : string.Empty;

            var window = GetWindow<AssetOrganizerWindow>();
            window.titleContent = new GUIContent("Asset Organizer");
            window.minSize = new Vector2(780f, 520f);
            window.SetAnchorAndSearch(path);
        }

        [MenuItem("Assets/Organize Related Assets", true)]
        private static bool ValidateOpenForSelectedAsset()
        {
            UnityEngine.Object active = Selection.activeObject;
            if (active == null)
            {
                return false;
            }

            string path = AssetDatabase.GetAssetPath(active);
            return !string.IsNullOrEmpty(path) && !AssetDatabase.IsValidFolder(path);
        }

        public static void OpenWithPendingProposals(List<FolderMoveProposal> proposals)
        {
            var window = GetWindow<AssetOrganizerWindow>();
            window.titleContent = new GUIContent("Asset Organizer");
            window.minSize = new Vector2(780f, 520f);
            window.LoadProposals(proposals);
        }

        public void CreateGUI()
        {
            if (!EditorWindowUiHelper.TryLoadWindowUxml(this, "AssetOrganizerWindow.uxml"))
            {
                return;
            }

            BindElements();
            SetupControls();
            BuildStandardTab();
            BuildGuideTab();

            if (_pendingExternalProposals != null)
            {
                List<FolderMoveProposal> loaded = _pendingExternalProposals;
                _pendingExternalProposals = null;
                LoadProposals(loaded);
            }
            else if (!string.IsNullOrEmpty(_pendingAnchorPath))
            {
                string anchor = _pendingAnchorPath;
                _pendingAnchorPath = null;
                SetAnchorAndSearch(anchor);
            }
            else
            {
                ScanDrift();
            }
        }

        public void SetAnchorAndSearch(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            if (_anchorAssetField == null)
            {
                _pendingAnchorPath = assetPath;
                return;
            }

            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            _anchorAssetField.SetValueWithoutNotify(asset);
            SwitchTab(showOrganizer: true);
            FindRelatedForAnchor();
        }

        public void LoadProposals(List<FolderMoveProposal> proposals)
        {
            if (_proposalsScrollView == null)
            {
                _pendingExternalProposals = proposals;
                return;
            }

            _proposals.Clear();
            if (proposals != null)
            {
                _proposals.AddRange(proposals);
            }

            SwitchTab(showOrganizer: true);
            RefreshProposalsList();
        }

        private void BindElements()
        {
            VisualElement root = rootVisualElement;
            _organizerTabButton = root.Q<Button>("organizerTabButton");
            _standardTabButton = root.Q<Button>("standardTabButton");
            _guideTabButton = root.Q<Button>("guideTabButton");
            _organizerTab = root.Q<VisualElement>("organizerTab");
            _standardTab = root.Q<VisualElement>("standardTab");
            _guideTab = root.Q<VisualElement>("guideTab");

            _anchorAssetField = root.Q<ObjectField>("anchorAssetField");
            _findRelatedButton = root.Q<Button>("findRelatedButton");
            _scanDriftButton = root.Q<Button>("scanDriftButton");
            _watcherModeDropdown = root.Q<DropdownField>("watcherModeDropdown");
            _includeTestToggle = root.Q<Toggle>("includeTestToggle");
            _searchField = root.Q<TextField>("searchField");

            _summaryLabel = root.Q<Label>("summaryLabel");
            _selectAllMoveButton = root.Q<Button>("selectAllMoveButton");
            _selectNoneButton = root.Q<Button>("selectNoneButton");
            _applyMovesButton = root.Q<Button>("applyMovesButton");

            _proposalsScrollView = root.Q<ScrollView>("proposalsScrollView");
            _standardScrollView = root.Q<ScrollView>("standardScrollView");
            _guideScrollView = root.Q<ScrollView>("guideScrollView");
        }

        private void SetupControls()
        {
            _anchorAssetField.objectType = typeof(UnityEngine.Object);
            _anchorAssetField.allowSceneObjects = false;

            _watcherModeDropdown.choices = WatcherModeLabels;
            _watcherModeDropdown.value = WatcherModeLabels[(int)AssetFolderWatcher.Mode];

            _includeTestToggle.value = AssetFolderWatcher.IncludeTestFolder;

            _organizerTabButton.clicked += () => SwitchTab(0);
            _standardTabButton.clicked += () => SwitchTab(1);
            _guideTabButton.clicked += () => SwitchTab(2);

            _findRelatedButton.clicked += FindRelatedForAnchor;
            _scanDriftButton.clicked += ScanDrift;

            _watcherModeDropdown.RegisterValueChangedCallback(evt =>
            {
                int idx = WatcherModeLabels.IndexOf(evt.newValue);
                if (idx >= 0)
                {
                    AssetFolderWatcher.Mode = (FolderWatcherMode)idx;
                }
            });

            _includeTestToggle.RegisterValueChangedCallback(evt =>
            {
                AssetFolderWatcher.IncludeTestFolder = evt.newValue;
            });

            _searchField.RegisterValueChangedCallback(_ => RefreshProposalsList());
            _selectAllMoveButton.clicked += () => SetAllMoveState(true);
            _selectNoneButton.clicked += () => SetAllMoveState(false);
            _applyMovesButton.clicked += ApplySelectedMoves;
        }

        private void SwitchTab(bool showOrganizer)
        {
            SwitchTab(showOrganizer ? 0 : 1);
        }

        private void SwitchTab(int tabIndex)
        {
            _organizerTab.EnableInClassList("hidden", tabIndex != 0);
            _standardTab.EnableInClassList("hidden", tabIndex != 1);
            _guideTab.EnableInClassList("hidden", tabIndex != 2);

            _organizerTabButton.EnableInClassList("tab-button-active", tabIndex == 0);
            _standardTabButton.EnableInClassList("tab-button-active", tabIndex == 1);
            _guideTabButton.EnableInClassList("tab-button-active", tabIndex == 2);
        }

        private void FindRelatedForAnchor()
        {
            UnityEngine.Object obj = _anchorAssetField.value;
            if (obj == null)
            {
                EditorUtility.DisplayDialog(
                    "Не выбран эталон",
                    "Перетащите файл (например mdl_wooden_crate_01) в поле «Эталон» или нажмите «Найти все расхождения».",
                    "ОК");
                return;
            }

            string path = AssetDatabase.GetAssetPath(obj);
            _proposals.Clear();
            _proposals.AddRange(RelatedAssetFinder.FindProposalsForAnchor(path, _includeTestToggle.value));
            RefreshProposalsList();
        }

        private void ScanDrift()
        {
            _proposals.Clear();
            _proposals.AddRange(RelatedAssetFinder.ScanAllFolderDrift(
                FolderStandardConfig.ProjectGameRoot,
                _includeTestToggle.value));
            RefreshProposalsList();
        }

        private void RefreshProposalsList()
        {
            _filteredProposals.Clear();
            _proposalsScrollView.Clear();

            string search = _searchField.value?.Trim() ?? string.Empty;
            for (int i = 0; i < _proposals.Count; i++)
            {
                FolderMoveProposal p = _proposals[i];
                if (!string.IsNullOrEmpty(search) &&
                    p.AssetPath.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    p.TargetFolder.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                _filteredProposals.Add(p);
            }

            if (_filteredProposals.Count == 0)
            {
                var empty = new VisualElement();
                empty.AddToClassList("empty-state");
                var msg = new Label(_proposals.Count == 0
                    ? "Все связанные файлы уже разложены по единому стандарту папок!"
                    : "Нет файлов под текущий фильтр поиска.");
                msg.AddToClassList("empty-state-label");
                empty.Add(msg);
                _proposalsScrollView.Add(empty);
            }
            else
            {
                for (int i = 0; i < _filteredProposals.Count; i++)
                {
                    _proposalsScrollView.Add(BuildProposalRow(_filteredProposals[i]));
                }
            }

            UpdateSummary();
        }

        private VisualElement BuildProposalRow(FolderMoveProposal proposal)
        {
            var row = new VisualElement();
            row.AddToClassList("card-row");
            row.AddToClassList(proposal.IsSharedAsset ? "card-row-warn" : "card-row-err");

            var top = new VisualElement();
            top.AddToClassList("card-top");

            var info = new VisualElement();
            info.AddToClassList("card-info");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("card-title-row");

            var badge = new Label(proposal.IsSharedAsset ? "ОБЩИЙ" : "ПЕРЕНОС");
            badge.AddToClassList("badge");
            badge.AddToClassList(proposal.IsSharedAsset ? "badge-warn" : "badge-err");

            var linkButton = new Button(() =>
            {
                UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(proposal.AssetPath);
                if (asset != null)
                {
                    Selection.activeObject = asset;
                    EditorGUIUtility.PingObject(asset);
                }
            })
            {
                text = proposal.FileName
            };
            linkButton.AddToClassList("link-button");

            titleRow.Add(badge);
            titleRow.Add(linkButton);

            var pathArrow = new Label($"{proposal.CurrentFolder}  →  {proposal.TargetFolder}");
            pathArrow.AddToClassList("arrow-text");

            var reasonLabel = new Label(proposal.Reason);
            reasonLabel.AddToClassList(proposal.IsSharedAsset ? "warn-text" : "muted-text");

            info.Add(titleRow);
            info.Add(pathArrow);
            info.Add(reasonLabel);

            var moveToggle = new Toggle("Переместить") { value = proposal.ShouldMove };
            moveToggle.AddToClassList("toggle-compact");
            moveToggle.RegisterValueChangedCallback(evt =>
            {
                proposal.ShouldMove = evt.newValue;
                UpdateSummary();
            });

            top.Add(info);
            top.Add(moveToggle);
            row.Add(top);
            return row;
        }

        private void SetAllMoveState(bool shouldMove)
        {
            for (int i = 0; i < _filteredProposals.Count; i++)
            {
                if (shouldMove && _filteredProposals[i].IsSharedAsset)
                {
                    continue;
                }

                _filteredProposals[i].ShouldMove = shouldMove;
            }

            RefreshProposalsList();
        }

        private void UpdateSummary()
        {
            int selected = 0;
            for (int i = 0; i < _proposals.Count; i++)
            {
                if (_proposals[i].ShouldMove)
                {
                    selected++;
                }
            }

            _summaryLabel.text = $"Найдено предложений: {_proposals.Count} | К переносу: {selected}";
            _applyMovesButton.text = $"Переместить выбранные ({selected})";
            _applyMovesButton.SetEnabled(selected > 0);
        }

        private void ApplySelectedMoves()
        {
            int count = 0;
            for (int i = 0; i < _proposals.Count; i++)
            {
                if (_proposals[i].ShouldMove)
                {
                    count++;
                }
            }

            if (count == 0)
            {
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "Подтверждение переноса",
                    $"Переместить выбранные файлы ({count} шт.) в стандартные папки?\nНедостающие папки будут созданы автоматически, а ссылки в Unity сохранятся.",
                    "Переместить",
                    "Отмена"))
            {
                return;
            }

            int movedCount = 0;
            int failedCount = 0;
            List<string> errors = null;

            AssetFolderWatcher.ExecuteWithWatcherSuppressed(() =>
            {
                RelatedAssetFinder.ApplyMoves(
                    _proposals,
                    out movedCount,
                    out failedCount,
                    out errors);
            });

            if (failedCount > 0 && errors != null)
            {
                EditorUtility.DisplayDialog(
                    "Результат переноса",
                    $"Перемещено: {movedCount}\nОшибок: {failedCount}\n\n" +
                    string.Join("\n", errors.GetRange(0, Math.Min(6, errors.Count))),
                    "ОК");
            }
            else
            {
                EditorUtility.DisplayDialog("Готово", $"Перемещено файлов: {movedCount}.", "ОК");
            }

            if (_anchorAssetField.value != null)
            {
                FindRelatedForAnchor();
            }
            else
            {
                ScanDrift();
            }
        }

        private void BuildStandardTab()
        {
            _standardScrollView.Clear();

            var intro = new VisualElement();
            intro.AddToClassList("rules-section");
            var introTitle = new Label("Принцип единого зеркала папок");
            introTitle.AddToClassList("section-title");
            intro.Add(introTitle);

            var introText = new Label(
                "Если модель сохранена в <КорневаяПапкаТипа>/Objects/Crates/Wooden, то все связанные с ней файлы " +
                "(префаб, материал, текстуры, коллизия, звуки, конфиги) повторяют ту же вложенную подпапку Objects/Crates/Wooden внутри своих корневых папок.\n" +
                "Общие ресурсы (атласы, палитры, материалы, используемые разными объектами) автоматически помечаются как ОБЩИЕ и не переносятся в папку одного объекта.");
            introText.AddToClassList("section-text");
            intro.Add(introText);
            _standardScrollView.Add(intro);

            var table = new VisualElement();
            table.AddToClassList("rules-section");
            var tableTitle = new Label("Корневые папки по типам файлов");
            tableTitle.AddToClassList("section-title");
            table.Add(tableTitle);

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

                var colRoot = new Label(FolderStandardConfig.GetCategoryRoot(rule.Category));
                colRoot.AddToClassList("rule-col-example");

                row.Add(colPrefix);
                row.Add(colType);
                row.Add(colRoot);
                table.Add(row);
            }

            _standardScrollView.Add(table);
        }

        private void BuildGuideTab()
        {
            _guideScrollView.Clear();

            VisualElement usage = EditorWindowUiHelper.CreateSection(
                _guideScrollView,
                "1. Как пользоваться инструментом (инструкция)");
            EditorWindowUiHelper.AddBullet(usage, "• Способ 1 — Проверка одного объекта: перетащите модель/префаб (например, mdl_wooden_crate_01) в поле «Эталон» и нажмите «Найти связанные» (или ПКМ по файлу в Project -> Organize Related Assets).");
            EditorWindowUiHelper.AddBullet(usage, "• Способ 2 — Проверка всего проекта: нажмите «Найти все расхождения», чтобы найти файлы вне корневых папок или с рассинхроном подпапок.");
            EditorWindowUiHelper.AddBullet(usage, "• Шаг 3 — Проверка списка: для каждого файла показан путь «Откуда -> Куда». Снимите или поставьте галочку «Переместить» и нажмите «Переместить выбранные».");
            EditorWindowUiHelper.AddBullet(usage, "• Недостающие папки создаются автоматически, а ссылки в Unity (сцены, префабы, материалы) сохраняются через AssetDatabase.MoveAsset.");

            VisualElement shared = EditorWindowUiHelper.CreateSection(
                _guideScrollView,
                "2. Защита общих ресурсов (ОБЩИЙ)");
            EditorWindowUiHelper.AddBullet(shared, "• Атласы, палитры, шрифты, музыка и материалы, используемые сразу несколькими разными объектами, помечаются как ОБЩИЙ.");
            EditorWindowUiHelper.AddBullet(shared, "• По умолчанию они НЕ отмечаются к переносу, чтобы не утащить общий атлас внутрь папки одного предмета.");

            VisualElement watcher = EditorWindowUiHelper.CreateSection(
                _guideScrollView,
                "3. Автоматическое слежение за перемещением файлов");
            EditorWindowUiHelper.AddBullet(watcher, "• Режим «Спрашивать при переносе» (по умолчанию): если вы переместите или переложите модель в новую/уточнённую подпапку, окно откроется само и предложит перенести туда же связанные файлы.");
            EditorWindowUiHelper.AddBullet(watcher, "• Режим «Авто-перенос связанных»: синхронизирует связанные не-общие файлы автоматически без диалога.");
            EditorWindowUiHelper.AddBullet(watcher, "• Режим «Выключено»: отключает автоматическую проверку при переносе файлов.");
        }
    }
}
