using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;

namespace CoopGame.Editor.AssetOptimization
{
    /// <summary>
    /// Batch asset optimization, UI SpriteAtlas setup, and 3D texture atlas baker.
    /// </summary>
    public static class AssetOptimizationTool
    {
        private const string ArtRoot = "Assets/!Game/Art";
        private const string TexturesRoot = "Assets/!Game/Art/Textures";
        private const string SpritesRoot = "Assets/!Game/Art/Sprites";
        private const string ModelsRoot = "Assets/!Game/Art/Models";
        private const string PrefabsRoot = "Assets/!Game/Prefabs";

        private const string UiAtlasPath = "Assets/!Game/Art/Sprites/atl_ui_sprites.spriteatlas";
        private const string PropsAtlasTexPath = "Assets/!Game/Art/Textures/t_atlas_props_bc.png";
        private const string PropsAtlasUrpMatPath = "Assets/!Game/Art/Materials/mat_atlas_props.mat";
        private const string PropsAtlasPsxMatPath = "Assets/!Game/Art/Materials/mat_atlas_psx_props.mat";
        private const string AtlasedMeshesFolder = "Assets/!Game/Art/Models/Atlased";

        private const string PsxShaderName = "Custom/PSX_VertexClipping";
        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int MetallicGlossMapId = Shader.PropertyToID("_MetallicGlossMap");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int OcclusionMapId = Shader.PropertyToID("_OcclusionMap");

        [MenuItem("Tools/Optimization/1. Optimize Texture & Model Import Settings")]
        public static void OptimizeAllImportSettings()
        {
            int texturesUpdated = OptimizeTextures();
            int modelsUpdated = OptimizeModels();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[AssetOptimization] Updated {texturesUpdated} textures and {modelsUpdated} FBX models.");
        }

        [MenuItem("Tools/Optimization/2. Create & Pack UI SpriteAtlas")]
        public static void CreateOrUpdateUiSpriteAtlas()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.AlwaysOnAtlas;

            SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(UiAtlasPath);
            if (atlas == null)
            {
                atlas = new SpriteAtlas();
                AssetDatabase.CreateAsset(atlas, UiAtlasPath);
            }

            SpriteAtlasPackingSettings packSettings = new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                enableRotation = false,
                enableTightPacking = true,
                padding = 4
            };
            atlas.SetPackingSettings(packSettings);

