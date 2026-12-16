using System;
using System.Collections.Generic;
using CoopGame.Editor.AssetNaming;
using CoopGame.Editor.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoopGame.Editor.SceneNaming
{
    public sealed class SceneNamingWindow : EditorWindow
    {
        private const string AllCategoriesOption = "Все типы";

        private Button _checkerTabButton;
        private Button _rulesTabButton;
        private VisualElement _checkerTab;
        private VisualElement _rulesTab;

        private TextField _searchField;
        private DropdownField _categoryFilterDropdown;
        private Button _scanButton;
        private Toggle _showValidToggle;
        private Toggle _skipPrefabChildrenToggle;
        private Toggle _checkGroupsToggle;
        private Toggle _checkPrefabsToggle;

        private Label _summaryLabel;
        private Button _setAllAutoButton;
        private Button _setAllIgnoreButton;
        private Button _applyButton;

        private ScrollView _issuesScrollView;
        private ScrollView _rulesScrollView;

        private readonly List<SceneAuditItem> _allItems = new List<SceneAuditItem>();
        private readonly List<SceneAuditItem> _filteredItems = new List<SceneAuditItem>();
        private List<string> _categoryChoiceLabels;

        [MenuItem("Tools/CoopGame/Scene Naming Checker", false, 40)]
        public static void OpenWindow()
        {
            var window = GetWindow<SceneNamingWindow>();
            window.titleContent = new GUIContent("Scene Naming");
            window.minSize = new Vector2(780f, 540f);
        }

        public void CreateGUI()
        {
            if (!EditorWindowUiHelper.TryLoadWindowUxml(this, "SceneNamingWindow.uxml"))
            {
                return;
            }

            BindElements();
            SetupFilterOptions();
            RegisterCallbacks();
            BuildRulesTab();
            RunScan();
        }

        private void BindElements()
        {
            VisualElement root = rootVisualElement;
            _checkerTabButton = root.Q<Button>("checkerTabButton");
            _rulesTabButton = root.Q<Button>("rulesTabButton");
            _checkerTab = root.Q<VisualElement>("checkerTab");
            _rulesTab = root.Q<VisualElement>("rulesTab");

            _searchField = root.Q<TextField>("searchField");
            _categoryFilterDropdown = root.Q<DropdownField>("categoryFilterDropdown");
            _scanButton = root.Q<Button>("scanButton");
            _showValidToggle = root.Q<Toggle>("showValidToggle");
            _skipPrefabChildrenToggle = root.Q<Toggle>("skipPrefabChildrenToggle");
            _checkGroupsToggle = root.Q<Toggle>("checkGroupsToggle");
            _checkPrefabsToggle = root.Q<Toggle>("checkPrefabsToggle");

            _summaryLabel = root.Q<Label>("summaryLabel");
            _setAllAutoButton = root.Q<Button>("setAllAutoButton");
            _setAllIgnoreButton = root.Q<Button>("setAllIgnoreButton");
            _applyButton = root.Q<Button>("applyButton");

            _issuesScrollView = root.Q<ScrollView>("issuesScrollView");
            _rulesScrollView = root.Q<ScrollView>("rulesScrollView");
        }

        private void SetupFilterOptions()
        {
            _categoryChoiceLabels = new List<string>(SceneNamingRules.AllRules.Length);
            var filterChoices = new List<string>(SceneNamingRules.AllRules.Length + 1)
            {
                AllCategoriesOption
            };

            for (int i = 0; i < SceneNamingRules.AllRules.Length; i++)
            {
                string label = FormatRuleLabel(SceneNamingRules.AllRules[i]);
                _categoryChoiceLabels.Add(label);
                filterChoices.Add(label);
            }

            _categoryFilterDropdown.choices = filterChoices;
            _categoryFilterDropdown.value = AllCategoriesOption;
        }

        private void RegisterCallbacks()
        {
            _checkerTabButton.clicked += () => SwitchTab(true);
            _rulesTabButton.clicked += () => SwitchTab(false);

            _scanButton.clicked += RunScan;
            _skipPrefabChildrenToggle.RegisterValueChangedCallback(_ => RunScan());
            _checkGroupsToggle.RegisterValueChangedCallback(_ => RunScan());
            _checkPrefabsToggle.RegisterValueChangedCallback(_ => RunScan());

            _searchField.RegisterValueChangedCallback(_ => RefreshList());
            _categoryFilterDropdown.RegisterValueChangedCallback(_ => RefreshList());
            _showValidToggle.RegisterValueChangedCallback(_ => RefreshList());

            _setAllAutoButton.clicked += SetAllFilteredAuto;
            _setAllIgnoreButton.clicked += SetAllFilteredIgnore;
            _applyButton.clicked += ApplySelectedActions;
        }

        private void SwitchTab(bool showChecker)
        {
            _checkerTab.EnableInClassList("hidden", !showChecker);
            _rulesTab.EnableInClassList("hidden", showChecker);
            _checkerTabButton.EnableInClassList("tab-button-active", showChecker);
            _rulesTabButton.EnableInClassList("tab-button-active", !showChecker);
        }

        private void RunScan()
        {
            _allItems.Clear();
            _allItems.AddRange(SceneNamingScanner.ScanActiveScene(
                _skipPrefabChildrenToggle.value,
                _checkGroupsToggle.value,
                _checkPrefabsToggle.value));
            RefreshList();
        }

        private void RefreshList()
        {
            _filteredItems.Clear();
            _issuesScrollView.Clear();

            string search = _searchField.value?.Trim() ?? string.Empty;
            string catFilter = _categoryFilterDropdown.value ?? AllCategoriesOption;
            bool showValid = _showValidToggle.value;

            int invalidCount = 0;

            for (int i = 0; i < _allItems.Count; i++)
            {
                SceneAuditItem item = _allItems[i];
                if (!item.IsValid)
                {
                    invalidCount++;
                }

                if (!showValid && item.IsValid)
                {
                    continue;
                }

                if (catFilter != AllCategoriesOption)
                {
                    string itemLabel = FormatRuleLabel(SceneNamingRules.GetRule(item.Category));
                    if (!string.Equals(itemLabel, catFilter, StringComparison.Ordinal))
                    {
                        continue;
                    }
                }

                if (!string.IsNullOrEmpty(search) &&
                    item.HierarchyPath.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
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
                string msg = _allItems.Count == 0
                    ? "На активной сцене нет объектов под текущие настройки."
                    : (invalidCount == 0
                        ? "Все объекты на сцене названы по правилам!"
                        : "Нет объектов под текущий фильтр поиска.");
                var label = new Label(msg);
                label.AddToClassList("empty-state-label");
                empty.Add(label);
                _issuesScrollView.Add(empty);
            }
            else
            {
                for (int i = 0; i < _filteredItems.Count; i++)
                {
                    _issuesScrollView.Add(BuildRow(_filteredItems[i]));
                }
            }

            UpdateSummary(invalidCount);
        }

        private VisualElement BuildRow(SceneAuditItem item)
        {
            var row = new VisualElement();
            row.AddToClassList("card-row");
            row.AddToClassList(item.IsValid ? "card-row-ok" : "card-row-err");

            var top = new VisualElement();
            top.AddToClassList("card-top");

            var info = new VisualElement();
            info.AddToClassList("card-info");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("card-title-row");

            var badge = new Label(item.IsValid ? "OK" : "ОШИБКА");
            badge.AddToClassList("badge");
            badge.AddToClassList(item.IsValid ? "badge-ok" : "badge-err");

            var linkBtn = new Button(() =>
            {
                if (item.Target != null)
                {
                    Selection.activeGameObject = item.Target;
                    EditorGUIUtility.PingObject(item.Target);
                }
            })
            {
                text = item.CurrentName,
                tooltip = "Выделить объект в Hierarchy"
            };
            linkBtn.AddToClassList("link-button");

            titleRow.Add(badge);
            titleRow.Add(linkBtn);

            var pathLabel = new Label($"Hierarchy: {item.HierarchyPath}");
            pathLabel.AddToClassList("muted-text");

            var reasonLabel = new Label(item.IsValid
                ? "Соответствует правилам именования"
                : $"Причина: {item.ErrorReason}");
            reasonLabel.AddToClassList(item.IsValid ? "muted-text" : "err-text");

            info.Add(titleRow);
            info.Add(pathLabel);
            info.Add(reasonLabel);

            var categoryDropdown = new DropdownField(
                _categoryChoiceLabels,
                Array.FindIndex(SceneNamingRules.AllRules, r => r.Category == item.Category));
            categoryDropdown.AddToClassList("dropdown-compact");
            categoryDropdown.RegisterValueChangedCallback(evt =>
            {
                int idx = _categoryChoiceLabels.IndexOf(evt.newValue);
                if (idx >= 0)
                {
                    item.SetCategory(SceneNamingRules.AllRules[idx].Category);
                    RefreshList();
                }
            });

            top.Add(info);
            top.Add(categoryDropdown);
            row.Add(top);

            if (item.IsValid)
            {
                return row;
            }

            var bottom = new VisualElement();
            bottom.AddToClassList("card-bottom");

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

            var autoPreview = new Label($"→ {item.SuggestedName}");
            autoPreview.AddToClassList("arrow-text");

            var manualContainer = new VisualElement();
            manualContainer.AddToClassList("manual-container");

            var manualField = new TextField { value = item.ManualName };
            manualField.AddToClassList("manual-input");

            var manualValidation = new Label();
            manualContainer.Add(manualField);
            manualContainer.Add(manualValidation);

            void UpdateManualValidation()
            {
                string candidate = item.ManualName?.Trim() ?? string.Empty;
                bool valid = SceneNamingRules.ValidateName(candidate, item.Category, out string err);
                manualValidation.RemoveFromClassList("manual-validation-ok");
                manualValidation.RemoveFromClassList("manual-validation-err");

                if (valid)
                {
                    manualValidation.text = "Имя корректно";
                    manualValidation.AddToClassList("manual-validation-ok");
                }
                else
                {
                    manualValidation.text = err;
                    manualValidation.AddToClassList("manual-validation-err");
                }
            }

            void SyncVisuals()
            {
                ignoreBtn.EnableInClassList("action-btn-ignore-active", item.Action == ResolutionAction.Ignore);
                autoBtn.EnableInClassList("action-btn-auto-active", item.Action == ResolutionAction.AutoRename);
                manualBtn.EnableInClassList("action-btn-manual-active", item.Action == ResolutionAction.ManualRename);

                autoPreview.EnableInClassList("hidden", item.Action == ResolutionAction.ManualRename);
                manualContainer.EnableInClassList("hidden", item.Action != ResolutionAction.ManualRename);

                if (item.Action == ResolutionAction.ManualRename)
                {
                    UpdateManualValidation();
                }

                UpdateSummary();
            }

            ignoreBtn.clicked += () =>
            {
                item.Action = ResolutionAction.Ignore;
                SyncVisuals();
            };

            autoBtn.clicked += () =>
            {
                item.Action = ResolutionAction.AutoRename;
                SyncVisuals();
            };

            manualBtn.clicked += () =>
            {
                item.Action = ResolutionAction.ManualRename;
                if (string.IsNullOrWhiteSpace(item.ManualName))
                {
                    item.ManualName = item.SuggestedName;
                    manualField.SetValueWithoutNotify(item.ManualName);
                }

                SyncVisuals();
            };

            manualField.RegisterValueChangedCallback(evt =>
            {
                item.ManualName = evt.newValue;
                UpdateManualValidation();
            });

            bottom.Add(actionGroup);
            bottom.Add(autoPreview);
            bottom.Add(manualContainer);
            row.Add(bottom);

            SyncVisuals();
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

        private void UpdateSummary(int? knownInvalidCount = null)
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

            int pending = 0;
            for (int i = 0; i < _allItems.Count; i++)
            {
                if (_allItems[i].Action != ResolutionAction.Ignore)
                {
                    pending++;
                }
            }

            _summaryLabel.text =
                $"Объектов: {_allItems.Count} | С ошибками: {invalidCount} | К переименованию: {pending}";
            _applyButton.text = $"Переименовать выбранные ({pending})";
            _applyButton.SetEnabled(pending > 0);
        }

        private void ApplySelectedActions()
        {
            int autoCount = 0;
            int manualCount = 0;
            int ignoreCount = 0;
            var invalidManual = new List<string>();

            for (int i = 0; i < _allItems.Count; i++)
            {
                SceneAuditItem item = _allItems[i];
                switch (item.Action)
                {
                    case ResolutionAction.AutoRename:
                        autoCount++;
                        break;
                    case ResolutionAction.ManualRename:
                        manualCount++;
                        if (!SceneNamingRules.ValidateName(item.GetTargetName(), item.Category, out _))
                        {
                            invalidManual.Add($"{item.CurrentName} -> «{item.GetTargetName()}»");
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

            int total = autoCount + manualCount;
            if (total == 0)
            {
                return;
            }

            if (invalidManual.Count > 0)
            {
                string preview = string.Join("\n", invalidManual.GetRange(0, Math.Min(5, invalidManual.Count)));
                if (!EditorUtility.DisplayDialog(
                        "Некоторые ручные имена не по правилам",
                        $"Следующие имена не проходят проверку:\n\n{preview}\n\nВсё равно переименовать?",
                        "Всё равно переименовать",
                        "Вернуться"))
                {
                    return;
                }
            }

            if (!EditorUtility.DisplayDialog(
                    "Подтверждение переименования на сцене",
                    $"Будет переименовано объектов: {total}\n" +
                    $"• Авто: {autoCount}\n" +
                    $"• Вручную: {manualCount}\n" +
                    $"• Пропущено: {ignoreCount}\n\n" +
                    "Поддерживается отмена через Undo (Ctrl+Z).",
                    "Переименовать",
                    "Отмена"))
            {
                return;
            }

            int renamed = SceneNamingScanner.ApplyRenames(_allItems);
            EditorUtility.DisplayDialog("Готово", $"Переименовано объектов на сцене: {renamed}.", "ОК");
            RunScan();
        }

        private void BuildRulesTab()
        {
            _rulesScrollView.Clear();

            VisualElement usage = EditorWindowUiHelper.CreateSection(
                _rulesScrollView,
                "1. Как пользоваться инструментом (инструкция)");
            EditorWindowUiHelper.AddBullet(usage, "• Шаг 1 — Сканирование: откройте нужную сцену и нажмите «Сканировать сцену». Галочка «Пропускать внутри префабов» (включена по умолчанию) защищает внутренние узлы префабов от случайного переименования.");
            EditorWindowUiHelper.AddBullet(usage, "• Шаг 2 — Тип объекта: инструмент сам определяет Canvas, Timeline, Light, Camera, Volume, AudioSource, VFX, Trigger, Collider, Probe и пустые группы. При необходимости тип можно поменять в списке справа в строке.");
            EditorWindowUiHelper.AddBullet(usage, "• Шаг 3 — Выбор действия: «Ничего» (оставить как есть), «Авто» (применить предложенное имя) или «Вручную» (ввести своё имя с живой проверкой).");
            EditorWindowUiHelper.AddBullet(usage, "• Шаг 4 — Применение: нажмите «Переименовать выбранные» и подтвердите. Переименование поддерживает отмену через Undo (Ctrl+Z).");
            EditorWindowUiHelper.AddBullet(usage, "• Навигация: клик по имени объекта в списке выделит и подсветит его в окне Hierarchy.");

            VisualElement general = EditorWindowUiHelper.CreateSection(
                _rulesScrollView,
                "2. Правила именования объектов в Hierarchy");
            EditorWindowUiHelper.AddBullet(general, "• Строгий snake_case (только a-z, 0-9, _). Без скобок «(1)», пробелов и заглавных букв.");
            EditorWindowUiHelper.AddBullet(general, "• Дубликаты на сцене: вместо «Point Light (1)» используйте «lgt_hall_01_pnt», «lgt_hall_02_pnt».");
            EditorWindowUiHelper.AddBullet(general, "• Объекты-префабы: сохраняют префикс pf_ / pf_vol_, их внутренние дочерние объекты по умолчанию пропускаются.");

            VisualElement table = EditorWindowUiHelper.CreateSection(
                _rulesScrollView,
                "3. Префиксы объектов сцены");

            for (int i = 0; i < SceneNamingRules.AllRules.Length; i++)
            {
                SceneRuleDefinition rule = SceneNamingRules.AllRules[i];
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

                var colEx = new Label(rule.Examples);
                colEx.AddToClassList("rule-col-example");

                row.Add(colPrefix);
                row.Add(colType);
                row.Add(colDesc);
                row.Add(colEx);
                table.Add(row);
            }
        }

        private static string FormatRuleLabel(SceneRuleDefinition rule)
        {
            return $"{rule.DisplayName} ({rule.Prefix})";
        }
    }
}
