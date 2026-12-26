using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoopGame.Editor.Core
{
    public sealed class ExclusionTabUiController
    {
        private readonly VisualElement _hostContainer;
        private readonly AssetPathExclusionStore _assetStore;
        private readonly SceneObjectExclusionStore _sceneStore;
        private readonly bool _allowSceneObjects;
        private readonly bool _allowNamePatterns;
        private readonly Action _onExclusionsMutated;
        private readonly Action<VisualElement, AssetPathExclusionEntry, int> _customAssetRowDecorator;

        private ObjectField _objectPickerField;
        private TextField _patternField;
        private Toggle _patternPrefixToggle;
        private Label _summaryLabel;
        private Button _clearButton;
        private ScrollView _listScrollView;

        public ExclusionTabUiController(
            VisualElement hostContainer,
            AssetPathExclusionStore assetStore,
            SceneObjectExclusionStore sceneStore,
            bool allowSceneObjects,
            bool allowNamePatterns,
            Action onExclusionsMutated,
            Action<VisualElement, AssetPathExclusionEntry, int> customAssetRowDecorator = null)
        {
            _hostContainer = hostContainer;
            _assetStore = assetStore;
            _sceneStore = sceneStore;
            _allowSceneObjects = allowSceneObjects;
            _allowNamePatterns = allowNamePatterns;
            _onExclusionsMutated = onExclusionsMutated;
            _customAssetRowDecorator = customAssetRowDecorator;
            BuildUi();
        }

        public void Refresh()
        {
            if (_listScrollView == null)
            {
                return;
            }

            _assetStore?.RefreshMovedPaths(saveIfChanged: false);
            _sceneStore?.RefreshMovedAssetPaths(saveIfChanged: false);

            _listScrollView.Clear();

            IReadOnlyList<AssetPathExclusionEntry> assetEntries = _assetStore != null
                ? _assetStore.Entries
                : (_sceneStore != null ? _sceneStore.AssetEntries : Array.Empty<AssetPathExclusionEntry>());

            IReadOnlyList<SceneObjectExclusionEntry> objectEntries = _sceneStore != null
                ? _sceneStore.ObjectEntries
                : Array.Empty<SceneObjectExclusionEntry>();

            IReadOnlyList<NamePatternExclusionEntry> patternEntries = _sceneStore != null
                ? _sceneStore.PatternEntries
                : Array.Empty<NamePatternExclusionEntry>();

            int totalCount = assetEntries.Count + objectEntries.Count + patternEntries.Count;
            if (_clearButton != null)
            {
                _clearButton.SetEnabled(totalCount > 0);
            }

            if (totalCount == 0)
            {
                _summaryLabel.text = "Исключений нет";
                VisualElement emptyBox = new VisualElement();
                emptyBox.AddToClassList("empty-state");
                Label emptyLabel = new Label(
                    "Список исключений пуст. Перетащите сюда папки, ассеты или объекты из Hierarchy.");
                emptyLabel.AddToClassList("empty-state-label");
                emptyBox.Add(emptyLabel);
                _listScrollView.Add(emptyBox);
                return;
            }

            _summaryLabel.text = $"Всего исключений: {totalCount}";

            for (int index = 0; index < patternEntries.Count; index++)
            {
                int capturedIndex = index;
                NamePatternExclusionEntry patternEntry = patternEntries[index];
                _listScrollView.Add(BuildPatternRow(patternEntry, capturedIndex));
            }

            for (int index = 0; index < objectEntries.Count; index++)
            {
                int capturedIndex = index;
                SceneObjectExclusionEntry objectEntry = objectEntries[index];
                _listScrollView.Add(BuildSceneObjectRow(objectEntry, capturedIndex));
            }

            for (int index = 0; index < assetEntries.Count; index++)
            {
                int capturedIndex = index;
                AssetPathExclusionEntry assetEntry = assetEntries[index];
                _listScrollView.Add(BuildAssetRow(assetEntry, capturedIndex));
            }
        }

        private void BuildUi()
        {
            _hostContainer.Clear();

            VisualElement toolbar = new VisualElement();
            toolbar.AddToClassList("toolbar");

            VisualElement pickerRow = new VisualElement();
            pickerRow.AddToClassList("toolbar-row");

            _objectPickerField = new ObjectField(_allowSceneObjects ? "Объект / Ассет" : "Папка / Ассет")
            {
                objectType = typeof(UnityEngine.Object),
                allowSceneObjects = _allowSceneObjects
            };
            _objectPickerField.AddToClassList("exclusion-object-field");
            pickerRow.Add(_objectPickerField);

            Button addPickedButton = new Button(AddPickedObject)
            {
                text = "Добавить"
            };
            addPickedButton.AddToClassList("toolbar-button");
            pickerRow.Add(addPickedButton);

            if (_allowSceneObjects)
            {
                Button addPickedBranchButton = new Button(AddPickedObjectBranch)
                {
                    text = "Добавить ветку"
                };
                addPickedBranchButton.AddToClassList("toolbar-button");
                pickerRow.Add(addPickedBranchButton);
            }

            toolbar.Add(pickerRow);

            if (_allowNamePatterns && _sceneStore != null)
            {
                VisualElement patternRow = new VisualElement();
                patternRow.AddToClassList("toolbar-row");

                _patternField = new TextField("Имя / Префикс")
                {
                    tooltip = "Например: EventSystem или [Debug* для исключения на всех сценах"
                };
                _patternField.AddToClassList("field-compact");
                patternRow.Add(_patternField);

                _patternPrefixToggle = new Toggle("Как префикс")
                {
                    value = false
                };
                _patternPrefixToggle.AddToClassList("toggle-compact");
                patternRow.Add(_patternPrefixToggle);

                Button addPatternButton = new Button(AddTypedPattern)
                {
                    text = "+ Паттерн"
                };
                addPatternButton.AddToClassList("toolbar-button");
                patternRow.Add(addPatternButton);

                toolbar.Add(patternRow);
            }

            VisualElement actionsRow = new VisualElement();
            actionsRow.AddToClassList("toolbar-row-bottom");

            Button addFolderButton = new Button(PickAndAddFolder)
            {
                text = "+ Папка..."
            };
            addFolderButton.AddToClassList("toolbar-button");
            actionsRow.Add(addFolderButton);

            Button addAssetButton = new Button(PickAndAddAssetFile)
            {
                text = "+ Ассет..."
            };
            addAssetButton.AddToClassList("toolbar-button");
            actionsRow.Add(addAssetButton);

            Button addSelectedProjectButton = new Button(AddSelectedFromProject)
            {
                text = "+ Выделенные в Project"
            };
            addSelectedProjectButton.AddToClassList("toolbar-button");
            actionsRow.Add(addSelectedProjectButton);

            if (_allowSceneObjects && _sceneStore != null)
            {
                Button addSelectedHierarchyButton = new Button(delegate
                {
                    AddSelectedFromHierarchy(includeChildren: false);
                })
                {
                    text = "+ Hierarchy (объект)"
                };
                addSelectedHierarchyButton.AddToClassList("toolbar-button");
                actionsRow.Add(addSelectedHierarchyButton);

                Button addSelectedBranchButton = new Button(delegate
                {
                    AddSelectedFromHierarchy(includeChildren: true);
                })
                {
                    text = "+ Hierarchy (ветка)"
                };
                addSelectedBranchButton.AddToClassList("toolbar-button");
                actionsRow.Add(addSelectedBranchButton);
            }

            _clearButton = new Button(ClearAllConfirmed)
            {
                text = "Очистить все"
            };
            _clearButton.AddToClassList("danger-button");
            actionsRow.Add(_clearButton);

            toolbar.Add(actionsRow);
            _hostContainer.Add(toolbar);

            VisualElement dropZone = new VisualElement();
            dropZone.AddToClassList("drop-zone");
            Label dropHint = new Label(_allowSceneObjects
                ? "Перетащите сюда объекты из Hierarchy или папки/ассеты из Project (удерживайте Shift при броске для исключения всей ветки)"
                : "Перетащите сюда папки или ассеты из окна Project для добавления в исключения");
            dropHint.AddToClassList("drop-zone-label");
            dropZone.Add(dropHint);
            _hostContainer.Add(dropZone);

            VisualElement bulkBar = new VisualElement();
            bulkBar.AddToClassList("bulk-bar");
            _summaryLabel = new Label("Исключений нет");
            _summaryLabel.AddToClassList("summary-label");
            bulkBar.Add(_summaryLabel);

            string storagePath = _assetStore != null
                ? _assetStore.StorageRelativePath
                : (_sceneStore != null ? _sceneStore.StorageRelativePath : string.Empty);
            Label storageHint = new Label(storagePath);
            storageHint.AddToClassList("exclusion-storage-hint");
            bulkBar.Add(storageHint);
            _hostContainer.Add(bulkBar);

            _listScrollView = new ScrollView();
            _listScrollView.AddToClassList("list-scroll");
            _hostContainer.Add(_listScrollView);

            EditorWindowUiHelper.RegisterDragAndDropZone(dropZone, dropZone, CanAcceptDrop, HandleDrop);
            EditorWindowUiHelper.RegisterDragAndDropZone(_listScrollView, dropZone, CanAcceptDrop, HandleDrop);
        }

        private VisualElement BuildAssetRow(AssetPathExclusionEntry entry, int index)
        {
            bool exists = _assetStore != null
                ? _assetStore.ExistsInProject(entry)
                : (!string.IsNullOrEmpty(entry.guid) && !string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(entry.guid))) ||
                  AssetPathExclusionStore.IsValidProjectPath(entry.path);

            VisualElement row = new VisualElement();
            row.AddToClassList("exclusion-row");
            if (!exists)
            {
                row.AddToClassList("exclusion-row-missing");
            }
            else if (entry.isFolder)
            {
                row.AddToClassList("exclusion-row-folder");
            }
            else
            {
                row.AddToClassList("exclusion-row-asset");
            }

            VisualElement info = new VisualElement();
            info.AddToClassList("exclusion-row-info");

            Label kindBadge = new Label(entry.isFolder ? "ПАПКА" : "АССЕТ");
            kindBadge.AddToClassList("badge");
            kindBadge.AddToClassList(entry.isFolder ? "badge-folder" : "badge-asset");
            info.Add(kindBadge);

            if (!exists)
            {
                Label missingBadge = new Label("НЕ НАЙДЕН");
                missingBadge.AddToClassList("badge");
                missingBadge.AddToClassList("badge-missing");
                info.Add(missingBadge);
            }

            string displayPath = string.IsNullOrEmpty(entry.path) ? $"GUID: {entry.guid}" : entry.path;
            Button pathLink = new Button(delegate
            {
                EditorWindowUiHelper.PingAssetPath(entry.path);
            })
            {
                text = displayPath
            };
            pathLink.AddToClassList("link-button");
            pathLink.SetEnabled(exists && !string.IsNullOrEmpty(entry.path));
            info.Add(pathLink);

            row.Add(info);

            VisualElement rightGroup = new VisualElement();
            rightGroup.AddToClassList("card-actions-row");

            _customAssetRowDecorator?.Invoke(rightGroup, entry, index);

            Button removeButton = new Button(delegate
            {
                if (_assetStore != null)
                {
                    _assetStore.RemoveAt(index);
                }
                else
                {
                    _sceneStore?.RemoveAssetAt(index);
                }

                NotifyMutated();
            })
            {
                text = "Убрать"
            };
            removeButton.AddToClassList("exclusion-remove-btn");
            rightGroup.Add(removeButton);

            row.Add(rightGroup);
            return row;
        }

        private VisualElement BuildSceneObjectRow(SceneObjectExclusionEntry entry, int index)
        {
            GameObject liveObject = null;
            bool isSceneLoaded = false;
            if (_sceneStore != null)
            {
                liveObject = _sceneStore.TryResolveLiveObject(entry, out isSceneLoaded);
            }

            VisualElement row = new VisualElement();
            row.AddToClassList("exclusion-row");
            row.AddToClassList(isSceneLoaded && liveObject == null ? "exclusion-row-missing" : "exclusion-row-scene");

            VisualElement info = new VisualElement();
            info.AddToClassList("exclusion-row-info");

            Label kindBadge = new Label(entry.includeChildren ? "ВЕТКА СЦЕНЫ" : "ОБЪЕКТ СЦЕНЫ");
            kindBadge.AddToClassList("badge");
            kindBadge.AddToClassList(entry.includeChildren ? "badge-branch" : "badge-scene-obj");
            info.Add(kindBadge);

            if (!isSceneLoaded && !string.IsNullOrEmpty(entry.cachedContainerPath))
            {
                Label unloadedBadge = new Label("ДРУГАЯ СЦЕНА");
                unloadedBadge.AddToClassList("badge");
                unloadedBadge.AddToClassList("badge-info");
                info.Add(unloadedBadge);
            }
            else if (isSceneLoaded && liveObject == null)
            {
                Label missingBadge = new Label("НЕ НАЙДЕН");
                missingBadge.AddToClassList("badge");
                missingBadge.AddToClassList("badge-missing");
                info.Add(missingBadge);
            }

            string sceneShort = string.IsNullOrEmpty(entry.cachedContainerPath)
                ? "Сцена"
                : System.IO.Path.GetFileNameWithoutExtension(entry.cachedContainerPath);
            string displayTitle = $"{sceneShort}: {entry.cachedHierarchyPath}";

            Button pingButton = new Button(delegate
            {
                if (liveObject != null)
                {
                    EditorWindowUiHelper.PingObject(liveObject);
                }
                else if (!string.IsNullOrEmpty(entry.cachedContainerPath))
                {
                    EditorWindowUiHelper.PingAssetPath(entry.cachedContainerPath);
                }
            })
            {
                text = displayTitle
            };
            pingButton.AddToClassList("link-button");
            info.Add(pingButton);
            row.Add(info);

            Button removeButton = new Button(delegate
            {
                _sceneStore?.RemoveObjectAt(index);
                NotifyMutated();
            })
            {
                text = "Убрать"
            };
            removeButton.AddToClassList("exclusion-remove-btn");
            row.Add(removeButton);

            return row;
        }

        private VisualElement BuildPatternRow(NamePatternExclusionEntry entry, int index)
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("exclusion-row");
            row.AddToClassList("exclusion-row-pattern");

            VisualElement info = new VisualElement();
            info.AddToClassList("exclusion-row-info");

            Label badge = new Label(entry.isPrefix ? "ПРЕФИКС ИМЕНИ" : "ТОЧНОЕ ИМЯ");
            badge.AddToClassList("badge");
            badge.AddToClassList("badge-pattern");
            info.Add(badge);

            Label textLabel = new Label(entry.isPrefix ? $"{entry.pattern}*" : entry.pattern);
            textLabel.AddToClassList("summary-label");
            info.Add(textLabel);
            row.Add(info);

            Button removeButton = new Button(delegate
            {
                _sceneStore?.RemovePatternAt(index);
                NotifyMutated();
            })
            {
                text = "Убрать"
            };
            removeButton.AddToClassList("exclusion-remove-btn");
            row.Add(removeButton);
            return row;
        }

        private void AddPickedObject()
        {
            AddFromUnityObject(_objectPickerField.value, includeChildren: false);
            _objectPickerField.SetValueWithoutNotify(null);
        }

        private void AddPickedObjectBranch()
        {
            AddFromUnityObject(_objectPickerField.value, includeChildren: true);
            _objectPickerField.SetValueWithoutNotify(null);
        }

        private void AddTypedPattern()
        {
            if (_patternField == null || _sceneStore == null)
            {
                return;
            }

            if (_sceneStore.AddNamePattern(_patternField.value, _patternPrefixToggle != null && _patternPrefixToggle.value))
            {
                _patternField.SetValueWithoutNotify(string.Empty);
                NotifyMutated();
            }
        }

        private void PickAndAddFolder()
        {
            string chosenFolder = EditorUtility.OpenFolderPanel("Выберите папку для исключения", Application.dataPath, string.Empty);
            if (string.IsNullOrEmpty(chosenFolder))
            {
                return;
            }

            string relativePath = TryConvertFullToProjectPath(chosenFolder);
            if (!string.IsNullOrEmpty(relativePath) && TryAddAssetPath(relativePath))
            {
                NotifyMutated();
            }
        }

        private void PickAndAddAssetFile()
        {
            string chosenFile = EditorUtility.OpenFilePanel("Выберите ассет для исключения", Application.dataPath, string.Empty);
            if (string.IsNullOrEmpty(chosenFile))
            {
                return;
            }

            string relativePath = TryConvertFullToProjectPath(chosenFile);
            if (!string.IsNullOrEmpty(relativePath) && TryAddAssetPath(relativePath))
            {
                NotifyMutated();
            }
        }

        private void AddSelectedFromProject()
        {
            UnityEngine.Object[] selectedAssets = Selection.GetFiltered<UnityEngine.Object>(SelectionMode.Assets);
            bool anyAdded = false;
            for (int index = 0; index < selectedAssets.Length; index++)
            {
                string path = AssetDatabase.GetAssetPath(selectedAssets[index]);
                if (!string.IsNullOrEmpty(path) && TryAddAssetPath(path))
                {
                    anyAdded = true;
                }
            }

            if (anyAdded)
            {
                NotifyMutated();
            }
        }

        private void AddSelectedFromHierarchy(bool includeChildren)
        {
            if (_sceneStore == null)
            {
                return;
            }

            GameObject[] selectedObjects = Selection.gameObjects;
            bool anyAdded = false;
            for (int index = 0; index < selectedObjects.Length; index++)
            {
                GameObject candidate = selectedObjects[index];
                if (candidate != null && !EditorUtility.IsPersistent(candidate))
                {
                    if (_sceneStore.AddSceneGameObject(candidate, includeChildren))
                    {
                        anyAdded = true;
                    }
                }
            }

            if (anyAdded)
            {
                NotifyMutated();
            }
        }

        private void ClearAllConfirmed()
        {
            if (!EditorUtility.DisplayDialog(
                    "Очистить исключения",
                    "Удалить все записи из списка исключений этого инструмента?",
                    "Очистить",
                    "Отмена"))
            {
                return;
            }

            _assetStore?.Clear();
            _sceneStore?.ClearAll();
            NotifyMutated();
        }

        private bool CanAcceptDrop(
            IReadOnlyList<UnityEngine.Object> objectReferences,
            IReadOnlyList<string> paths)
        {
            if (paths != null)
            {
                for (int index = 0; index < paths.Count; index++)
                {
                    string normalized = AssetPathExclusionStore.NormalizeAssetPath(paths[index]);
                    if (AssetPathExclusionStore.IsValidProjectPath(normalized))
                    {
                        return true;
                    }
                }
            }

            if (_allowSceneObjects && _sceneStore != null && objectReferences != null)
            {
                for (int index = 0; index < objectReferences.Count; index++)
                {
                    UnityEngine.Object reference = objectReferences[index];
                    if (reference is GameObject droppedObject && !EditorUtility.IsPersistent(droppedObject))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void HandleDrop(
            IReadOnlyList<UnityEngine.Object> objectReferences,
            IReadOnlyList<string> paths)
        {
            bool anyAdded = false;
            bool includeBranch = Event.current != null && Event.current.shift;

            if (paths != null)
            {
                for (int index = 0; index < paths.Count; index++)
                {
                    if (TryAddAssetPath(paths[index]))
                    {
                        anyAdded = true;
                    }
                }
            }

            if (_allowSceneObjects && _sceneStore != null && objectReferences != null)
            {
                for (int index = 0; index < objectReferences.Count; index++)
                {
                    if (objectReferences[index] is GameObject droppedObject && !EditorUtility.IsPersistent(droppedObject))
                    {
                        if (_sceneStore.AddSceneGameObject(droppedObject, includeBranch))
                        {
                            anyAdded = true;
                        }
                    }
                }
            }

            if (anyAdded)
            {
                NotifyMutated();
            }
        }

        private void AddFromUnityObject(UnityEngine.Object pickedObject, bool includeChildren)
        {
            if (pickedObject == null)
            {
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(pickedObject);
            if (!string.IsNullOrEmpty(assetPath))
            {
                if (TryAddAssetPath(assetPath))
                {
                    NotifyMutated();
                }

                return;
            }

            if (_allowSceneObjects && _sceneStore != null)
            {
                GameObject targetGameObject = pickedObject as GameObject;
                if (targetGameObject == null && pickedObject is Component targetComponent)
                {
                    targetGameObject = targetComponent.gameObject;
                }

                if (targetGameObject != null && _sceneStore.AddSceneGameObject(targetGameObject, includeChildren))
                {
                    NotifyMutated();
                }
            }
        }

        private bool TryAddAssetPath(string rawPath)
        {
            if (_assetStore != null)
            {
                return _assetStore.AddPath(rawPath);
            }

            if (_sceneStore != null)
            {
                return _sceneStore.AddAssetPath(rawPath);
            }

            return false;
        }

        private static string TryConvertFullToProjectPath(string fullDiskPath)
        {
            string normalizedFull = fullDiskPath.Replace('\\', '/').TrimEnd('/');
            string normalizedDataPath = Application.dataPath.Replace('\\', '/').TrimEnd('/');

            if (string.Equals(normalizedFull, normalizedDataPath, StringComparison.OrdinalIgnoreCase))
            {
                return "Assets";
            }

            if (normalizedFull.StartsWith(normalizedDataPath + "/", StringComparison.OrdinalIgnoreCase))
            {
                return "Assets/" + normalizedFull.Substring(normalizedDataPath.Length + 1);
            }

            EditorUtility.DisplayDialog(
                "Путь вне Assets",
                "Можно добавлять только папки и файлы внутри папки Assets текущего проекта.",
                "Понятно");
            return string.Empty;
        }

        private void NotifyMutated()
        {
            Refresh();
            _onExclusionsMutated?.Invoke();
        }
    }
}