            SpriteAtlasTextureSettings texSettings = new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Point
            };
            atlas.SetTextureSettings(texSettings);

            TextureImporterPlatformSettings platformSettings = atlas.GetPlatformSettings("DefaultTexturePlatform");
            platformSettings.maxTextureSize = 2048;
            platformSettings.textureCompression = TextureImporterCompression.Compressed;
            platformSettings.crunchedCompression = true;
            platformSettings.compressionQuality = 50;
            atlas.SetPlatformSettings(platformSettings);

            UnityEngine.Object spritesFolder = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(SpritesRoot);
            if (spritesFolder != null)
            {
                UnityEngine.Object[] existing = atlas.GetPackables();
                if (existing.Length > 0)
                {
                    atlas.Remove(existing);
                }

                atlas.Add(new UnityEngine.Object[] { spritesFolder });
            }

            EditorUtility.SetDirty(atlas);
            AssetDatabase.SaveAssets();
            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget);
            Debug.Log($"[AssetOptimization] UI SpriteAtlas packed at {UiAtlasPath}.");
        }

        [MenuItem("Tools/Optimization/3. Bake Non-Tiling 3D Textures Into Atlas")]
        public static void Bake3DTexturesIntoAtlas()
        {
            EnsureFolderExists(AtlasedMeshesFolder);

            List<MeshTarget> targets = CollectMeshTargets();
            if (targets.Count == 0)
            {
                Debug.LogWarning("[AssetOptimization] No eligible 0..1 UV meshes found to atlas.");
                return;
            }

            List<Texture2D> uniqueTextures = new List<Texture2D>();
            Dictionary<Texture2D, int> textureToIndex = new Dictionary<Texture2D, int>();

            foreach (MeshTarget target in targets)
            {
                if (!textureToIndex.ContainsKey(target.SourceTexture))
                {
                    textureToIndex[target.SourceTexture] = uniqueTextures.Count;
                    uniqueTextures.Add(target.SourceTexture);
                }
            }

            int tileSize = uniqueTextures.Count > 16 ? 256 : 512;
            Texture2D[] readableCopies = new Texture2D[uniqueTextures.Count];
            for (int i = 0; i < uniqueTextures.Count; i++)
            {
                readableCopies[i] = CreateReadableResizedCopy(uniqueTextures[i], tileSize);
            }

            Texture2D atlasTexture = new Texture2D(2048, 2048, TextureFormat.RGBA32, true);
            Rect[] rects = atlasTexture.PackTextures(readableCopies, 4, 2048, false);

            for (int i = 0; i < readableCopies.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(readableCopies[i]);
            }

            byte[] pngBytes = atlasTexture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(atlasTexture);

            File.WriteAllBytes(PropsAtlasTexPath, pngBytes);
            AssetDatabase.ImportAsset(PropsAtlasTexPath, ImportAssetOptions.ForceUpdate);

            TextureImporter atlasImporter = AssetImporter.GetAtPath(PropsAtlasTexPath) as TextureImporter;
            if (atlasImporter != null)
            {
                atlasImporter.maxTextureSize = 2048;
                atlasImporter.filterMode = FilterMode.Point;
                atlasImporter.textureCompression = TextureImporterCompression.Compressed;
                atlasImporter.crunchedCompression = true;
                atlasImporter.compressionQuality = 50;
                atlasImporter.SaveAndReimport();
            }

            Texture2D importedAtlasTex = AssetDatabase.LoadAssetAtPath<Texture2D>(PropsAtlasTexPath);
            Material urpAtlasMaterial = CreateOrUpdateAtlasMaterial(PropsAtlasUrpMatPath, UrpLitShaderName, importedAtlasTex);
            Material psxAtlasMaterial = CreateOrUpdateAtlasMaterial(PropsAtlasPsxMatPath, PsxShaderName, importedAtlasTex);

            Dictionary<string, Mesh> remappedMeshes = new Dictionary<string, Mesh>();
            int updatedSceneRenderers = 0;

            foreach (MeshTarget target in targets)
            {
                if (!string.IsNullOrEmpty(target.PrefabPath))
                {
                    continue;
                }

                int texIdx = textureToIndex[target.SourceTexture];
                Rect rect = rects[texIdx];
                string cacheKey = $"{target.SourceMesh.GetEntityId()}_{texIdx}";

                if (!remappedMeshes.TryGetValue(cacheKey, out Mesh remappedMesh))
                {
                    remappedMesh = CreateRemappedMesh(target.SourceMesh, rect, target.SourceTexture.name);
                    remappedMeshes[cacheKey] = remappedMesh;
                }

                if (target.MeshFilter != null)
                {
                    target.MeshFilter.sharedMesh = remappedMesh;
                }
                else if (target.SkinnedRenderer != null)
                {
                    target.SkinnedRenderer.sharedMesh = remappedMesh;
                }

                target.Renderer.sharedMaterial = target.IsPsxShader ? psxAtlasMaterial : urpAtlasMaterial;
                EditorUtility.SetDirty(target.Renderer);
                updatedSceneRenderers++;
            }

            HashSet<string> prefabPathsToUpdate = new HashSet<string>();
            foreach (MeshTarget target in targets)
            {
                if (!string.IsNullOrEmpty(target.PrefabPath))
                {
                    prefabPathsToUpdate.Add(target.PrefabPath);
                }
            }

            int updatedPrefabs = 0;
            foreach (string prefabPath in prefabPathsToUpdate)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
                bool modified = ApplyAtlasToHierarchy(
                    root,
                    textureToIndex,
                    rects,
                    urpAtlasMaterial,
                    psxAtlasMaterial,
                    remappedMeshes);

                if (modified)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    updatedPrefabs++;
                }

                PrefabUtility.UnloadPrefabContents(root);
            }

            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[AssetOptimization] Baked {uniqueTextures.Count} textures ({tileSize}px) into {PropsAtlasTexPath}; updated {updatedSceneRenderers} scene renderers, {updatedPrefabs} prefabs, and {remappedMeshes.Count} atlased meshes.");
        }

        [MenuItem("Tools/Optimization/Run Full Asset Optimization")]
        public static void RunFullOptimization()
        {
            OptimizeAllImportSettings();
            CreateOrUpdateUiSpriteAtlas();
            Bake3DTexturesIntoAtlas();
        }

        private static int OptimizeTextures()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot });
            int count = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null)
                    {
                        continue;
                    }

                    bool isSprite = path.StartsWith(SpritesRoot, StringComparison.OrdinalIgnoreCase);
                    bool isPropsAtlas = path.Equals(PropsAtlasTexPath, StringComparison.OrdinalIgnoreCase);
                    bool keep1024 = path.EndsWith("Skybox_T.png", StringComparison.OrdinalIgnoreCase)
                        || path.EndsWith("t_window_bc.jpeg", StringComparison.OrdinalIgnoreCase)
                        || path.EndsWith("Door_T.jpeg", StringComparison.OrdinalIgnoreCase)
                        || path.Contains("Gemini_Generated_Image", StringComparison.OrdinalIgnoreCase)
                        || isSprite;

                    int capSize = isPropsAtlas ? 2048 : (keep1024 ? 1024 : 512);
                    importer.GetSourceTextureWidthAndHeight(out int srcWidth, out int srcHeight);
                    int srcMaxDim = Mathf.Max(srcWidth, srcHeight);
                    int targetMaxSize = GetMaxSizeNotExceeding(srcMaxDim, capSize);

                    TextureImporterCompression targetComp = isSprite
                        ? TextureImporterCompression.Uncompressed
                        : TextureImporterCompression.Compressed;
                    bool targetCrunch = !isSprite;
                    TextureImporterNPOTScale targetNpot = (!isSprite && importer.textureType == TextureImporterType.Default)
                        ? TextureImporterNPOTScale.ToNearest
                        : importer.npotScale;

                    bool changed = importer.maxTextureSize != targetMaxSize
                        || importer.filterMode != FilterMode.Point
                        || importer.textureCompression != targetComp
                        || importer.crunchedCompression != targetCrunch
                        || (targetCrunch && importer.compressionQuality != 50)
                        || importer.npotScale != targetNpot;

                    if (!changed)
                    {
                        continue;
                    }

                    importer.maxTextureSize = targetMaxSize;
                    importer.filterMode = FilterMode.Point;
                    importer.textureCompression = targetComp;
                    importer.crunchedCompression = targetCrunch;
                    if (targetCrunch)
                    {
                        importer.compressionQuality = 50;
                    }

                    importer.npotScale = targetNpot;
                    importer.SaveAndReimport();
                    count++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            return count;
        }

        private static int GetMaxSizeNotExceeding(int srcMaxDim, int capSize)
        {
            int limit = srcMaxDim > 0 ? Mathf.Min(srcMaxDim, capSize) : capSize;
            int[] allowedSizes = { 32, 64, 128, 256, 512, 1024, 2048 };
            int best = 32;

            for (int i = 0; i < allowedSizes.Length; i++)
            {
                if (allowedSizes[i] <= limit)
                {
                    best = allowedSizes[i];
                }
            }

            return best;
        }

        private static int OptimizeModels()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ModelsRoot });
            int count = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (importer == null)
                    {
                        continue;
                    }

                    bool changed = importer.meshCompression != ModelImporterMeshCompression.Medium
                        || !importer.optimizeMeshPolygons
                        || !importer.optimizeMeshVertices
                        || importer.importCameras
                        || importer.importLights;

                    if (!changed)
                    {
                        continue;
                    }

                    importer.meshCompression = ModelImporterMeshCompression.Medium;
                    importer.optimizeMeshPolygons = true;
                    importer.optimizeMeshVertices = true;
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.SaveAndReimport();
                    count++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            return count;
        }

        private static List<MeshTarget> CollectMeshTargets()
        {
            List<MeshTarget> targets = new List<MeshTarget>();
            HashSet<Renderer> seenRenderers = new HashSet<Renderer>();

            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded)
                {
                    continue;
                }

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    CollectFromHierarchy(root, null, targets, seenRenderers);
                }
            }

            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsRoot });
            foreach (string guid in prefabGuids)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefabAsset != null)
                {
                    CollectFromHierarchy(prefabAsset, prefabPath, targets, seenRenderers);
                }
            }

            return targets;
        }

        private static void CollectFromHierarchy(
            GameObject root,
            string prefabPath,
            List<MeshTarget> targets,
            HashSet<Renderer> seenRenderers)
        {
            MeshRenderer[] meshRenderers = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer renderer in meshRenderers)
            {
                if (!seenRenderers.Add(renderer))
                {
                    continue;
                }

                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                {
                    continue;
                }

                if (TryValidateTarget(renderer, filter.sharedMesh, out Texture2D tex, out bool isPsx))
                {
                    targets.Add(new MeshTarget
                    {
                        Renderer = renderer,
                        MeshFilter = filter,
                        SourceMesh = filter.sharedMesh,
                        SourceTexture = tex,
                        IsPsxShader = isPsx,
                        PrefabPath = prefabPath
                    });
                }
            }

            SkinnedMeshRenderer[] skinnedRenderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer renderer in skinnedRenderers)
            {
                if (!seenRenderers.Add(renderer) || renderer.sharedMesh == null)
                {
                    continue;
                }

                if (TryValidateTarget(renderer, renderer.sharedMesh, out Texture2D tex, out bool isPsx))
                {
                    targets.Add(new MeshTarget
                    {
                        Renderer = renderer,
                        SkinnedRenderer = renderer,
                        SourceMesh = renderer.sharedMesh,
                        SourceTexture = tex,
                        IsPsxShader = isPsx,
                        PrefabPath = prefabPath
                    });
                }
            }
        }

        private static bool ApplyAtlasToHierarchy(
            GameObject root,
            Dictionary<Texture2D, int> textureToIndex,
            Rect[] rects,
            Material urpAtlasMaterial,
            Material psxAtlasMaterial,
            Dictionary<string, Mesh> remappedMeshes)
        {
            bool modified = false;

            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                {
                    continue;
                }

                if (!TryValidateTarget(renderer, filter.sharedMesh, out Texture2D tex, out bool isPsx))
                {
                    continue;
                }

                if (!textureToIndex.TryGetValue(tex, out int texIdx))
                {
                    continue;
                }

                string cacheKey = $"{filter.sharedMesh.GetEntityId()}_{texIdx}";
                if (!remappedMeshes.TryGetValue(cacheKey, out Mesh remappedMesh))
                {
                    remappedMesh = CreateRemappedMesh(filter.sharedMesh, rects[texIdx], tex.name);
                    remappedMeshes[cacheKey] = remappedMesh;
                }

                filter.sharedMesh = remappedMesh;
                renderer.sharedMaterial = isPsx ? psxAtlasMaterial : urpAtlasMaterial;
                modified = true;
            }

            foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMesh == null)
                {
                    continue;
                }

                if (!TryValidateTarget(renderer, renderer.sharedMesh, out Texture2D tex, out bool isPsx))
                {
                    continue;
                }

                if (!textureToIndex.TryGetValue(tex, out int texIdx))
                {
                    continue;
                }

                string cacheKey = $"{renderer.sharedMesh.GetEntityId()}_{texIdx}";
                if (!remappedMeshes.TryGetValue(cacheKey, out Mesh remappedMesh))
                {
                    remappedMesh = CreateRemappedMesh(renderer.sharedMesh, rects[texIdx], tex.name);
                    remappedMeshes[cacheKey] = remappedMesh;
                }

                renderer.sharedMesh = remappedMesh;
                renderer.sharedMaterial = isPsx ? psxAtlasMaterial : urpAtlasMaterial;
                modified = true;
            }

            return modified;
        }

        private static bool TryValidateTarget(Renderer renderer, Mesh mesh, out Texture2D texture, out bool isPsxShader)
        {
            texture = null;
            isPsxShader = false;

            if (mesh.subMeshCount != 1 || renderer.sharedMaterials.Length != 1)
            {
                return false;
            }

            Material mat = renderer.sharedMaterial;
            if (mat == null || mat.shader == null)
            {
                return false;
            }

            string shaderName = mat.shader.name;
            isPsxShader = shaderName.Equals(PsxShaderName, StringComparison.OrdinalIgnoreCase);
            bool isUrp = shaderName.Equals(UrpLitShaderName, StringComparison.OrdinalIgnoreCase)
                || shaderName.Equals("Universal Render Pipeline/Simple Lit", StringComparison.OrdinalIgnoreCase)
                || shaderName.Equals("Universal Render Pipeline/Unlit", StringComparison.OrdinalIgnoreCase);

            if (!isPsxShader && !isUrp)
            {
                return false;
            }

            if (HasTexture(mat, BumpMapId)
                || HasTexture(mat, MetallicGlossMapId)
                || HasTexture(mat, EmissionMapId)
                || HasTexture(mat, OcclusionMapId))
            {
                return false;
            }

            if (mat.HasProperty(BaseColorId))
            {
                Color baseColor = mat.GetColor(BaseColorId);
                if (Mathf.Abs(baseColor.r - 1f) > 0.02f
                    || Mathf.Abs(baseColor.g - 1f) > 0.02f
                    || Mathf.Abs(baseColor.b - 1f) > 0.02f)
                {
                    return false;
                }
            }

            Texture mainTex = mat.HasProperty(BaseMapId) ? mat.GetTexture(BaseMapId) : null;
            if (mainTex == null && mat.HasProperty(MainTexId))
            {
                mainTex = mat.GetTexture(MainTexId);
            }

            if (!(mainTex is Texture2D tex2D))
            {
                return false;
            }

            string texPath = AssetDatabase.GetAssetPath(tex2D);
            if (string.IsNullOrEmpty(texPath) || !texPath.StartsWith(TexturesRoot, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (texPath.Equals(PropsAtlasTexPath, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            Vector2 scale = mat.HasProperty(BaseMapId) ? mat.GetTextureScale(BaseMapId) : Vector2.one;
            Vector2 offset = mat.HasProperty(BaseMapId) ? mat.GetTextureOffset(BaseMapId) : Vector2.zero;
            if ((scale - Vector2.one).sqrMagnitude > 0.0001f || offset.sqrMagnitude > 0.0001f)
            {
                return false;
            }

            Vector2[] uvs = mesh.uv;
            if (uvs == null || uvs.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < uvs.Length; i++)
            {
                if (uvs[i].x < -0.02f || uvs[i].x > 1.02f || uvs[i].y < -0.02f || uvs[i].y > 1.02f)
                {
                    return false;
                }
            }

            texture = tex2D;
            return true;
        }

        private static bool HasTexture(Material mat, int propId)
        {
            return mat.HasProperty(propId) && mat.GetTexture(propId) != null;
        }

        private static Texture2D CreateReadableResizedCopy(Texture2D source, int maxDimension)
        {
            int width = Mathf.Min(source.width, maxDimension);
            int height = Mathf.Min(source.height, maxDimension);

            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, rt);

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            copy.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            return copy;
        }

        private static Material CreateOrUpdateAtlasMaterial(string matPath, string shaderName, Texture2D atlasTexture)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find(shaderName);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            if (mat.HasProperty(BaseMapId))
            {
                mat.SetTexture(BaseMapId, atlasTexture);
            }

            if (mat.HasProperty(MainTexId))
            {
                mat.SetTexture(MainTexId, atlasTexture);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh CreateRemappedMesh(Mesh source, Rect uvRect, string textureName)
        {
            string safeName = SnakeCaseNormalize(source.name + "_" + textureName);
            string meshPath = $"{AtlasedMeshesFolder}/msh_{safeName}.asset";

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                return existing;
            }

            Mesh clone = UnityEngine.Object.Instantiate(source);
            clone.name = $"msh_{safeName}";

            Vector2[] uvs = clone.uv;
            for (int i = 0; i < uvs.Length; i++)
            {
                float u = Mathf.Clamp01(uvs[i].x);
                float v = Mathf.Clamp01(uvs[i].y);
                uvs[i] = new Vector2(uvRect.x + u * uvRect.width, uvRect.y + v * uvRect.height);
            }

            clone.uv = uvs;
            AssetDatabase.CreateAsset(clone, meshPath);
            return clone;
        }

        private static string SnakeCaseNormalize(string raw)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(raw.Length);
            bool lastUnderscore = false;

            for (int i = 0; i < raw.Length; i++)
            {
                char c = char.ToLowerInvariant(raw[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                    lastUnderscore = false;
                }
                else if (!lastUnderscore && sb.Length > 0)
                {
                    sb.Append('_');
                    lastUnderscore = true;
                }
            }

            string result = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(result) ? "mesh" : result;
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
            {
                return;
            }

            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private sealed class MeshTarget
        {
            public Renderer Renderer;
            public MeshFilter MeshFilter;
            public SkinnedMeshRenderer SkinnedRenderer;
            public Mesh SourceMesh;
            public Texture2D SourceTexture;
            public bool IsPsxShader;
            public string PrefabPath;
        }
    }
}
