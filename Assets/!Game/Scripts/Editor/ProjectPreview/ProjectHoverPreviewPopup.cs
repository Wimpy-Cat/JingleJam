using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using CoopGame.Editor.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace CoopGame.Editor.ProjectPreview
{
    internal sealed class ProjectHoverPreviewPopup : EditorWindow
    {
        private enum PreviewKind
        {
            None,
            Model,
            VfxPrefab,
            Prefab,
            Material,
            Mesh,
            Texture,
            Audio
        }

        private enum MaterialPrimitiveShape
        {
            Sphere,
            Cube,
            Cylinder,
            Quad
        }

        private struct MaterialPropertyEntry
        {
            public string Name;
            public string DisplayName;
            public ShaderPropertyType Type;
            public bool IsHdr;
            public Vector2 RangeLimits;
        }

        private struct PrefabComponentEntry
        {
            public string TypeName;
            public Texture Icon;
            public int Count;
            public bool OnRoot;
        }

        private const float PreviewViewportHeight = 192f;
        private const float HeaderHeight = 26f;
        private const float FooterHeight = 26f;

        private static readonly int[] TextureMaxSizes = { 128, 256, 512, 1024, 2048, 4096 };
        private static readonly string[] TextureMaxSizeLabels = { "128", "256", "512", "1024", "2048", "4096" };

        private static ProjectHoverPreviewPopup _instance;
        private static readonly Dictionary<MaterialPrimitiveShape, Mesh> CachedPrimitives = new Dictionary<MaterialPrimitiveShape, Mesh>();
        private static readonly Dictionary<string, float> SavedYawByGuid = new Dictionary<string, float>(32);
        private static Material _fallbackMeshMaterial;
        private static MethodInfo _playAudioClipMethod;
        private static MethodInfo _stopAllAudioClipsMethod;
        private static bool _audioReflectionInitialized;

        private PreviewRenderUtility _previewUtility;
        private GameObject _previewInstance;
        private UnityEngine.Object _targetAsset;
        private string _assetGuid = string.Empty;
        private string _assetPath = string.Empty;
        private string _assetName = string.Empty;
        private PreviewKind _kind = PreviewKind.None;

        private bool _isPinned;
        private bool _autoRotate = true;
        private bool _wireframe;
        private bool _isDraggingOrbit;
        private bool _isDraggingWindow;
        private Vector2 _windowDragOffset;
        private Rect _lastAnchorScreenRect;

        private float _yaw = 25f;
        private float _pitch = 16f;
        private float _distance = 3f;
        private float _defaultDistance = 3f;
        private Vector3 _boundsCenter;
        private double _lastTickTime;
        private bool _updateSubscribed;

        // Animation state
        private readonly List<AnimationClip> _animationClips = new List<AnimationClip>(8);
        private int _selectedClipIndex;
        private bool _isPlayingAnimation = true;
        private float _animationTime;
        private float _playbackSpeed = 1f;

        // VFX state
        private readonly List<ParticleSystem> _rootParticleSystems = new List<ParticleSystem>(4);
        private readonly List<ParticleSystem> _allParticleSystems = new List<ParticleSystem>(8);
        private bool _isPlayingVfx = true;
        private int _liveParticleCount;

        // Prefab components list
        private readonly List<PrefabComponentEntry> _prefabComponents = new List<PrefabComponentEntry>(16);
        private bool _componentsExpanded;
        private Vector2 _componentsScroll;

        // Material state
        private Material _targetMaterial;
        private MaterialPrimitiveShape _materialShape = MaterialPrimitiveShape.Sphere;
        private readonly List<MaterialPropertyEntry> _materialProperties = new List<MaterialPropertyEntry>(16);
        private Vector2 _detailsScroll;

        // Mesh / Texture / Audio / Model importer quick-edit state
        private Mesh _targetMesh;
        private Texture _targetTexture;
        private bool _showTextureAlpha;
        private AudioClip _targetAudioClip;
        private bool _isPlayingAudio;
        private bool _loopAudioPreview;
        private double _audioPlayStartTime;

        private TextureImporter _textureImporter;
        private TextureImporterType _texType;
        private int _texMaxSize;
        private bool _texMipMaps;
        private bool _texReadWrite;
        private FilterMode _texFilterMode;
        private bool _texImporterDirty;

        private AudioImporter _audioImporter;
        private bool _audForceToMono;
        private AudioClipLoadType _audLoadType;
        private float _audQuality;
        private bool _audImporterDirty;

        private ModelImporter _modelImporter;
        private bool _modelSettingsExpanded;
        private float _mdlGlobalScale = 1f;
        private bool _mdlReadWrite;
        private bool _mdlAddColliders;
        private bool _mdlImporterDirty;

        // Cached stats
        private int _vertexCount;
        private int _triangleCount;
        private int _rendererCount;
        private int _materialCount;
        private int _totalComponentCount;
        private string _statsSummary = string.Empty;
        private string _subStatsSummary = string.Empty;
        private readonly StringBuilder _stringBuilder = new StringBuilder(128);

        // Cached styles
        private GUIStyle _headerTitleStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _miniButtonStyle;
        private GUIStyle _metaLabelStyle;
        private GUIStyle _propNameStyle;
        private bool _stylesReady;

        public static bool IsVisible
        {
            get
            {
                return _instance != null;
            }
        }

        public static bool IsPinned
        {
            get
            {
                return _instance != null && _instance._isPinned;
            }
        }

        public static bool IsPopupWindow(EditorWindow window)
        {
            return _instance != null && window == _instance;
        }

        private void OnEnable()
        {
            wantsMouseMove = true;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        }

        private void OnDisable()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            SaveCurrentYaw();
            SetTickActive(false);
            StopAudioPreview();
            CleanupPreviewResources();
        }

        private void OnDestroy()
        {
            SaveCurrentYaw();
            SetTickActive(false);
            StopAudioPreview();
            CleanupPreviewResources();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            Rect fullRect = new Rect(0f, 0f, position.width, position.height);
            EditorGUI.DrawRect(fullRect, EditorGUIUtility.isProSkin ? new Color(0.15f, 0.15f, 0.16f, 1f) : new Color(0.84f, 0.84f, 0.86f, 1f));
            DrawBorder(fullRect, _isPinned ? new Color(0.32f, 0.65f, 1f, 0.9f) : new Color(0.08f, 0.08f, 0.09f, 1f));

            DrawHeader();
            DrawPreviewViewport();
            DrawControlsAndDetails();
            DrawFooter();

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                _isPinned = false;
                HideNow();
                Event.current.Use();
            }
        }

        public static void ShowForAsset(string guid, string assetPath, Rect anchorScreenRect)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            if (_instance == null)
            {
                _instance = CreateInstance<ProjectHoverPreviewPopup>();
                _instance.hideFlags = HideFlags.DontSave;
                _instance.ShowPopup();
            }

            _instance._lastAnchorScreenRect = anchorScreenRect;

            if (!string.Equals(_instance._assetGuid, guid, StringComparison.Ordinal))
            {
                _instance.LoadAsset(guid, assetPath);
            }

            if (_instance._kind == PreviewKind.None)
            {
                HideNow();
                return;
            }

            if (!_instance._isPinned)
            {
                _instance.PositionNearAnchor(anchorScreenRect);
            }

            _instance.Repaint();
        }

        public static void HideNow()
        {
            if (_instance == null)
            {
                return;
            }

            ProjectHoverPreviewPopup popup = _instance;
            _instance = null;
            popup.SaveCurrentYaw();
            popup.SetTickActive(false);
            popup.StopAudioPreview();
            popup.CleanupPreviewResources();
            popup.Close();
        }

        public static bool IsPointerInsideOrBridging()
        {
            if (_instance == null)
            {
                return false;
            }

            if (EditorWindow.mouseOverWindow == _instance || EditorWindow.focusedWindow == _instance)
            {
                return true;
            }

            if (IsAuxiliaryPickerWindow(EditorWindow.focusedWindow) || IsAuxiliaryPickerWindow(EditorWindow.mouseOverWindow))
            {
                return true;
            }

            if (GUIUtility.hotControl != 0 || EditorGUIUtility.editingTextField)
            {
                return true;
            }

            return _instance._isDraggingOrbit || _instance._isDraggingWindow;
        }

        private static bool IsAuxiliaryPickerWindow(EditorWindow window)
        {
            if (window == null)
            {
                return false;
            }

            string typeName = window.GetType().Name;
            return typeName.IndexOf("ObjectSelector", StringComparison.OrdinalIgnoreCase) >= 0
                || typeName.IndexOf("ColorPicker", StringComparison.OrdinalIgnoreCase) >= 0
                || typeName.IndexOf("Popup", StringComparison.OrdinalIgnoreCase) >= 0
                || typeName.IndexOf("Dropdown", StringComparison.OrdinalIgnoreCase) >= 0
                || typeName.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void OnBeforeAssemblyReload()
        {
            HideNow();
            foreach (KeyValuePair<MaterialPrimitiveShape, Mesh> pair in CachedPrimitives)
            {
                if (pair.Value != null)
                {
                    DestroyImmediate(pair.Value);
                }
            }

            CachedPrimitives.Clear();

            if (_fallbackMeshMaterial != null)
            {
                DestroyImmediate(_fallbackMeshMaterial);
                _fallbackMeshMaterial = null;
            }
        }

        private void SaveCurrentYaw()
        {
            if (string.IsNullOrEmpty(_assetGuid) || !Is3DPreviewKind())
            {
                return;
            }

            if (SavedYawByGuid.Count > 64)
            {
                SavedYawByGuid.Clear();
            }

            SavedYawByGuid[_assetGuid] = _yaw;
        }

        private void LoadAsset(string guid, string assetPath)
        {
            SaveCurrentYaw();
            StopAudioPreview();
            CleanupPreviewInstance();

            _assetGuid = guid;
            _assetPath = assetPath;
            _assetName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            _kind = PreviewKind.None;
            _targetAsset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            _targetMaterial = null;
            _targetMesh = null;
            _targetTexture = null;
            _targetAudioClip = null;
            _textureImporter = null;
            _audioImporter = null;
            _modelImporter = null;
            _texImporterDirty = false;
            _audImporterDirty = false;
            _mdlImporterDirty = false;
            _animationClips.Clear();
            _rootParticleSystems.Clear();
            _allParticleSystems.Clear();
            _materialProperties.Clear();
            _prefabComponents.Clear();
            _selectedClipIndex = 0;
            _animationTime = 0f;
            _playbackSpeed = 1f;
            _wireframe = false;
            _showTextureAlpha = false;
            _vertexCount = 0;
            _triangleCount = 0;
            _rendererCount = 0;
            _materialCount = 0;
            _totalComponentCount = 0;
            _liveParticleCount = 0;
            _statsSummary = string.Empty;
            _subStatsSummary = string.Empty;
            _detailsScroll = Vector2.zero;
            _componentsScroll = Vector2.zero;
            _yaw = SavedYawByGuid.TryGetValue(guid, out float savedYaw) ? savedYaw : 25f;
            _pitch = 16f;
            _autoRotate = true;

            if (_targetAsset == null)
            {
                SetTickActive(false);
                return;
            }

            if (_targetAsset is Material material)
            {
                SetupMaterialPreview(material);
            }
            else if (_targetAsset is Texture texture)
            {
                SetupTexturePreview(texture, assetPath);
            }
            else if (_targetAsset is AudioClip audioClip)
            {
                SetupAudioPreview(audioClip, assetPath);
            }
            else if (_targetAsset is Mesh mesh)
            {
                SetupMeshPreview(mesh);
            }
            else if (_targetAsset is GameObject prefabOrModel)
            {
                SetupGameObjectPreview(prefabOrModel, assetPath);
            }

            _lastTickTime = EditorApplication.timeSinceStartup;
            UpdateTickSubscription();
        }

        private void SetupMaterialPreview(Material material)
        {
            _kind = PreviewKind.Material;
            _targetMaterial = material;
            _boundsCenter = Vector3.zero;
            _defaultDistance = 2.6f;
            _distance = _defaultDistance;

            Shader shader = material.shader;
            if (shader != null)
            {
                int propertyCount = shader.GetPropertyCount();
                for (int index = 0; index < propertyCount; index++)
                {
                    ShaderPropertyFlags flags = shader.GetPropertyFlags(index);
                    if ((flags & ShaderPropertyFlags.HideInInspector) != 0)
                    {
                        continue;
                    }

                    ShaderPropertyType propertyType = shader.GetPropertyType(index);
                    if (propertyType != ShaderPropertyType.Color
                        && propertyType != ShaderPropertyType.Float
                        && propertyType != ShaderPropertyType.Range
                        && propertyType != ShaderPropertyType.Texture
                        && propertyType != ShaderPropertyType.Vector)
                    {
                        continue;
                    }

                    string propertyName = shader.GetPropertyName(index);
                    string displayName = shader.GetPropertyDescription(index);
                    if (string.IsNullOrEmpty(displayName))
                    {
                        displayName = propertyName;
                    }

                    MaterialPropertyEntry entry = new MaterialPropertyEntry
                    {
                        Name = propertyName,
                        DisplayName = displayName,
                        Type = propertyType,
                        IsHdr = (flags & ShaderPropertyFlags.HDR) != 0,
                        RangeLimits = propertyType == ShaderPropertyType.Range ? shader.GetPropertyRangeLimits(index) : Vector2.zero
                    };

                    _materialProperties.Add(entry);
                    if (_materialProperties.Count >= 16)
                    {
                        break;
                    }
                }

                _statsSummary = $"Shader: {shader.name}";
            }
            else
            {
                _statsSummary = "Shader: Missing";
            }

            _subStatsSummary = $"Queue: {material.renderQueue}  |  GPU Instancing: {(material.enableInstancing ? "On" : "Off")}";
        }

        private void SetupTexturePreview(Texture texture, string assetPath)
        {
            _kind = PreviewKind.Texture;
            _targetTexture = texture;
            long memoryBytes = Profiler.GetRuntimeMemorySizeLong(texture);
            string formatLabel = texture is Texture2D texture2D ? texture2D.format.ToString() : texture.graphicsFormat.ToString();
            _statsSummary = $"{texture.width} x {texture.height}  |  {formatLabel}";
            _subStatsSummary = $"Mips: {texture.mipmapCount}  |  R/W: {(texture.isReadable ? "Yes" : "No")}  |  {FormatBytes(memoryBytes)}";

            _textureImporter = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (_textureImporter != null)
            {
                _texType = _textureImporter.textureType;
                _texMaxSize = _textureImporter.maxTextureSize;
                _texMipMaps = _textureImporter.mipmapEnabled;
                _texReadWrite = _textureImporter.isReadable;
                _texFilterMode = _textureImporter.filterMode;
                _texImporterDirty = false;
            }
        }

        private void SetupAudioPreview(AudioClip audioClip, string assetPath)
        {
            _kind = PreviewKind.Audio;
            _targetAudioClip = audioClip;
            long memoryBytes = Profiler.GetRuntimeMemorySizeLong(audioClip);
            _statsSummary = $"{audioClip.length:F2}s  |  {audioClip.frequency} Hz  |  {audioClip.channels} ch";
            _subStatsSummary = $"Load: {audioClip.loadType}  |  {FormatBytes(memoryBytes)}";

            _audioImporter = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (_audioImporter != null)
            {
                _audForceToMono = _audioImporter.forceToMono;
                AudioImporterSampleSettings sampleSettings = _audioImporter.defaultSampleSettings;
                _audLoadType = sampleSettings.loadType;
                _audQuality = sampleSettings.quality;
                _audImporterDirty = false;
            }

            if (ProjectHoverPreviewSettings.AutoPlayAudio)
            {
                PlayAudioPreview(audioClip);
            }
        }

        private void SetupMeshPreview(Mesh mesh)
        {
            _kind = PreviewKind.Mesh;
            _targetMesh = mesh;
            _vertexCount = mesh.vertexCount;
            _triangleCount = mesh.triangles != null ? mesh.triangles.Length / 3 : 0;
            Bounds bounds = mesh.bounds;
            _boundsCenter = bounds.center;
            float radius = Mathf.Max(bounds.extents.magnitude, 0.25f);
            _defaultDistance = radius * 2.8f;
            _distance = _defaultDistance;
            _statsSummary = $"Verts: {_vertexCount:N0}  |  Tris: {_triangleCount:N0}  |  Submeshes: {mesh.subMeshCount}";
            _subStatsSummary = $"Bounds: {bounds.size.x:F2} x {bounds.size.y:F2} x {bounds.size.z:F2}";
        }

        private void SetupGameObjectPreview(GameObject sourceObject, string assetPath)
        {
            EnsurePreviewUtility();

            _previewInstance = Instantiate(sourceObject);
            _previewInstance.hideFlags = HideFlags.HideAndDontSave;
            _previewInstance.transform.position = Vector3.zero;
            _previewInstance.transform.rotation = Quaternion.identity;
            _previewUtility.AddSingleGO(_previewInstance);

            DisablePreviewPhysicsAndAudio(_previewInstance);
            CollectPrefabComponents(_previewInstance);

            // Collect particle systems
            ParticleSystem[] particleSystems = _previewInstance.GetComponentsInChildren<ParticleSystem>(true);
            for (int index = 0; index < particleSystems.Length; index++)
            {
                ParticleSystem particleSystem = particleSystems[index];
                _allParticleSystems.Add(particleSystem);
                if (particleSystem.transform.parent == null || particleSystem.transform.parent.GetComponentInParent<ParticleSystem>() == null)
                {
                    _rootParticleSystems.Add(particleSystem);
                }
            }

            _modelImporter = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            bool isModelAsset = _modelImporter != null;

            if (isModelAsset)
            {
                _mdlGlobalScale = _modelImporter.globalScale;
                _mdlReadWrite = _modelImporter.isReadable;
                _mdlAddColliders = _modelImporter.addCollider;
                _mdlImporterDirty = false;

                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                for (int index = 0; index < subAssets.Length; index++)
                {
                    if (subAssets[index] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                    {
                        _animationClips.Add(clip);
                    }
                }
            }
            else
            {
                Animator animator = _previewInstance.GetComponentInChildren<Animator>(true);
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    AnimationClip[] controllerClips = animator.runtimeAnimatorController.animationClips;
                    for (int index = 0; index < controllerClips.Length; index++)
                    {
                        if (controllerClips[index] != null && !_animationClips.Contains(controllerClips[index]))
                        {
                            _animationClips.Add(controllerClips[index]);
                        }
                    }
                }

                Animation legacyAnimation = _previewInstance.GetComponentInChildren<Animation>(true);
                if (legacyAnimation != null)
                {
                    foreach (AnimationState state in legacyAnimation)
                    {
                        if (state.clip != null && !_animationClips.Contains(state.clip))
                        {
                            _animationClips.Add(state.clip);
                        }
                    }
                }
            }

            // Compute mesh / renderer stats & bounds
            Renderer[] renderers = _previewInstance.GetComponentsInChildren<Renderer>(true);
            _rendererCount = renderers.Length;
            HashSet<Material> uniqueMaterials = new HashSet<Material>();
            Bounds combinedBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;

            for (int index = 0; index < renderers.Length; index++)
            {
                Renderer renderer = renderers[index];
                Material[] sharedMaterials = renderer.sharedMaterials;
                for (int materialIndex = 0; materialIndex < sharedMaterials.Length; materialIndex++)
                {
                    if (sharedMaterials[materialIndex] != null)
                    {
                        uniqueMaterials.Add(sharedMaterials[materialIndex]);
                    }
                }

                Mesh mesh = null;
                if (renderer is SkinnedMeshRenderer skinnedRenderer)
                {
                    mesh = skinnedRenderer.sharedMesh;
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter meshFilter))
                {
                    mesh = meshFilter.sharedMesh;
                }

                if (mesh != null)
                {
                    _vertexCount += mesh.vertexCount;
                    _triangleCount += mesh.triangles != null ? mesh.triangles.Length / 3 : 0;
                }

                if (!(renderer is ParticleSystemRenderer))
                {
                    if (!hasBounds)
                    {
                        combinedBounds = renderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combinedBounds.Encapsulate(renderer.bounds);
                    }
                }
            }

            _materialCount = uniqueMaterials.Count;

            if (_allParticleSystems.Count > 0)
            {
                _kind = PreviewKind.VfxPrefab;
                _isPlayingVfx = ProjectHoverPreviewSettings.AutoPlayVfx;
                RestartVfxSimulation(0.35f);
            }
            else if (isModelAsset)
            {
                _kind = PreviewKind.Model;
                _isPlayingAnimation = ProjectHoverPreviewSettings.AutoPlayAnimations && _animationClips.Count > 0;
            }
            else
            {
                _kind = PreviewKind.Prefab;
                _isPlayingAnimation = ProjectHoverPreviewSettings.AutoPlayAnimations && _animationClips.Count > 0;
            }

            if (hasBounds && combinedBounds.size.sqrMagnitude > 0.0001f)
            {
                _boundsCenter = combinedBounds.center;
                float radius = Mathf.Max(combinedBounds.extents.magnitude, 0.2f);
                _defaultDistance = radius * 2.7f;
            }
            else
            {
                _boundsCenter = Vector3.zero;
                _defaultDistance = _kind == PreviewKind.VfxPrefab ? 5.5f : 3f;
            }

            _distance = _defaultDistance;

            if (_animationClips.Count > 0)
            {
                SampleCurrentAnimationClip();
            }

            if (_kind == PreviewKind.VfxPrefab)
            {
                _statsSummary = $"VFX Systems: {_allParticleSystems.Count}  |  Materials: {_materialCount}";
                _subStatsSummary = _triangleCount > 0
                    ? $"Mesh Tris: {_triangleCount:N0}  |  Renderers: {_rendererCount}"
                    : $"Renderers: {_rendererCount}";
            }
            else
            {
                _statsSummary = $"Verts: {_vertexCount:N0}  |  Tris: {_triangleCount:N0}  |  Mats: {_materialCount}";
                _subStatsSummary = _animationClips.Count > 0
                    ? $"Renderers: {_rendererCount}  |  Clips: {_animationClips.Count}"
                    : $"Renderers: {_rendererCount}";
            }
        }

        private void CollectPrefabComponents(GameObject root)
        {
            _prefabComponents.Clear();
            _totalComponentCount = 0;

            Component[] allComponents = root.GetComponentsInChildren<Component>(true);
            Dictionary<Type, int> entryIndexByType = new Dictionary<Type, int>(16);

            for (int index = 0; index < allComponents.Length; index++)
            {
                Component component = allComponents[index];
                if (component == null || component is Transform)
                {
                    continue;
                }

                _totalComponentCount++;
                Type componentType = component.GetType();
                bool isOnRoot = component.gameObject == root;

                if (entryIndexByType.TryGetValue(componentType, out int existingIndex))
                {
                    PrefabComponentEntry existing = _prefabComponents[existingIndex];
                    existing.Count++;
                    existing.OnRoot = existing.OnRoot || isOnRoot;
                    _prefabComponents[existingIndex] = existing;
                }
                else
                {
                    entryIndexByType[componentType] = _prefabComponents.Count;
                    GUIContent typeContent = EditorGUIUtility.ObjectContent(null, componentType);
                    _prefabComponents.Add(new PrefabComponentEntry
                    {
                        TypeName = componentType.Name,
                        Icon = typeContent != null ? typeContent.image : null,
                        Count = 1,
                        OnRoot = isOnRoot
                    });
                }
            }
        }

        private void DisablePreviewPhysicsAndAudio(GameObject root)
        {
            AudioSource[] audioSources = root.GetComponentsInChildren<AudioSource>(true);
            for (int index = 0; index < audioSources.Length; index++)
            {
                audioSources[index].enabled = false;
            }

            Rigidbody[] rigidbodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (int index = 0; index < rigidbodies.Length; index++)
            {
                rigidbodies[index].isKinematic = true;
            }
        }

        private void DrawHeader()
        {
            Rect headerRect = new Rect(1f, 1f, position.width - 2f, HeaderHeight);
            EditorGUI.DrawRect(headerRect, EditorGUIUtility.isProSkin ? new Color(0.19f, 0.19f, 0.21f, 1f) : new Color(0.76f, 0.76f, 0.78f, 1f));

            HandleHeaderDrag(headerRect);

            Texture icon = AssetDatabase.GetCachedIcon(_assetPath);
            float cursorX = 6f;
            if (icon != null)
            {
                GUI.DrawTexture(new Rect(cursorX, 5f, 16f, 16f), icon, ScaleMode.ScaleToFit);
                cursorX += 20f;
            }

            float rightButtonsWidth = 88f;
            Rect titleRect = new Rect(cursorX, 4f, Mathf.Max(60f, position.width - cursorX - rightButtonsWidth), 18f);
            GUI.Label(titleRect, _assetName, _headerTitleStyle);

            float buttonX = position.width - 24f;
            if (GUI.Button(new Rect(buttonX, 4f, 18f, 18f), new GUIContent("×", "Close (Esc)"), _miniButtonStyle))
            {
                _isPinned = false;
                HideNow();
                GUIUtility.ExitGUI();
            }

            buttonX -= 22f;
            Color previousColor = GUI.backgroundColor;
            if (_isPinned)
            {
                GUI.backgroundColor = new Color(0.35f, 0.72f, 1f, 1f);
            }

            if (GUI.Button(new Rect(buttonX, 4f, 20f, 18f), new GUIContent("P", _isPinned ? "Unpin popup" : "Pin popup (drag header to move)"), _miniButtonStyle))
            {
                _isPinned = !_isPinned;
            }

            GUI.backgroundColor = previousColor;

            if (Is3DPreviewKind())
            {
                buttonX -= 22f;
                if (_autoRotate)
                {
                    GUI.backgroundColor = new Color(0.45f, 0.85f, 0.55f, 1f);
                }

                if (GUI.Button(new Rect(buttonX, 4f, 20f, 18f), new GUIContent("↻", "Toggle auto-rotation"), _miniButtonStyle))
                {
                    _autoRotate = !_autoRotate;
                    UpdateTickSubscription();
                }

                GUI.backgroundColor = previousColor;
            }
        }

        private void HandleHeaderDrag(Rect headerRect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 && headerRect.Contains(currentEvent.mousePosition))
            {
                if (currentEvent.mousePosition.x < position.width - 90f)
                {
                    _isPinned = true;
                    _isDraggingWindow = true;
                    _windowDragOffset = GUIUtility.GUIToScreenPoint(currentEvent.mousePosition) - position.position;
                    currentEvent.Use();
                }
            }
            else if (_isDraggingWindow && currentEvent.type == EventType.MouseDrag)
            {
                Vector2 screenMouse = GUIUtility.GUIToScreenPoint(currentEvent.mousePosition);
                Rect updated = position;
                updated.position = screenMouse - _windowDragOffset;
                position = updated;
                currentEvent.Use();
            }
            else if (_isDraggingWindow && (currentEvent.type == EventType.MouseUp || currentEvent.rawType == EventType.MouseUp))
            {
                _isDraggingWindow = false;
                currentEvent.Use();
            }
        }

        private void DrawPreviewViewport()
        {
            Rect viewportRect = new Rect(6f, HeaderHeight + 6f, position.width - 12f, PreviewViewportHeight);
            EditorGUI.DrawRect(viewportRect, new Color(0.10f, 0.10f, 0.11f, 1f));

            if (Is3DPreviewKind())
            {
                HandleOrbitInput(viewportRect);
                if (Event.current.type == EventType.Repaint)
                {
                    Render3DPreview(viewportRect);
                }

                DrawViewportOverlayBadges(viewportRect);
            }
            else if (_kind == PreviewKind.Texture && _targetTexture != null)
            {
                DrawTextureViewport(viewportRect);
            }
            else if (_kind == PreviewKind.Audio && _targetAudioClip != null)
            {
                DrawAudioViewport(viewportRect);
            }
        }

        private void Render3DPreview(Rect viewportRect)
        {
            EnsurePreviewUtility();

            _previewUtility.BeginPreview(viewportRect, GUIStyle.none);

            Camera camera = _previewUtility.camera;
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = new Color(0.11f, 0.12f, 0.14f, 1f);
            camera.fieldOfView = 32f;
            camera.nearClipPlane = Mathf.Max(0.01f, _distance * 0.01f);
            camera.farClipPlane = Mathf.Max(100f, _distance * 20f);

            Quaternion orbitRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 cameraPosition = _boundsCenter + orbitRotation * (Vector3.back * _distance);
            camera.transform.position = cameraPosition;
            camera.transform.LookAt(_boundsCenter, Vector3.up);

            _previewUtility.lights[0].intensity = 1.25f;
            _previewUtility.lights[0].transform.rotation = Quaternion.Euler(35f, _yaw + 30f, 0f);
            _previewUtility.lights[1].intensity = 0.65f;
            _previewUtility.lights[1].transform.rotation = Quaternion.Euler(330f, _yaw - 135f, 0f);
            _previewUtility.ambientColor = new Color(0.28f, 0.29f, 0.32f, 1f);

            if (_kind == PreviewKind.Material && _targetMaterial != null)
            {
                Mesh primitiveMesh = GetOrCreatePrimitiveMesh(_materialShape);
                if (primitiveMesh != null)
                {
                    _previewUtility.DrawMesh(primitiveMesh, Matrix4x4.identity, _targetMaterial, 0);
                }
            }
            else if (_kind == PreviewKind.Mesh && _targetMesh != null)
            {
                Material meshMaterial = GetFallbackMeshMaterial();
                if (meshMaterial != null)
                {
                    int subMeshCount = Mathf.Max(1, _targetMesh.subMeshCount);
                    for (int subMeshIndex = 0; subMeshIndex < subMeshCount; subMeshIndex++)
                    {
                        _previewUtility.DrawMesh(_targetMesh, Matrix4x4.identity, meshMaterial, subMeshIndex);
                    }
                }
            }

            bool previousWireframe = GL.wireframe;
            if (_wireframe)
            {
                GL.wireframe = true;
            }

            camera.Render();
            GL.wireframe = previousWireframe;

            Texture renderedTexture = _previewUtility.EndPreview();
            GUI.DrawTexture(viewportRect, renderedTexture, ScaleMode.StretchToFill, false);
        }

        private void DrawViewportOverlayBadges(Rect viewportRect)
        {
            string kindLabel = _kind switch
            {
                PreviewKind.Model => "MODEL",
                PreviewKind.VfxPrefab => "VFX",
                PreviewKind.Prefab => "PREFAB",
                PreviewKind.Material => "MATERIAL",
                PreviewKind.Mesh => "MESH",
                _ => string.Empty
            };

            if (!string.IsNullOrEmpty(kindLabel))
            {
                Rect badgeRect = new Rect(viewportRect.x + 6f, viewportRect.y + 6f, 64f, 16f);
                EditorGUI.DrawRect(badgeRect, new Color(0f, 0f, 0f, 0.55f));
                GUI.Label(badgeRect, kindLabel, _badgeStyle);
            }

            Rect wireRect = new Rect(viewportRect.xMax - 46f, viewportRect.y + 6f, 40f, 18f);
            Color previousColor = GUI.backgroundColor;
            if (_wireframe)
            {
                GUI.backgroundColor = new Color(0.4f, 0.75f, 1f, 1f);
            }

            if (GUI.Button(wireRect, new GUIContent("Wire", "Toggle Wireframe"), _miniButtonStyle))
            {
                _wireframe = !_wireframe;
                Repaint();
            }

            GUI.backgroundColor = previousColor;

            if (_kind == PreviewKind.VfxPrefab)
            {
                Rect countRect = new Rect(viewportRect.x + 6f, viewportRect.yMax - 20f, 110f, 16f);
                EditorGUI.DrawRect(countRect, new Color(0f, 0f, 0f, 0.55f));
                _stringBuilder.Clear();
                _stringBuilder.Append("Particles: ").Append(_liveParticleCount);
                GUI.Label(countRect, _stringBuilder.ToString(), _badgeStyle);
            }
        }

        private void DrawTextureViewport(Rect viewportRect)
        {
            float aspect = _targetTexture.height > 0 ? (float)_targetTexture.width / _targetTexture.height : 1f;
            float drawWidth = viewportRect.width - 12f;
            float drawHeight = drawWidth / Mathf.Max(0.01f, aspect);
            if (drawHeight > viewportRect.height - 12f)
            {
                drawHeight = viewportRect.height - 12f;
                drawWidth = drawHeight * aspect;
            }

            Rect imageRect = new Rect(
                viewportRect.x + (viewportRect.width - drawWidth) * 0.5f,
                viewportRect.y + (viewportRect.height - drawHeight) * 0.5f,
                drawWidth,
                drawHeight);

            if (_showTextureAlpha)
            {
                EditorGUI.DrawTextureAlpha(imageRect, _targetTexture, ScaleMode.ScaleToFit);
            }
            else
            {
                EditorGUI.DrawTextureTransparent(imageRect, _targetTexture, ScaleMode.ScaleToFit);
            }

            Rect alphaButtonRect = new Rect(viewportRect.xMax - 54f, viewportRect.y + 6f, 48f, 18f);
            if (GUI.Button(alphaButtonRect, _showTextureAlpha ? "RGB" : "Alpha", _miniButtonStyle))
            {
                _showTextureAlpha = !_showTextureAlpha;
            }
        }

        private void DrawAudioViewport(Rect viewportRect)
        {
            Texture2D previewTexture = AssetPreview.GetAssetPreview(_targetAudioClip);
            Rect waveRect = new Rect(viewportRect.x + 6f, viewportRect.y + 18f, viewportRect.width - 12f, viewportRect.height - 68f);
            if (previewTexture != null)
            {
                GUI.DrawTexture(waveRect, previewTexture, ScaleMode.ScaleToFit);
            }
            else
            {
                GUI.Label(waveRect, "AudioClip Preview", _badgeStyle);
            }

            float clipLength = Mathf.Max(0.001f, _targetAudioClip.length);
            float elapsed = _isPlayingAudio ? Mathf.Clamp((float)(EditorApplication.timeSinceStartup - _audioPlayStartTime), 0f, clipLength) : 0f;
            float progress = Mathf.Clamp01(elapsed / clipLength);

            Rect progressBgRect = new Rect(viewportRect.x + 12f, viewportRect.yMax - 44f, viewportRect.width - 24f, 6f);
            EditorGUI.DrawRect(progressBgRect, new Color(0.20f, 0.21f, 0.24f, 1f));
            if (progress > 0f)
            {
                Rect progressFillRect = new Rect(progressBgRect.x, progressBgRect.y, progressBgRect.width * progress, progressBgRect.height);
                EditorGUI.DrawRect(progressFillRect, new Color(0.32f, 0.72f, 1f, 1f));
            }

            Rect playRect = new Rect(viewportRect.x + (viewportRect.width - 156f) * 0.5f, viewportRect.yMax - 32f, 108f, 24f);
            if (GUI.Button(playRect, _isPlayingAudio ? $"■ Stop ({elapsed:F1}s)" : "▶ Play"))
            {
                if (_isPlayingAudio)
                {
                    StopAudioPreview();
                }
                else
                {
                    PlayAudioPreview(_targetAudioClip);
                }
            }

            Rect loopRect = new Rect(playRect.xMax + 6f, playRect.y, 44f, 24f);
            Color prevColor = GUI.backgroundColor;
            if (_loopAudioPreview)
            {
                GUI.backgroundColor = new Color(0.35f, 0.72f, 1f, 1f);
            }

            if (GUI.Button(loopRect, "Loop", _miniButtonStyle))
            {
                _loopAudioPreview = !_loopAudioPreview;
                if (_isPlayingAudio)
                {
                    PlayAudioPreview(_targetAudioClip);
                }
            }

            GUI.backgroundColor = prevColor;
        }

        private void DrawControlsAndDetails()
        {
            float topY = HeaderHeight + PreviewViewportHeight + 12f;
            float contentHeight = position.height - topY - FooterHeight - 4f;
            Rect areaRect = new Rect(6f, topY, position.width - 12f, Mathf.Max(20f, contentHeight));

            GUILayout.BeginArea(areaRect);

            if (_animationClips.Count > 0)
            {
                DrawAnimationControls();
            }

            if (_kind == PreviewKind.VfxPrefab)
            {
                DrawVfxControls();
            }

            if (_kind == PreviewKind.Material && _targetMaterial != null)
            {
                DrawMaterialShapeControls();
            }

            if (ProjectHoverPreviewSettings.ShowParameters)
            {
                if (!string.IsNullOrEmpty(_statsSummary))
                {
                    GUILayout.Label(_statsSummary, _metaLabelStyle);
                }

                if (!string.IsNullOrEmpty(_subStatsSummary))
                {
                    GUILayout.Label(_subStatsSummary, _metaLabelStyle);
                }

                if (_kind == PreviewKind.Material && _targetMaterial != null)
                {
                    DrawEditableMaterialProperties();
                }
                else if (_kind == PreviewKind.Texture && _textureImporter != null)
                {
                    DrawTextureQuickEdit();
                }
                else if (_kind == PreviewKind.Audio && _audioImporter != null)
                {
                    DrawAudioQuickEdit();
                }
                else if (_kind == PreviewKind.Model && _modelImporter != null)
                {
                    DrawModelQuickEdit();
                }

                if ((_kind == PreviewKind.Prefab || _kind == PreviewKind.VfxPrefab) && _prefabComponents.Count > 0)
                {
                    DrawPrefabComponentsFoldout();
                }
            }

            GUILayout.EndArea();
        }

        private void DrawAnimationControls()
        {
            AnimationClip currentClip = _animationClips[_selectedClipIndex];

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", _miniButtonStyle, GUILayout.Width(20f)))
            {
                SelectAnimationClip((_selectedClipIndex - 1 + _animationClips.Count) % _animationClips.Count);
            }

            string clipLabel = $"{currentClip.name} ({_selectedClipIndex + 1}/{_animationClips.Count})";
            if (GUILayout.Button(clipLabel, _miniButtonStyle))
            {
                ShowAnimationClipMenu();
            }

            if (GUILayout.Button(">", _miniButtonStyle, GUILayout.Width(20f)))
            {
                SelectAnimationClip((_selectedClipIndex + 1) % _animationClips.Count);
            }

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_isPlayingAnimation ? "⏸" : "▶", _miniButtonStyle, GUILayout.Width(24f)))
            {
                _isPlayingAnimation = !_isPlayingAnimation;
                UpdateTickSubscription();
            }

            float clipLength = Mathf.Max(0.001f, currentClip.length);
            EditorGUI.BeginChangeCheck();
            float scrubbedTime = GUILayout.HorizontalSlider(_animationTime, 0f, clipLength);
            if (EditorGUI.EndChangeCheck())
            {
                _animationTime = scrubbedTime;
                SampleCurrentAnimationClip();
            }

            GUILayout.Label($"{_animationTime:F2}s", _metaLabelStyle, GUILayout.Width(38f));

            if (GUILayout.Button($"{_playbackSpeed:0.#}x", _miniButtonStyle, GUILayout.Width(34f)))
            {
                CyclePlaybackSpeed();
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(2f);
        }

        private void DrawVfxControls()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_isPlayingVfx ? "⏸ Pause" : "▶ Play", _miniButtonStyle, GUILayout.Width(64f)))
            {
                _isPlayingVfx = !_isPlayingVfx;
                UpdateTickSubscription();
            }

            if (GUILayout.Button("↺ Restart", _miniButtonStyle, GUILayout.Width(68f)))
            {
                RestartVfxSimulation(0.05f);
                Repaint();
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label("Speed:", _metaLabelStyle, GUILayout.Width(40f));
            if (GUILayout.Button($"{_playbackSpeed:0.#}x", _miniButtonStyle, GUILayout.Width(38f)))
            {
                CyclePlaybackSpeed();
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(2f);
        }

        private void DrawMaterialShapeControls()
        {
            GUILayout.BeginHorizontal();
            DrawShapeButton(MaterialPrimitiveShape.Sphere, "Sphere");
            DrawShapeButton(MaterialPrimitiveShape.Cube, "Cube");
            DrawShapeButton(MaterialPrimitiveShape.Cylinder, "Cylinder");
            DrawShapeButton(MaterialPrimitiveShape.Quad, "Quad");
            GUILayout.EndHorizontal();
            GUILayout.Space(2f);
        }

        private void DrawShapeButton(MaterialPrimitiveShape shape, string label)
        {
            Color previousColor = GUI.backgroundColor;
            if (_materialShape == shape)
            {
                GUI.backgroundColor = new Color(0.35f, 0.72f, 1f, 1f);
            }

            if (GUILayout.Button(label, _miniButtonStyle))
            {
                _materialShape = shape;
                Repaint();
            }

            GUI.backgroundColor = previousColor;
        }

        private void DrawEditableMaterialProperties()
        {
            GUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            bool instancing = EditorGUILayout.ToggleLeft("GPU Instancing", _targetMaterial.enableInstancing, _metaLabelStyle, GUILayout.Width(108f));
            GUILayout.Label("Queue:", _metaLabelStyle, GUILayout.Width(42f));
            int queue = EditorGUILayout.IntField(_targetMaterial.renderQueue, GUILayout.Width(52f));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_targetMaterial, "Edit Material Settings");
                _targetMaterial.enableInstancing = instancing;
                _targetMaterial.renderQueue = queue;
                EditorUtility.SetDirty(_targetMaterial);
                _subStatsSummary = $"Queue: {_targetMaterial.renderQueue}  |  GPU Instancing: {(_targetMaterial.enableInstancing ? "On" : "Off")}";
                Repaint();
            }

            GUILayout.EndHorizontal();

            if (_materialProperties.Count == 0)
            {
                return;
            }

            float previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 115f;
            _detailsScroll = GUILayout.BeginScrollView(_detailsScroll, GUILayout.ExpandHeight(true));

            for (int index = 0; index < _materialProperties.Count; index++)
            {
                MaterialPropertyEntry entry = _materialProperties[index];
                if (!_targetMaterial.HasProperty(entry.Name))
                {
                    continue;
                }

                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent(entry.DisplayName, entry.Name), _propNameStyle, GUILayout.Width(115f));

                if (entry.Type == ShaderPropertyType.Color)
                {
                    Color currentColor = _targetMaterial.GetColor(entry.Name);
                    EditorGUI.BeginChangeCheck();
                    Color updatedColor = EditorGUILayout.ColorField(GUIContent.none, currentColor, true, true, entry.IsHdr);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(_targetMaterial, $"Change {entry.DisplayName}");
                        _targetMaterial.SetColor(entry.Name, updatedColor);
                        EditorUtility.SetDirty(_targetMaterial);
                        Repaint();
                    }
                }
                else if (entry.Type == ShaderPropertyType.Range)
                {
                    float currentFloat = _targetMaterial.GetFloat(entry.Name);
                    EditorGUI.BeginChangeCheck();
                    float updatedFloat = EditorGUILayout.Slider(currentFloat, entry.RangeLimits.x, entry.RangeLimits.y);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(_targetMaterial, $"Change {entry.DisplayName}");
                        _targetMaterial.SetFloat(entry.Name, updatedFloat);
                        EditorUtility.SetDirty(_targetMaterial);
                        Repaint();
                    }
                }
                else if (entry.Type == ShaderPropertyType.Float)
                {
                    float currentFloat = _targetMaterial.GetFloat(entry.Name);
                    EditorGUI.BeginChangeCheck();
                    float updatedFloat = EditorGUILayout.FloatField(currentFloat);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(_targetMaterial, $"Change {entry.DisplayName}");
                        _targetMaterial.SetFloat(entry.Name, updatedFloat);
                        EditorUtility.SetDirty(_targetMaterial);
                        Repaint();
                    }
                }
                else if (entry.Type == ShaderPropertyType.Texture)
                {
                    Texture currentTex = _targetMaterial.GetTexture(entry.Name);
                    EditorGUI.BeginChangeCheck();
                    Texture updatedTex = (Texture)EditorGUILayout.ObjectField(currentTex, typeof(Texture), false, GUILayout.Height(16f));
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(_targetMaterial, $"Change {entry.DisplayName}");
                        _targetMaterial.SetTexture(entry.Name, updatedTex);
                        EditorUtility.SetDirty(_targetMaterial);
                        Repaint();
                    }
                }
                else if (entry.Type == ShaderPropertyType.Vector)
                {
                    Vector4 currentVector = _targetMaterial.GetVector(entry.Name);
                    EditorGUI.BeginChangeCheck();
                    Vector4 updatedVector = EditorGUILayout.Vector4Field(GUIContent.none, currentVector);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(_targetMaterial, $"Change {entry.DisplayName}");
                        _targetMaterial.SetVector(entry.Name, updatedVector);
                        EditorUtility.SetDirty(_targetMaterial);
                        Repaint();
                    }
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();
            EditorGUIUtility.labelWidth = previousLabelWidth;
        }

        private void DrawTextureQuickEdit()
        {
            GUILayout.Space(4f);
            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 78f;

            EditorGUI.BeginChangeCheck();
            _texType = (TextureImporterType)EditorGUILayout.EnumPopup("Type", _texType);
            _texMaxSize = EditorGUILayout.IntPopup("Max Size", _texMaxSize, TextureMaxSizeLabels, TextureMaxSizes);
            _texFilterMode = (FilterMode)EditorGUILayout.EnumPopup("Filter", _texFilterMode);

            GUILayout.BeginHorizontal();
            _texMipMaps = EditorGUILayout.ToggleLeft("MipMaps", _texMipMaps, _metaLabelStyle, GUILayout.Width(80f));
            _texReadWrite = EditorGUILayout.ToggleLeft("Read/Write", _texReadWrite, _metaLabelStyle, GUILayout.Width(90f));
            GUILayout.EndHorizontal();

            if (EditorGUI.EndChangeCheck())
            {
                _texImporterDirty = true;
            }

            EditorGUIUtility.labelWidth = prevLabelWidth;

            if (_texImporterDirty)
            {
                GUILayout.Space(3f);
                if (GUILayout.Button("Apply Texture Import", _miniButtonStyle, GUILayout.Height(20f)))
                {
                    _textureImporter.textureType = _texType;
                    _textureImporter.maxTextureSize = _texMaxSize;
                    _textureImporter.mipmapEnabled = _texMipMaps;
                    _textureImporter.isReadable = _texReadWrite;
                    _textureImporter.filterMode = _texFilterMode;
                    _textureImporter.SaveAndReimport();
                    _texImporterDirty = false;
                    LoadAsset(_assetGuid, _assetPath);
                }
            }
        }

        private void DrawAudioQuickEdit()
        {
            GUILayout.Space(4f);
            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 78f;

            EditorGUI.BeginChangeCheck();
            _audLoadType = (AudioClipLoadType)EditorGUILayout.EnumPopup("Load Type", _audLoadType);
            _audQuality = EditorGUILayout.Slider("Quality", _audQuality, 0.01f, 1f);
            _audForceToMono = EditorGUILayout.ToggleLeft("Force To Mono", _audForceToMono, _metaLabelStyle);
            if (EditorGUI.EndChangeCheck())
            {
                _audImporterDirty = true;
            }

            EditorGUIUtility.labelWidth = prevLabelWidth;

            if (_audImporterDirty)
            {
                GUILayout.Space(3f);
                if (GUILayout.Button("Apply Audio Import", _miniButtonStyle, GUILayout.Height(20f)))
                {
                    _audioImporter.forceToMono = _audForceToMono;
                    AudioImporterSampleSettings settings = _audioImporter.defaultSampleSettings;
                    settings.loadType = _audLoadType;
                    settings.quality = _audQuality;
                    _audioImporter.defaultSampleSettings = settings;
                    _audioImporter.SaveAndReimport();
                    _audImporterDirty = false;
                    LoadAsset(_assetGuid, _assetPath);
                }
            }
        }

        private void DrawModelQuickEdit()
        {
            GUILayout.Space(2f);
            if (GUILayout.Button(_modelSettingsExpanded ? "▾ Import Settings" : "▸ Import Settings", _miniButtonStyle))
            {
                _modelSettingsExpanded = !_modelSettingsExpanded;
                UpdatePopupHeight();
            }

            if (!_modelSettingsExpanded)
            {
                return;
            }

            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 85f;
            EditorGUI.BeginChangeCheck();
            _mdlGlobalScale = EditorGUILayout.FloatField("Scale Factor", _mdlGlobalScale);
            GUILayout.BeginHorizontal();
            _mdlReadWrite = EditorGUILayout.ToggleLeft("Read/Write", _mdlReadWrite, _metaLabelStyle, GUILayout.Width(90f));
            _mdlAddColliders = EditorGUILayout.ToggleLeft("Colliders", _mdlAddColliders, _metaLabelStyle, GUILayout.Width(80f));
            GUILayout.EndHorizontal();
            if (EditorGUI.EndChangeCheck())
            {
                _mdlImporterDirty = true;
            }

            EditorGUIUtility.labelWidth = prevLabelWidth;

            if (_mdlImporterDirty)
            {
                if (GUILayout.Button("Apply Model Import", _miniButtonStyle, GUILayout.Height(18f)))
                {
                    _modelImporter.globalScale = Mathf.Max(0.0001f, _mdlGlobalScale);
                    _modelImporter.isReadable = _mdlReadWrite;
                    _modelImporter.addCollider = _mdlAddColliders;
                    _modelImporter.SaveAndReimport();
                    _mdlImporterDirty = false;
                    LoadAsset(_assetGuid, _assetPath);
                }
            }
        }

        private void DrawPrefabComponentsFoldout()
        {
            GUILayout.Space(3f);
            string label = _componentsExpanded
                ? $"▾ Components ({_totalComponentCount})"
                : $"▸ Components ({_totalComponentCount})";

            if (GUILayout.Button(label, _miniButtonStyle))
            {
                _componentsExpanded = !_componentsExpanded;
                UpdatePopupHeight();
            }

            if (!_componentsExpanded)
            {
                return;
            }

            _componentsScroll = GUILayout.BeginScrollView(_componentsScroll, GUILayout.ExpandHeight(true));
            for (int index = 0; index < _prefabComponents.Count; index++)
            {
                PrefabComponentEntry entry = _prefabComponents[index];
                GUILayout.BeginHorizontal();
                if (entry.Icon != null)
                {
                    Rect iconRect = GUILayoutUtility.GetRect(14f, 14f, GUILayout.Width(14f), GUILayout.Height(14f));
                    GUI.DrawTexture(iconRect, entry.Icon, ScaleMode.ScaleToFit);
                }

                string display = entry.Count > 1 ? $"{entry.TypeName} ×{entry.Count}" : entry.TypeName;
                GUILayout.Label(display, _metaLabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label(entry.OnRoot ? "Root" : "Child", _metaLabelStyle, GUILayout.Width(34f));
                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();
        }

        private void DrawFooter()
        {
            Rect footerRect = new Rect(1f, position.height - FooterHeight - 1f, position.width - 2f, FooterHeight);
            EditorGUI.DrawRect(footerRect, EditorGUIUtility.isProSkin ? new Color(0.18f, 0.18f, 0.20f, 1f) : new Color(0.78f, 0.78f, 0.80f, 1f));

            GUILayout.BeginArea(new Rect(footerRect.x + 5f, footerRect.y + 3f, footerRect.width - 10f, footerRect.height - 6f));
            GUILayout.BeginHorizontal();

            if (GUILayout.Button("Ping", _miniButtonStyle, GUILayout.Width(44f)) && _targetAsset != null)
            {
                EditorGUIUtility.PingObject(_targetAsset);
            }

            if (GUILayout.Button("Select", _miniButtonStyle, GUILayout.Width(50f)) && _targetAsset != null)
            {
                Selection.activeObject = _targetAsset;
            }

            if (GUILayout.Button("Open", _miniButtonStyle, GUILayout.Width(46f)) && _targetAsset != null)
            {
                AssetDatabase.OpenAsset(_targetAsset);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label($"v{EditorToolVersions.ProjectHoverPreview}", _metaLabelStyle);
            if (GUILayout.Button(new GUIContent("?", "Справка и настройки"), _miniButtonStyle, GUILayout.Width(20f)))
            {
                ProjectHoverPreviewSettingsWindow.Open(true);
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void HandleOrbitInput(Rect viewportRect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 && viewportRect.Contains(currentEvent.mousePosition))
            {
                if (currentEvent.clickCount == 2)
                {
                    _yaw = 25f;
                    _pitch = 16f;
                    _distance = _defaultDistance;
                    Repaint();
                }
                else
                {
                    _isDraggingOrbit = true;
                }

                currentEvent.Use();
            }
            else if (_isDraggingOrbit && currentEvent.type == EventType.MouseDrag)
            {
                _yaw += currentEvent.delta.x * 0.65f;
                _pitch = Mathf.Clamp(_pitch + currentEvent.delta.y * 0.55f, -80f, 80f);
                Repaint();
                currentEvent.Use();
            }
            else if (_isDraggingOrbit && (currentEvent.type == EventType.MouseUp || currentEvent.rawType == EventType.MouseUp))
            {
                _isDraggingOrbit = false;
                currentEvent.Use();
            }
            else if (currentEvent.type == EventType.ScrollWheel && viewportRect.Contains(currentEvent.mousePosition))
            {
                float zoomFactor = 1f + currentEvent.delta.y * 0.06f;
                _distance = Mathf.Clamp(_distance * zoomFactor, _defaultDistance * 0.25f, _defaultDistance * 4f);
                Repaint();
                currentEvent.Use();
            }
        }

        private void SelectAnimationClip(int clipIndex)
        {
            _selectedClipIndex = Mathf.Clamp(clipIndex, 0, Mathf.Max(0, _animationClips.Count - 1));
            _animationTime = 0f;
            SampleCurrentAnimationClip();
            Repaint();
        }

        private void ShowAnimationClipMenu()
        {
            GenericMenu menu = new GenericMenu();
            for (int index = 0; index < _animationClips.Count; index++)
            {
                int capturedIndex = index;
                AnimationClip clip = _animationClips[index];
                menu.AddItem(new GUIContent($"{clip.name} ({clip.length:F2}s)"), index == _selectedClipIndex, () =>
                {
                    SelectAnimationClip(capturedIndex);
                });
            }

            menu.ShowAsContext();
        }

        private void SampleCurrentAnimationClip()
        {
            if (_previewInstance == null || _animationClips.Count == 0)
            {
                return;
            }

            AnimationClip clip = _animationClips[_selectedClipIndex];
            if (clip != null)
            {
                clip.SampleAnimation(_previewInstance, _animationTime);
            }
        }

        private void RestartVfxSimulation(float warmupSeconds)
        {
            _liveParticleCount = 0;
            for (int index = 0; index < _rootParticleSystems.Count; index++)
            {
                ParticleSystem rootSystem = _rootParticleSystems[index];
                if (rootSystem != null)
                {
                    rootSystem.Simulate(warmupSeconds, true, true, true);
                }
            }

            RecountParticles();
        }

        private void StepVfxSimulation(float deltaTime)
        {
            float step = Mathf.Min(deltaTime, 0.05f) * _playbackSpeed;
            for (int index = 0; index < _rootParticleSystems.Count; index++)
            {
                ParticleSystem rootSystem = _rootParticleSystems[index];
                if (rootSystem != null)
                {
                    rootSystem.Simulate(step, true, false, true);
                }
            }

            RecountParticles();
        }

        private void RecountParticles()
        {
            int total = 0;
            for (int index = 0; index < _allParticleSystems.Count; index++)
            {
                ParticleSystem system = _allParticleSystems[index];
                if (system != null)
                {
                    total += system.particleCount;
                }
            }

            _liveParticleCount = total;
        }

        private void CyclePlaybackSpeed()
        {
            if (_playbackSpeed < 0.75f)
            {
                _playbackSpeed = 1f;
            }
            else if (_playbackSpeed < 1.5f)
            {
                _playbackSpeed = 2f;
            }
            else
            {
                _playbackSpeed = 0.5f;
            }
        }

        private void OnEditorTick()
        {
            if (_kind == PreviewKind.None)
            {
                SetTickActive(false);
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            float deltaTime = Mathf.Clamp((float)(now - _lastTickTime), 0f, 0.1f);
            _lastTickTime = now;

            bool needsRepaint = false;

            if (Is3DPreviewKind() && _autoRotate && !_isDraggingOrbit)
            {
                float speed = ProjectHoverPreviewSettings.RotationSpeedDegrees;
                if (speed > 0.01f)
                {
                    _yaw = (_yaw + speed * deltaTime) % 360f;
                    needsRepaint = true;
                }
            }

            if (_animationClips.Count > 0 && _isPlayingAnimation)
            {
                AnimationClip clip = _animationClips[_selectedClipIndex];
                if (clip != null && clip.length > 0.001f)
                {
                    _animationTime = (_animationTime + deltaTime * _playbackSpeed) % clip.length;
                    SampleCurrentAnimationClip();
                    needsRepaint = true;
                }
            }

            if (_kind == PreviewKind.VfxPrefab && _isPlayingVfx)
            {
                StepVfxSimulation(deltaTime);
                needsRepaint = true;
            }

            if (_kind == PreviewKind.Audio && _isPlayingAudio && _targetAudioClip != null)
            {
                double elapsed = now - _audioPlayStartTime;
                if (elapsed >= _targetAudioClip.length)
                {
                    if (_loopAudioPreview)
                    {
                        PlayAudioPreview(_targetAudioClip);
                    }
                    else
                    {
                        _isPlayingAudio = false;
                        UpdateTickSubscription();
                    }
                }

                needsRepaint = true;
            }

            if (needsRepaint)
            {
                Repaint();
            }
        }

        private void UpdateTickSubscription()
        {
            bool shouldTick =
                (Is3DPreviewKind() && _autoRotate && ProjectHoverPreviewSettings.RotationSpeedDegrees > 0.01f)
                || (_animationClips.Count > 0 && _isPlayingAnimation)
                || (_kind == PreviewKind.VfxPrefab && _isPlayingVfx)
                || (_kind == PreviewKind.Audio && _isPlayingAudio);

            SetTickActive(shouldTick);
        }

        private void SetTickActive(bool active)
        {
            if (_updateSubscribed == active)
            {
                return;
            }

            _updateSubscribed = active;
            if (active)
            {
                _lastTickTime = EditorApplication.timeSinceStartup;
                EditorApplication.update += OnEditorTick;
            }
            else
            {
                EditorApplication.update -= OnEditorTick;
            }
        }

        private void UpdatePopupHeight()
        {
            if (!_isPinned)
            {
                PositionNearAnchor(_lastAnchorScreenRect);
            }
            else
            {
                Rect rect = position;
                rect.height = CalculatePopupHeight();
                position = rect;
            }

            Repaint();
        }

        private void PositionNearAnchor(Rect anchorScreenRect)
        {
            float popupWidth = ProjectHoverPreviewSettings.PopupWidth;
            float popupHeight = CalculatePopupHeight();

            float x = anchorScreenRect.xMax + 8f;
            float y = anchorScreenRect.y - 16f;

            Rect mainWindowRect = EditorGUIUtility.GetMainWindowPosition();
            if (x + popupWidth > mainWindowRect.xMax - 12f)
            {
                x = anchorScreenRect.xMin - popupWidth - 8f;
            }

            if (x < mainWindowRect.xMin + 8f)
            {
                x = mainWindowRect.xMin + 8f;
            }

            if (y + popupHeight > mainWindowRect.yMax - 12f)
            {
                y = mainWindowRect.yMax - popupHeight - 12f;
            }

            if (y < mainWindowRect.yMin + 8f)
            {
                y = mainWindowRect.yMin + 8f;
            }

            position = new Rect(x, y, popupWidth, popupHeight);
        }

        private float CalculatePopupHeight()
        {
            float height = HeaderHeight + PreviewViewportHeight + FooterHeight + 22f;

            if (_animationClips.Count > 0)
            {
                height += 44f;
            }

            if (_kind == PreviewKind.VfxPrefab)
            {
                height += 26f;
            }

            if (_kind == PreviewKind.Material)
            {
                height += 26f;
            }

            if (ProjectHoverPreviewSettings.ShowParameters)
            {
                height += 36f;

                if (_kind == PreviewKind.Material)
                {
                    height += 22f;
                    if (_materialProperties.Count > 0)
                    {
                        height += Mathf.Min(155f, _materialProperties.Count * 20f + 8f);
                    }
                }
                else if (_kind == PreviewKind.Texture && _textureImporter != null)
                {
                    height += _texImporterDirty ? 104f : 80f;
                }
                else if (_kind == PreviewKind.Audio && _audioImporter != null)
                {
                    height += _audImporterDirty ? 88f : 64f;
                }
                else if (_kind == PreviewKind.Model && _modelImporter != null)
                {
                    height += 24f;
                    if (_modelSettingsExpanded)
                    {
                        height += _mdlImporterDirty ? 68f : 46f;
                    }
                }

                if ((_kind == PreviewKind.Prefab || _kind == PreviewKind.VfxPrefab) && _prefabComponents.Count > 0)
                {
                    height += 24f;
                    if (_componentsExpanded)
                    {
                        height += Mathf.Min(120f, _prefabComponents.Count * 17f + 8f);
                    }
                }
            }

            return height;
        }

        private bool Is3DPreviewKind()
        {
            return _kind == PreviewKind.Model
                || _kind == PreviewKind.VfxPrefab
                || _kind == PreviewKind.Prefab
                || _kind == PreviewKind.Material
                || _kind == PreviewKind.Mesh;
        }

        private void EnsurePreviewUtility()
        {
            if (_previewUtility != null)
            {
                return;
            }

            _previewUtility = new PreviewRenderUtility();
            _previewUtility.cameraFieldOfView = 32f;
        }

        private void CleanupPreviewInstance()
        {
            if (_previewInstance != null)
            {
                DestroyImmediate(_previewInstance);
                _previewInstance = null;
            }
        }

        private void CleanupPreviewResources()
        {
            CleanupPreviewInstance();
            if (_previewUtility != null)
            {
                _previewUtility.Cleanup();
                _previewUtility = null;
            }
        }

        private static Mesh GetOrCreatePrimitiveMesh(MaterialPrimitiveShape shape)
        {
            if (CachedPrimitives.TryGetValue(shape, out Mesh existingMesh) && existingMesh != null)
            {
                return existingMesh;
            }

            PrimitiveType primitiveType = shape switch
            {
                MaterialPrimitiveShape.Cube => PrimitiveType.Cube,
                MaterialPrimitiveShape.Cylinder => PrimitiveType.Cylinder,
                MaterialPrimitiveShape.Quad => PrimitiveType.Quad,
                _ => PrimitiveType.Sphere
            };

            GameObject temporaryObject = GameObject.CreatePrimitive(primitiveType);
            Mesh clonedMesh = null;
            if (temporaryObject.TryGetComponent(out MeshFilter meshFilter) && meshFilter.sharedMesh != null)
            {
                clonedMesh = Instantiate(meshFilter.sharedMesh);
                clonedMesh.hideFlags = HideFlags.HideAndDontSave;
            }

            DestroyImmediate(temporaryObject);
            if (clonedMesh != null)
            {
                CachedPrimitives[shape] = clonedMesh;
            }

            return clonedMesh;
        }

        private static Material GetFallbackMeshMaterial()
        {
            if (_fallbackMeshMaterial != null)
            {
                return _fallbackMeshMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Diffuse");

            if (shader != null)
            {
                _fallbackMeshMaterial = new Material(shader);
                _fallbackMeshMaterial.hideFlags = HideFlags.HideAndDontSave;
                _fallbackMeshMaterial.color = new Color(0.76f, 0.78f, 0.82f, 1f);
            }

            return _fallbackMeshMaterial;
        }

        private void PlayAudioPreview(AudioClip clip)
        {
            EnsureAudioReflection();
            if (_playAudioClipMethod == null || clip == null)
            {
                return;
            }

            StopAudioPreview();
            ParameterInfo[] parameters = _playAudioClipMethod.GetParameters();
            if (parameters.Length == 3)
            {
                _playAudioClipMethod.Invoke(null, new object[] { clip, 0, _loopAudioPreview });
            }
            else if (parameters.Length == 1)
            {
                _playAudioClipMethod.Invoke(null, new object[] { clip });
            }

            _isPlayingAudio = true;
            _audioPlayStartTime = EditorApplication.timeSinceStartup;
            UpdateTickSubscription();
        }

        private void StopAudioPreview()
        {
            if (!_isPlayingAudio)
            {
                return;
            }

            EnsureAudioReflection();
            if (_stopAllAudioClipsMethod != null)
            {
                _stopAllAudioClipsMethod.Invoke(null, null);
            }

            _isPlayingAudio = false;
            UpdateTickSubscription();
        }

        private static void EnsureAudioReflection()
        {
            if (_audioReflectionInitialized)
            {
                return;
            }

            _audioReflectionInitialized = true;
            Assembly editorAssembly = typeof(AudioImporter).Assembly;
            Type audioUtilType = editorAssembly.GetType("UnityEditor.AudioUtil");
            if (audioUtilType == null)
            {
                return;
            }

            _playAudioClipMethod = audioUtilType.GetMethod(
                "PlayPreviewClip",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(AudioClip), typeof(int), typeof(bool) },
                null);

            if (_playAudioClipMethod == null)
            {
                _playAudioClipMethod = audioUtilType.GetMethod(
                    "PlayClip",
                    BindingFlags.Static | BindingFlags.Public,
                    null,
                    new[] { typeof(AudioClip) },
                    null);
            }

            _stopAllAudioClipsMethod = audioUtilType.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public)
                ?? audioUtilType.GetMethod("StopAllClips", BindingFlags.Static | BindingFlags.Public);
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
            {
                return;
            }

            _stylesReady = true;

            _headerTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                clipping = TextClipping.Clip
            };

            _badgeStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.92f, 0.94f, 0.98f, 1f) }
            };

            _miniButtonStyle = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 10,
                padding = new RectOffset(4, 4, 1, 1)
            };

            _metaLabelStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                clipping = TextClipping.Clip
            };

            _propNameStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Clip
            };
        }

        private static void DrawBorder(Rect rect, Color color)
        {
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), color);
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024L)
            {
                return $"{bytes / (1024f * 1024f):F2} MB";
            }

            if (bytes >= 1024L)
            {
                return $"{bytes / 1024f:F1} KB";
            }

            return $"{bytes} B";
        }
    }
}
