using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class NavMeshAutoBaker
{
    private const int GroundAndPropsMask = 51;
    private const float VoxelSize = 0.12f;
    private const float MinRegionArea = 0.25f;

    [MenuItem("Tools/JingleJam/Bake Navigation")]
    public static void BakeActiveScene()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
        {
            Debug.LogError("[NavMeshAutoBaker] Open and save a scene before baking.");
            return;
        }

        NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>();
        if (surface == null)
        {
            Debug.LogError("[NavMeshAutoBaker] No NavMeshSurface found in active scene.");
            return;
        }

        Transform oldManualLinks = surface.transform.Find("grp_stair_links");
        if (oldManualLinks != null)
        {
            Object.DestroyImmediate(oldManualLinks.gameObject);
        }

        ConfigureModifiers(scene);
        ConfigureSurface(surface);

        List<GameObject> tempProxies = CreatePropTopProxies(scene);
        try
        {
            Physics.SyncTransforms();
            surface.RemoveData();
            surface.BuildNavMesh();
        }
        finally
        {
            DestroyProxies(tempProxies);
        }

        SaveNavMeshAsset(scene, surface);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        NavMeshJumpLinkBuilder linkBuilder = surface.GetComponent<NavMeshJumpLinkBuilder>();
        int linkCount = 0;
        if (linkBuilder != null)
        {
            linkBuilder.RebuildLinks();
            linkCount = CountActiveLinks(linkBuilder);
            linkBuilder.ClearLinks();
        }

        Debug.Log($"[NavMeshAutoBaker] Baked '{scene.name}': proxies={tempProxies.Count}, verts={tri.vertices.Length}, tris={tri.indices.Length / 3}, autoJumpLinks={linkCount}");
    }

    private static List<GameObject> CreatePropTopProxies(Scene scene)
    {
        List<GameObject> proxies = new List<GameObject>();
        GameObject container = new GameObject("__temp_navmesh_proxies");
        SceneManager.MoveGameObjectToScene(container, scene);
        proxies.Add(container);

        GameObject[] roots = scene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            BoxCollider[] boxes = roots[r].GetComponentsInChildren<BoxCollider>(true);
            for (int i = 0; i < boxes.Length; i++)
            {
                BoxCollider box = boxes[i];
                if (!box.enabled || box.isTrigger || !box.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!ShouldGenerateTopProxy(box.transform))
                {
                    continue;
                }

                Vector3 worldScale = box.transform.lossyScale;
                Vector3 absSize = new Vector3(
                    Mathf.Abs(box.size.x * worldScale.x),
                    Mathf.Abs(box.size.y * worldScale.y),
                    Mathf.Abs(box.size.z * worldScale.z));

                if (absSize.x < 0.5f || absSize.z < 0.5f || absSize.y < 0.1f)
                {
                    continue;
                }

                Vector3 topCenter = box.transform.TransformPoint(box.center) + Vector3.up * (box.bounds.extents.y - 0.04f);
                Vector3 proxySize = new Vector3(box.bounds.size.x, 0.08f, box.bounds.size.z);

                // Match visual rotation only for upright props; keep tilted carts flat-topped at collider maxY
                GameObject proxy = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(proxy.GetComponent<Collider>());
                proxy.name = $"proxy_{box.gameObject.name}";
                proxy.layer = 0;
                proxy.transform.SetParent(container.transform, true);

                if (box.transform.up.y >= 0.92f)
                {
                    Vector3 flatFwd = new Vector3(box.transform.forward.x, 0f, box.transform.forward.z);
                    if (flatFwd.sqrMagnitude > 0.01f)
                    {
                        proxy.transform.rotation = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);
                    }

                    proxy.transform.position = box.transform.TransformPoint(box.center + new Vector3(0f, box.size.y * 0.5f, 0f)) - Vector3.up * 0.04f;
                    proxy.transform.localScale = new Vector3(absSize.x, 0.08f, absSize.z);
                }
                else
                {
                    proxy.transform.rotation = Quaternion.identity;
                    proxy.transform.position = topCenter;
                    proxy.transform.localScale = proxySize;
                }

                proxies.Add(proxy);
            }
        }

        return proxies;
    }

    private static bool ShouldGenerateTopProxy(Transform tr)
    {
        Transform current = tr;
        while (current != null)
        {
            string lower = current.name.ToLowerInvariant();
            if (lower.StartsWith("pf_basket")
                || lower.StartsWith("pf_hub_cart")
                || lower.StartsWith("pf_hub_crate")
                || lower.StartsWith("pf_bochka"))
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    private static void DestroyProxies(List<GameObject> proxies)
    {
        for (int i = proxies.Count - 1; i >= 0; i--)
        {
            if (proxies[i] != null)
            {
                Object.DestroyImmediate(proxies[i]);
            }
        }
    }

    private static void ConfigureModifiers(Scene scene)
    {
        string[] ignoredRoots =
        {
            "GiftTurnInMarker",
            "HubExclusionZone",
            "WeaponChestSystem",
            "grp_tree_gift_anchor",
            "pf_vfx_snowfall",
            "pf_vfx_snowfall_1",
            "pf_vfx_snowfall_pivot",
            "pf_hud_canvas"
        };

        for (int i = 0; i < ignoredRoots.Length; i++)
        {
            GameObject go = FindRoot(scene, ignoredRoots[i]);
            if (go != null)
            {
                SetIgnored(go);
            }
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            Transform[] allTransforms = roots[r].GetComponentsInChildren<Transform>(true);
            for (int t = 0; t < allTransforms.Length; t++)
            {
                Transform tr = allTransforms[t];
                string lower = tr.name.ToLowerInvariant();

                if (lower.StartsWith("pf_hub_lenta")
                    || lower.StartsWith("pf_hub_venok")
                    || lower.StartsWith("pf_torch")
                    || lower.Contains("vfx_"))
                {
                    SetIgnored(tr.gameObject);
                    continue;
                }

                if (lower.StartsWith("pf_christmas_tree"))
                {
                    NavMeshModifier mod = GetOrAddModifier(tr.gameObject);
                    mod.ignoreFromBuild = false;
                    mod.overrideArea = true;
                    mod.area = 1;
                    mod.applyToChildren = true;
                    EditorUtility.SetDirty(mod);
                }
            }
        }
    }

    private static void ConfigureSurface(NavMeshSurface surface)
    {
        surface.agentTypeID = 0;
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        surface.layerMask = GroundAndPropsMask;
        surface.overrideVoxelSize = true;
        surface.voxelSize = VoxelSize;
        surface.minRegionArea = MinRegionArea;
        surface.ignoreNavMeshAgent = true;
        surface.ignoreNavMeshObstacle = true;
        EditorUtility.SetDirty(surface);
    }

    private static void SaveNavMeshAsset(Scene scene, NavMeshSurface surface)
    {
        string sceneDir = Path.GetDirectoryName(scene.path).Replace('\\', '/');
        string folderPath = $"{sceneDir}/{scene.name}";
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            AssetDatabase.CreateFolder(sceneDir, scene.name);
        }

        string assetPath = $"{folderPath}/NavMesh-{surface.gameObject.name}.asset";
        NavMeshData existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(surface.navMeshData, existing);
            surface.navMeshData = existing;
            surface.AddData();
            EditorUtility.SetDirty(existing);
        }
        else
        {
            AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
        }

        EditorUtility.SetDirty(surface);
        AssetDatabase.SaveAssets();
    }

    private static void SetIgnored(GameObject go)
    {
        NavMeshModifier mod = GetOrAddModifier(go);
        mod.ignoreFromBuild = true;
        mod.overrideArea = false;
        mod.applyToChildren = true;
        EditorUtility.SetDirty(mod);
    }

    private static NavMeshModifier GetOrAddModifier(GameObject go)
    {
        NavMeshModifier mod = go.GetComponent<NavMeshModifier>();
        if (mod == null)
        {
            mod = go.AddComponent<NavMeshModifier>();
        }

        return mod;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name == name)
            {
                return roots[i];
            }
        }

        return null;
    }

    private static int CountActiveLinks(NavMeshJumpLinkBuilder builder)
    {
        System.Reflection.FieldInfo field = typeof(NavMeshJumpLinkBuilder).GetField(
            "_links",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (field == null)
        {
            return 0;
        }

        System.Collections.ICollection links = field.GetValue(builder) as System.Collections.ICollection;
        if (links == null)
        {
            return 0;
        }

        return links.Count;
    }
}
