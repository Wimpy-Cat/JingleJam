using System;
using System.Collections.Generic;
using CoopGame.Editor.AssetNaming;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame.Editor.SceneNaming
{
    public sealed class SceneAuditItem
    {
        public GameObject Target { get; }
        public string HierarchyPath { get; }
        public string CurrentName { get; private set; }
        public SceneObjectCategory Category { get; private set; }
        public string RoleSuffixHint { get; }
        public bool IsValid { get; private set; }
        public string ErrorReason { get; private set; }
        public string SuggestedName { get; private set; }
        public ResolutionAction Action { get; set; }
        public string ManualName { get; set; }

        public SceneAuditItem(
            GameObject target,
            string hierarchyPath,
            SceneObjectCategory category,
            string roleSuffixHint)
        {
            Target = target;
            HierarchyPath = hierarchyPath;
            CurrentName = target != null ? target.name : string.Empty;
            Category = category;
            RoleSuffixHint = roleSuffixHint;
            Action = ResolutionAction.Ignore;

            Recalculate();
            ManualName = SuggestedName;
        }

        public void SetCategory(SceneObjectCategory newCategory)
        {
            if (Category == newCategory)
            {
                return;
            }

            bool wasManualSynced = ManualName == SuggestedName;
            Category = newCategory;
            Recalculate();
            if (wasManualSynced)
            {
                ManualName = SuggestedName;
            }
        }

        public void Recalculate()
        {
            CurrentName = Target != null ? Target.name : string.Empty;
            IsValid = SceneNamingRules.ValidateName(CurrentName, Category, out string reason);
            ErrorReason = reason;
            SuggestedName = IsValid
                ? CurrentName
                : SceneNamingRules.SuggestName(CurrentName, Category, RoleSuffixHint);
        }

        public string GetTargetName()
        {
            return Action switch
            {
                ResolutionAction.AutoRename => SuggestedName,
                ResolutionAction.ManualRename => ManualName?.Trim() ?? string.Empty,
                _ => CurrentName
            };
        }
    }

    public static class SceneNamingScanner
    {
        public static List<SceneAuditItem> ScanActiveScene(
            bool skipPrefabChildren,
            bool checkGroups,
            bool checkPrefabInstances)
        {
            var results = new List<SceneAuditItem>();
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded)
            {
                return results;
            }

            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                ScanRecursive(
                    roots[i],
                    roots[i].name,
                    skipPrefabChildren,
                    checkGroups,
                    checkPrefabInstances,
                    results);
            }

            return results;
        }

        public static int ApplyRenames(IReadOnlyList<SceneAuditItem> items)
        {
            var targets = new List<UnityEngine.Object>();
            var pending = new List<(SceneAuditItem item, string targetName)>();

            for (int i = 0; i < items.Count; i++)
            {
                SceneAuditItem item = items[i];
                if (item.Action == ResolutionAction.Ignore || item.Target == null)
                {
                    continue;
                }

                string targetName = item.GetTargetName();
                if (string.IsNullOrWhiteSpace(targetName) ||
                    string.Equals(targetName, item.Target.name, StringComparison.Ordinal))
                {
                    continue;
                }

                targets.Add(item.Target);
                pending.Add((item, targetName));
            }

            if (pending.Count == 0)
            {
                return 0;
            }

            Undo.RecordObjects(targets.ToArray(), "Rename Scene Objects");
            for (int i = 0; i < pending.Count; i++)
            {
                pending[i].item.Target.name = pending[i].targetName;
                EditorUtility.SetDirty(pending[i].item.Target);
            }

            return pending.Count;
        }

        private static void ScanRecursive(
            GameObject go,
            string hierarchyPath,
            bool skipPrefabChildren,
            bool checkGroups,
            bool checkPrefabInstances,
            List<SceneAuditItem> results)
        {
            PrefabAssetType prefabType = PrefabUtility.GetPrefabAssetType(go);
            bool isOutermostPrefab = (prefabType == PrefabAssetType.Regular || prefabType == PrefabAssetType.Variant) &&
                                     PrefabUtility.IsOutermostPrefabInstanceRoot(go);

            if (isOutermostPrefab)
            {
                if (checkPrefabInstances)
                {
                    results.Add(new SceneAuditItem(
                        go,
                        hierarchyPath,
                        SceneObjectCategory.PrefabInstance,
                        string.Empty));
                }

                if (skipPrefabChildren)
                {
                    return;
                }
            }

            if (!isOutermostPrefab && TryClassifySceneObject(
                    go,
                    checkGroups,
                    out SceneObjectCategory category,
                    out string suffixHint))
            {
                results.Add(new SceneAuditItem(go, hierarchyPath, category, suffixHint));
            }

            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                GameObject child = t.GetChild(i).gameObject;
                ScanRecursive(
                    child,
                    $"{hierarchyPath}/{child.name}",
                    skipPrefabChildren,
                    checkGroups,
                    checkPrefabInstances,
                    results);
            }
        }

        private static bool TryClassifySceneObject(
            GameObject go,
            bool checkGroups,
            out SceneObjectCategory category,
            out string suffixHint)
        {
            category = SceneObjectCategory.GroupContainer;
            suffixHint = string.Empty;

            if (go.GetComponent<Canvas>() != null)
            {
                category = SceneObjectCategory.Canvas;
                return true;
            }

            Component[] comps = go.GetComponents<Component>();
            bool hasDirector = false;
            bool hasCameraOrCinemachine = false;
            Light lightComp = null;
            bool hasVolume = false;
            bool hasAudioSource = false;
            bool hasParticles = false;
            bool hasProbe = false;
            bool hasRenderer = false;
            Collider colliderComp = null;
            int nonTransformCount = 0;

            for (int i = 0; i < comps.Length; i++)
            {
                Component c = comps[i];
                if (c == null || c is Transform || c is RectTransform)
                {
                    continue;
                }

                nonTransformCount++;
                string typeName = c.GetType().Name;

                if (typeName == "PlayableDirector")
                {
                    hasDirector = true;
                }
                else if (c is Camera || typeName.Contains("Cinemachine"))
                {
                    hasCameraOrCinemachine = true;
                }
                else if (c is Light l)
                {
                    lightComp = l;
                }
                else if (typeName == "Volume")
                {
                    hasVolume = true;
                }
                else if (c is AudioSource)
                {
                    hasAudioSource = true;
                }
                else if (c is ParticleSystem)
                {
                    hasParticles = true;
                }
                else if (c is ReflectionProbe || c is LightProbeGroup)
                {
                    hasProbe = true;
                }
                else if (c is Renderer)
                {
                    hasRenderer = true;
                }
                else if (c is Collider col)
                {
                    colliderComp = col;
                }
            }

            if (hasDirector)
            {
                category = SceneObjectCategory.Timeline;
                return true;
            }

            if (hasCameraOrCinemachine)
            {
                category = SceneObjectCategory.Camera;
                return true;
            }

            if (lightComp != null)
            {
                category = SceneObjectCategory.Light;
                suffixHint = lightComp.type switch
                {
                    LightType.Directional => "_dir",
                    LightType.Point => "_pnt",
                    LightType.Spot => "_spt",
                    LightType.Rectangle => "_area",
                    LightType.Disc => "_area",
                    _ => string.Empty
                };
                return true;
            }

            if (hasVolume)
            {
                category = SceneObjectCategory.Volume;
                return true;
            }

            if (hasAudioSource)
            {
                category = SceneObjectCategory.AudioSource;
                return true;
            }

            if (hasParticles)
            {
                category = SceneObjectCategory.ParticleSystem;
                return true;
            }

            if (hasProbe)
            {
                category = SceneObjectCategory.Probe;
                return true;
            }

            if (colliderComp != null && !hasRenderer)
            {
                category = colliderComp.isTrigger
                    ? SceneObjectCategory.Trigger
                    : SceneObjectCategory.ColliderBarrier;
                return true;
            }

            if (checkGroups && nonTransformCount == 0 && go.transform.childCount > 0)
            {
                category = SceneObjectCategory.GroupContainer;
                return true;
            }

            return false;
        }
    }
}
