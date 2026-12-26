using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoopGame.Editor.EnhancedInspector
{
    internal sealed class HierarchyHoverPreview : IDisposable
    {
        private enum PreviewKind
        {
            None,
            Texture,
            Mesh3D,
            Sprite,
            LightSwatch,
            CameraInfo
        }

        private const int PreviewWidth = 172;
        private const int PreviewHeight = 96;

        private static GUIStyle _titleStyle;
        private static GUIStyle _titlePrefabStyle;
        private static GUIStyle _metaStyle;
        private static Material _fallbackMaterial;

        private readonly List<Component> _componentBuffer = new List<Component>(16);
        private readonly StringBuilder _stringBuilder = new StringBuilder(128);

        private EntityId _preparedEntityId;
        private GameObject _target;
        private UnityEngine.Object _pendingAssetPreviewObject;
        private Texture _icon;
        private string _title = string.Empty;
        private string _metaLine = string.Empty;
        private string _componentsLine = string.Empty;
        private bool _isPrefab;

        private PreviewKind _kind = PreviewKind.None;
        private Texture _texture;
        private Mesh _mesh3D;
        private Material[] _meshMaterials;
        private float _yaw = 25f;
        private Texture2D _spriteTexture;
        private Rect _spriteUv;
        private Color _spriteTint = Color.white;
        private float _spriteAspect = 1f;
        private Color _lightColor = Color.white;
        private string _infoSummary = string.Empty;

        private PreviewRenderUtility _previewUtility;
        private bool _reloadHooked;

        public GameObject Target => _target;

        public bool Is3DMeshPreview
        {
            get
            {
                return _kind == PreviewKind.Mesh3D && _mesh3D != null;
            }
        }

        public void AdvanceRotation(float deltaTime)
        {
            if (_kind != PreviewKind.Mesh3D)
            {
                return;
            }

            _yaw = (_yaw + deltaTime * 42f) % 360f;
        }

        public void Dispose()
        {
            Clear();
            if (_reloadHooked)
            {
                AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
                _reloadHooked = false;
            }

            if (_previewUtility != null)
            {
                _previewUtility.Cleanup();
                _previewUtility = null;
            }
        }

        public void Clear()
        {
            _preparedEntityId = default;
            _target = null;
            _pendingAssetPreviewObject = null;
            _texture = null;
            _mesh3D = null;
            _meshMaterials = null;
            _yaw = 25f;
            _spriteTexture = null;
            _kind = PreviewKind.None;
            _title = string.Empty;
            _metaLine = string.Empty;
            _componentsLine = string.Empty;
            _infoSummary = string.Empty;
        }

        public void Prepare(GameObject targetObject, Texture icon = null)
        {
            if (targetObject == null)
            {
                Clear();
                return;
            }

            EnsureReloadHook();

            EntityId entityId = targetObject.GetEntityId();
            if (entityId == _preparedEntityId && _target == targetObject)
            {
                // Retry async AssetPreview if it was still loading on the previous frame
                if (_pendingAssetPreviewObject != null && _kind == PreviewKind.None)
                {
                    Texture2D readyPreview = AssetPreview.GetAssetPreview(_pendingAssetPreviewObject);
                    if (readyPreview != null)
                    {
                        _texture = readyPreview;
                        _kind = PreviewKind.Texture;
                        _pendingAssetPreviewObject = null;
                    }
                }

                return;
            }

            Clear();
            _preparedEntityId = entityId;
            _target = targetObject;
            _icon = icon;
            _title = targetObject.name;
            _isPrefab = PrefabUtility.IsPartOfAnyPrefab(targetObject);

            BuildMetadata(targetObject);
            ResolvePreview(targetObject);
        }

        public Vector2 GetDesiredCardSize(float maxWidth = 220f)
        {
            bool hasVisual = _kind != PreviewKind.None;
            bool hasComponents = !string.IsNullOrEmpty(_componentsLine);
            float cardWidth = Mathf.Clamp(maxWidth, 180f, 240f);
            float cardHeight = 8f + 18f + 15f + (hasComponents ? 15f : 0f) + (hasVisual ? PreviewHeight + 6f : 0f) + 6f;
            return new Vector2(cardWidth, cardHeight);
        }

        public void DrawInsideRect(Rect cardRect)
        {
            if (Event.current.type != EventType.Repaint || _target == null)
            {
                return;
            }

            EnsureStyles();

            bool hasVisual = _kind != PreviewKind.None;
            bool hasComponents = !string.IsNullOrEmpty(_componentsLine);

            EnhancedInspectorStyles.DrawRoundedBox(cardRect, EnhancedInspectorStyles.SurfaceCard, EnhancedInspectorStyles.BorderBright, 3);

            float currentY = cardRect.y + 6f;
            float innerX = cardRect.x + 8f;
            float innerWidth = cardRect.width - 16f;

            if (_icon != null)
            {
                GUI.DrawTexture(new Rect(innerX, currentY + 2f, 14f, 14f), _icon, ScaleMode.ScaleToFit);
            }

            GUI.Label(new Rect(innerX + 18f, currentY, innerWidth - 18f, 18f), _title, _isPrefab ? _titlePrefabStyle : _titleStyle);
            currentY += 19f;

            if (hasVisual)
            {
                Rect well = new Rect(innerX, currentY, innerWidth, PreviewHeight);
                EnhancedInspectorStyles.DrawRoundedBox(well, EnhancedInspectorStyles.Track, EnhancedInspectorStyles.Border, 3);

                if (_kind == PreviewKind.Sprite && _spriteTexture != null)
                {
                    Rect drawRect = FitAspect(well, _spriteAspect, 6f);
                    Color previousColor = GUI.color;
                    GUI.color = _spriteTint;
                    GUI.DrawTextureWithTexCoords(drawRect, _spriteTexture, _spriteUv);
                    GUI.color = previousColor;
                }
                else if (_kind == PreviewKind.Mesh3D && _mesh3D != null)
                {
                    if (RenderMeshPreview(_mesh3D, _meshMaterials) && _texture != null)
                    {
                        Rect innerWell = new Rect(well.x + 3f, well.y + 3f, well.width - 6f, well.height - 6f);
                        GUI.DrawTexture(innerWell, _texture, ScaleMode.ScaleToFit);
                    }
                }
                else if (_kind == PreviewKind.Texture && _texture != null)
                {
                    Rect innerWell = new Rect(well.x + 3f, well.y + 3f, well.width - 6f, well.height - 6f);
                    GUI.DrawTexture(innerWell, _texture, ScaleMode.ScaleToFit);
                }
                else if (_kind == PreviewKind.LightSwatch)
                {
                    Rect swatch = new Rect(well.center.x - 22f, well.y + 18f, 44f, 44f);
                    EnhancedInspectorStyles.DrawRoundedBox(swatch, _lightColor, EnhancedInspectorStyles.BorderBright, 4);
                    GUI.Label(new Rect(well.x + 6f, well.yMax - 20f, well.width - 12f, 16f), _infoSummary, _metaStyle);
                }
                else if (_kind == PreviewKind.CameraInfo)
                {
                    GUIContent cameraIcon = EnhancedInspectorStyles.GetIconSafe("d_Camera Icon", "Camera Icon");
                    if (cameraIcon.image != null)
                    {
                        GUI.DrawTexture(new Rect(well.center.x - 16f, well.y + 18f, 32f, 32f), cameraIcon.image, ScaleMode.ScaleToFit);
                    }

                    GUI.Label(new Rect(well.x + 6f, well.yMax - 24f, well.width - 12f, 18f), _infoSummary, _metaStyle);
                }

                currentY += PreviewHeight + 5f;
            }

            GUI.Label(new Rect(innerX, currentY, innerWidth, 15f), _metaLine, _metaStyle);
            currentY += 15f;

            if (hasComponents)
            {
                GUI.Label(new Rect(innerX, currentY, innerWidth, 15f), _componentsLine, _metaStyle);
            }
        }

        public void DrawNearCursor(Rect windowBounds, Vector2 mousePosition)
        {
            if (Event.current.type != EventType.Repaint || _target == null)
            {
                return;
            }

            EnsureStyles();

            bool hasVisual = _kind != PreviewKind.None;
            bool hasComponents = !string.IsNullOrEmpty(_componentsLine);

            float cardWidth = Mathf.Clamp(windowBounds.width - 16f, 160f, 204f);
            float cardHeight = 8f + 18f + 15f + (hasComponents ? 15f : 0f) + (hasVisual ? PreviewHeight + 6f : 0f) + 6f;

            float x = mousePosition.x + 14f;
            float y = mousePosition.y + 16f;
            if (x + cardWidth > windowBounds.xMax)
            {
                x = Mathf.Max(windowBounds.x, windowBounds.xMax - cardWidth);
            }

            if (y + cardHeight > windowBounds.yMax)
            {
                y = Mathf.Max(windowBounds.y, mousePosition.y - cardHeight - 8f);
            }

            Rect cardRect = new Rect(x, y, cardWidth, cardHeight);
            EnhancedInspectorStyles.DrawRoundedShadow(cardRect, 4, 0.35f);
            EnhancedInspectorStyles.DrawRoundedBox(cardRect, EnhancedInspectorStyles.SurfaceCard, EnhancedInspectorStyles.BorderBright, 3);

            float currentY = cardRect.y + 6f;
            float innerX = cardRect.x + 8f;
            float innerWidth = cardRect.width - 16f;

            if (_icon != null)
            {
                GUI.DrawTexture(new Rect(innerX, currentY + 2f, 14f, 14f), _icon, ScaleMode.ScaleToFit);
            }

            GUI.Label(new Rect(innerX + 18f, currentY, innerWidth - 18f, 18f), _title, _isPrefab ? _titlePrefabStyle : _titleStyle);
            currentY += 19f;

            if (hasVisual)
            {
                Rect well = new Rect(innerX, currentY, innerWidth, PreviewHeight);
                EnhancedInspectorStyles.DrawRoundedBox(well, EnhancedInspectorStyles.Track, EnhancedInspectorStyles.Border, 3);

                if (_kind == PreviewKind.Sprite && _spriteTexture != null)
                {
                    Rect drawRect = FitAspect(well, _spriteAspect, 6f);
                    Color previousColor = GUI.color;
                    GUI.color = _spriteTint;
                    GUI.DrawTextureWithTexCoords(drawRect, _spriteTexture, _spriteUv);
                    GUI.color = previousColor;
                }
                else if (_kind == PreviewKind.Mesh3D && _mesh3D != null)
                {
                    if (RenderMeshPreview(_mesh3D, _meshMaterials) && _texture != null)
                    {
                        Rect innerWell = new Rect(well.x + 3f, well.y + 3f, well.width - 6f, well.height - 6f);
                        GUI.DrawTexture(innerWell, _texture, ScaleMode.ScaleToFit);
                    }
                }
                else if (_kind == PreviewKind.Texture && _texture != null)
                {
                    Rect innerWell = new Rect(well.x + 3f, well.y + 3f, well.width - 6f, well.height - 6f);
                    GUI.DrawTexture(innerWell, _texture, ScaleMode.ScaleToFit);
                }
                else if (_kind == PreviewKind.LightSwatch)
                {
                    Rect swatch = new Rect(well.center.x - 22f, well.y + 18f, 44f, 44f);
                    EnhancedInspectorStyles.DrawRoundedBox(swatch, _lightColor, EnhancedInspectorStyles.BorderBright, 4);
                    GUI.Label(new Rect(well.x + 6f, well.yMax - 20f, well.width - 12f, 16f), _infoSummary, _metaStyle);
                }
                else if (_kind == PreviewKind.CameraInfo)
                {
                    GUIContent cameraIcon = EnhancedInspectorStyles.GetIconSafe("d_Camera Icon", "Camera Icon");
                    if (cameraIcon.image != null)
                    {
                        GUI.DrawTexture(new Rect(well.center.x - 16f, well.y + 18f, 32f, 32f), cameraIcon.image, ScaleMode.ScaleToFit);
                    }

                    GUI.Label(new Rect(well.x + 6f, well.yMax - 24f, well.width - 12f, 18f), _infoSummary, _metaStyle);
                }

                currentY += PreviewHeight + 5f;
            }

            GUI.Label(new Rect(innerX, currentY, innerWidth, 15f), _metaLine, _metaStyle);
            currentY += 15f;

            if (hasComponents)
            {
                GUI.Label(new Rect(innerX, currentY, innerWidth, 15f), _componentsLine, _metaStyle);
            }
        }

        private void EnsureReloadHook()
        {
            if (_reloadHooked)
            {
                return;
            }

            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            _reloadHooked = true;
        }

        private void OnBeforeAssemblyReload()
        {
            Dispose();
            if (_fallbackMaterial != null)
            {
                UnityEngine.Object.DestroyImmediate(_fallbackMaterial);
                _fallbackMaterial = null;
            }
        }

        private void BuildMetadata(GameObject targetObject)
        {
            _stringBuilder.Clear();
            string layerName = LayerMask.LayerToName(targetObject.layer);
            _stringBuilder.Append(string.IsNullOrEmpty(layerName) ? $"Layer {targetObject.layer}" : layerName);

            if (!targetObject.CompareTag("Untagged"))
            {
                _stringBuilder.Append("  ·  ").Append(targetObject.tag);
            }

            int childCount = targetObject.transform.childCount;
            if (childCount > 0)
            {
                _stringBuilder.Append("  ·  ").Append(childCount).Append(childCount == 1 ? " child" : " children");
            }

            _metaLine = _stringBuilder.ToString();

            _componentBuffer.Clear();
            targetObject.GetComponents(_componentBuffer);
            _stringBuilder.Clear();

            int shown = 0;
            int totalValid = 0;
            for (int index = 0; index < _componentBuffer.Count; index++)
            {
                Component component = _componentBuffer[index];
                if (component == null || component is Transform)
                {
                    continue;
                }

                totalValid++;
                if (shown < 4)
                {
                    if (shown > 0)
                    {
                        _stringBuilder.Append(", ");
                    }

                    _stringBuilder.Append(component.GetType().Name);
                    shown++;
                }
            }

            if (totalValid > shown)
            {
                _stringBuilder.Append(" +").Append(totalValid - shown);
            }

            _componentsLine = _stringBuilder.ToString();
        }

        private void ResolvePreview(GameObject targetObject)
        {
            // 1. Camera info (safe in SRP/URP without re-entrant cam.Render inside OnGUI)
            if (targetObject.TryGetComponent(out Camera camera))
            {
                _infoSummary = camera.orthographic
                    ? $"Ortho  ·  Size {camera.orthographicSize:0.##}  ·  Depth {camera.depth:0}"
                    : $"Persp  ·  FOV {camera.fieldOfView:0.#}°  ·  Depth {camera.depth:0}";
                _kind = PreviewKind.CameraInfo;
                return;
            }

            // 2. SpriteRenderer (self or active children)
            SpriteRenderer spriteRenderer = targetObject.GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
            {
                spriteRenderer = targetObject.GetComponentInChildren<SpriteRenderer>(false);
            }

            if (spriteRenderer != null && spriteRenderer.sprite != null && spriteRenderer.sprite.texture != null)
            {
                Sprite sprite = spriteRenderer.sprite;
                Texture2D texture = sprite.texture;
                Rect textureRect = sprite.textureRect;
                if (texture.width > 0 && texture.height > 0 && textureRect.width > 0f && textureRect.height > 0f)
                {
                    _spriteTexture = texture;
                    _spriteUv = new Rect(textureRect.x / texture.width, textureRect.y / texture.height, textureRect.width / texture.width, textureRect.height / texture.height);
                    _spriteTint = spriteRenderer.color;
                    _spriteAspect = textureRect.width / textureRect.height;
                    _kind = PreviewKind.Sprite;
                    return;
                }
            }

            // 3. 3D MeshRenderer / SkinnedMeshRenderer (live rotating 3D preview)
            MeshRenderer meshRenderer = targetObject.GetComponentInChildren<MeshRenderer>(false);
            if (meshRenderer != null && meshRenderer.TryGetComponent(out MeshFilter meshFilter) && meshFilter.sharedMesh != null)
            {
                _mesh3D = meshFilter.sharedMesh;
                _meshMaterials = meshRenderer.sharedMaterials;
                if (RenderMeshPreview(_mesh3D, _meshMaterials))
                {
                    _kind = PreviewKind.Mesh3D;
                    return;
                }
            }

            SkinnedMeshRenderer skinnedRenderer = targetObject.GetComponentInChildren<SkinnedMeshRenderer>(false);
            if (skinnedRenderer != null && skinnedRenderer.sharedMesh != null)
            {
                _mesh3D = skinnedRenderer.sharedMesh;
                _meshMaterials = skinnedRenderer.sharedMaterials;
                if (RenderMeshPreview(_mesh3D, _meshMaterials))
                {
                    _kind = PreviewKind.Mesh3D;
                    return;
                }
            }

            // 4. Prefab AssetPreview fallback (if no active mesh renderer)
            if (_isPrefab)
            {
                UnityEngine.Object sourceAsset = PrefabUtility.GetCorrespondingObjectFromOriginalSource(targetObject);
                if (sourceAsset != null)
                {
                    Texture2D preview = AssetPreview.GetAssetPreview(sourceAsset);
                    if (preview != null)
                    {
                        _texture = preview;
                        _kind = PreviewKind.Texture;
                        return;
                    }

                    if (AssetPreview.IsLoadingAssetPreview(sourceAsset.GetEntityId()))
                    {
                        _pendingAssetPreviewObject = sourceAsset;
                    }
                }
            }

            // 5. Light swatch
            if (targetObject.TryGetComponent(out Light lightComponent))
            {
                _lightColor = lightComponent.color;
                _infoSummary = $"{lightComponent.type}  ·  Intensity {lightComponent.intensity:0.##}";
                _kind = PreviewKind.LightSwatch;
                return;
            }

            _kind = PreviewKind.None;
        }

        private bool RenderMeshPreview(Mesh mesh, Material[] materials)
        {
            if (mesh == null)
            {
                return false;
            }

            if (_previewUtility == null)
            {
                _previewUtility = new PreviewRenderUtility();
                _previewUtility.cameraFieldOfView = 30f;
                _previewUtility.lights[0].intensity = 1.4f;
                _previewUtility.lights[0].transform.rotation = Quaternion.Euler(40f, 40f, 0f);
                _previewUtility.lights[1].intensity = 0.6f;
            }

            Bounds bounds = mesh.bounds;
            float radius = Mathf.Max(0.1f, bounds.extents.magnitude);
            float distance = radius / Mathf.Sin(_previewUtility.camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.15f;

            _previewUtility.BeginPreview(new Rect(0f, 0f, PreviewWidth, PreviewHeight), GUIStyle.none);
            Quaternion orbitRotation = Quaternion.Euler(20f, _yaw, 0f);
            _previewUtility.camera.transform.position = bounds.center + orbitRotation * (Vector3.back * distance);
            _previewUtility.camera.transform.LookAt(bounds.center, Vector3.up);
            _previewUtility.lights[0].transform.rotation = Quaternion.Euler(35f, _yaw + 30f, 0f);
            _previewUtility.camera.nearClipPlane = Mathf.Max(0.01f, distance - radius * 3f);
            _previewUtility.camera.farClipPlane = distance + radius * 3f;

            int subMeshCount = Mathf.Min(mesh.subMeshCount, materials != null ? materials.Length : 0);
            bool drewAny = false;
            if (subMeshCount > 0)
            {
                for (int index = 0; index < subMeshCount; index++)
                {
                    if (materials[index] != null)
                    {
                        _previewUtility.DrawMesh(mesh, Matrix4x4.identity, materials[index], index);
                        drewAny = true;
                    }
                }
            }

            if (!drewAny)
            {
                Material fallback = GetFallbackMaterial();
                if (fallback != null)
                {
                    _previewUtility.DrawMesh(mesh, Matrix4x4.identity, fallback, 0);
                }
            }

            _previewUtility.camera.Render();
            _texture = _previewUtility.EndPreview();
            return _texture != null;
        }

        private static Material GetFallbackMaterial()
        {
            if (GraphicsSettings.defaultRenderPipeline != null && GraphicsSettings.defaultRenderPipeline.defaultMaterial != null)
            {
                return GraphicsSettings.defaultRenderPipeline.defaultMaterial;
            }

            if (_fallbackMaterial != null)
            {
                return _fallbackMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Diffuse");
            if (shader != null)
            {
                _fallbackMaterial = new Material(shader);
                _fallbackMaterial.hideFlags = HideFlags.HideAndDontSave;
            }

            return _fallbackMaterial;
        }

        private static void EnsureStyles()
        {
            EnhancedInspectorStyles.EnsureInit();
            if (_titleStyle != null)
            {
                _titleStyle.normal.textColor = EnhancedInspectorStyles.TextPrimary;
                _titlePrefabStyle.normal.textColor = EnhancedInspectorStyles.PrefabText;
                _metaStyle.normal.textColor = EnhancedInspectorStyles.TextMuted;
                return;
            }

            _titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Clip
            };
            _titleStyle.normal.textColor = EnhancedInspectorStyles.TextPrimary;

            _titlePrefabStyle = new GUIStyle(_titleStyle);
            _titlePrefabStyle.normal.textColor = EnhancedInspectorStyles.PrefabText;

            _metaStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Clip
            };
            _metaStyle.normal.textColor = EnhancedInspectorStyles.TextMuted;
        }

        private static Rect FitAspect(Rect container, float aspect, float padding)
        {
            float availableWidth = Mathf.Max(8f, container.width - padding * 2f);
            float availableHeight = Mathf.Max(8f, container.height - padding * 2f);
            float width = availableWidth;
            float height = width / Mathf.Max(0.01f, aspect);
            if (height > availableHeight)
            {
                height = availableHeight;
                width = height * aspect;
            }

            return new Rect(container.x + (container.width - width) * 0.5f, container.y + (container.height - height) * 0.5f, width, height);
        }
    }
}
