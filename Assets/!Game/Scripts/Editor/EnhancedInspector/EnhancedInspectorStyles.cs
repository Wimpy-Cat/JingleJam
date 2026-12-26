using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.EnhancedInspector
{
    public static class EnhancedInspectorStyles
    {
        private sealed class SmoothState
        {
            public float Value;
            public float Target;
            public double LastTime;
        }

        private const int MaxRadius = 12;

        private static bool _isProSkin;
        private static bool _initialized;
        private static bool _reloadHooked;
        private static Texture2D _whiteTexture;
        private static Texture2D _fadeTextureHorizontal;
        private static Texture2D _fadeTextureVertical;

        private static readonly GUIStyle[] RoundedFillStyles = new GUIStyle[MaxRadius + 1];
        private static readonly GUIStyle[] RoundedBorderStyles = new GUIStyle[MaxRadius + 1];
        private static readonly List<Texture2D> GeneratedTextures = new List<Texture2D>(32);
        private static readonly Dictionary<string, SmoothState> SmoothValues = new Dictionary<string, SmoothState>(16);
        private static readonly Dictionary<string, GUIContent> IconCache = new Dictionary<string, GUIContent>(32);

        private static GUIStyle _primaryButtonStyle;
        private static GUIStyle _chipButtonStyle;

        public static Color Surface { get; private set; }
        public static Color SurfaceCard { get; private set; }
        public static Color SurfaceHeader { get; private set; }
        public static Color SurfaceHover { get; private set; }
        public static Color SurfaceRaised { get; private set; }
        public static Color Border { get; private set; }
        public static Color BorderBright { get; private set; }
        public static Color Track { get; private set; }

        public static Color TextPrimary { get; private set; }
        public static Color TextSecondary { get; private set; }
        public static Color TextMuted { get; private set; }

        public static Color Accent { get; private set; }
        public static Color AccentSoft { get; private set; }
        public static Color AccentFaint { get; private set; }
        public static Color WarnDot { get; private set; }
        public static Color StatusOk { get; private set; }
        public static Color StatusHot { get; private set; }
        public static Color Info { get; private set; }

        public static Color SelectionFill { get; private set; }
        public static Color SelectionUnfocused { get; private set; }
        public static Color PrefabText { get; private set; }
        public static Color PrefabOverride { get; private set; }
        public static Color RowAlt { get; private set; }
        public static Color FolderFill { get; private set; }
        public static Color FolderSelected { get; private set; }

        public static GUIStyle Title { get; private set; }
        public static GUIStyle Meta { get; private set; }
        public static GUIStyle MetaRight { get; private set; }
        public static GUIStyle SectionTitle { get; private set; }
        public static GUIStyle SectionCount { get; private set; }
        public static GUIStyle ToolbarButton { get; private set; }
        public static GUIStyle ToolbarButtonActive { get; private set; }
        public static GUIStyle ActionButton { get; private set; }
        public static GUIStyle SearchField { get; private set; }
        public static GUIStyle SearchFieldBare { get; private set; }
        public static GUIStyle GaugeLabel { get; private set; }
        public static GUIStyle GaugeValue { get; private set; }
        public static GUIStyle PillLabel { get; private set; }
        public static GUIStyle ChipLabel { get; private set; }
        public static GUIStyle BoldSmall { get; private set; }
        public static GUIStyle Hint { get; private set; }
        public static GUIStyle PanelStyle { get; private set; }

        private static Texture2D _panelTexture;

        public static GUIContent GetIconSafe(string primaryName, string fallbackName = null)
        {
            if (string.IsNullOrEmpty(primaryName))
            {
                return GUIContent.none;
            }

            if (IconCache.TryGetValue(primaryName, out GUIContent cached))
            {
                return cached;
            }

            GUIContent content = null;
            bool previousLogEnabled = Debug.unityLogger.logEnabled;
            try
            {
                Debug.unityLogger.logEnabled = false;
                content = EditorGUIUtility.IconContent(primaryName);
                if ((content == null || content.image == null) && !string.IsNullOrEmpty(fallbackName))
                {
                    content = EditorGUIUtility.IconContent(fallbackName);
                }
            }
            finally
            {
                Debug.unityLogger.logEnabled = previousLogEnabled;
            }

            if (content == null)
            {
                content = GUIContent.none;
            }

            IconCache[primaryName] = content;
            return content;
        }

        public static void EnsureInit()
        {
            bool isPro = EditorGUIUtility.isProSkin;
            if (_initialized && _whiteTexture != null && _isProSkin == isPro)
            {
                return;
            }

            _isProSkin = isPro;
            ApplyThemePalette(isPro);

            if (!_reloadHooked)
            {
                AssemblyReloadEvents.beforeAssemblyReload += ResetRuntimeState;
                _reloadHooked = true;
            }

            SmoothValues.Clear();
            IconCache.Clear();

            _whiteTexture = Texture2D.whiteTexture;
            if (_fadeTextureHorizontal == null)
            {
                _fadeTextureHorizontal = CreateFadeTexture(true);
            }

            if (_fadeTextureVertical == null)
            {
                _fadeTextureVertical = CreateFadeTexture(false);
            }

            BuildStyles();
            _initialized = true;
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static void DrawRect(Rect rect, Color color)
        {
            if (rect.width <= 0f || rect.height <= 0f || color.a <= 0f)
            {
                return;
            }

            if (_whiteTexture == null)
            {
                _whiteTexture = Texture2D.whiteTexture;
            }

            Color previousColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTexture);
            GUI.color = previousColor;
        }

        public static void DrawRoundedBox(Rect rect, Color fill, Color border, int radius = 6)
        {
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }

            EnsureInit();
            int maxAllowedRadius = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(rect.width, rect.height) * 0.5f));
            int clampedRadius = Mathf.Clamp(Mathf.Min(radius, maxAllowedRadius), 1, MaxRadius);

            Color previousColor = GUI.color;

            if (fill.a > 0.001f)
            {
                GUIStyle fillStyle = GetRoundedFillStyle(clampedRadius);
                GUI.color = fill;
                GUI.Box(rect, GUIContent.none, fillStyle);
            }

            if (border.a > 0.001f)
            {
                GUIStyle borderStyle = GetRoundedBorderStyle(clampedRadius);
                GUI.color = border;
                GUI.Box(rect, GUIContent.none, borderStyle);
            }

            GUI.color = previousColor;
        }

        public static void DrawRoundedShadow(Rect rect, int radius = 6, float alpha = 0.28f)
        {
            if (rect.width <= 0f || rect.height <= 0f || alpha <= 0f)
            {
                return;
            }

            Color clear = new Color(0f, 0f, 0f, 0f);
            DrawRoundedBox(new Rect(rect.x + 1f, rect.y + 2f, rect.width, rect.height), new Color(0f, 0f, 0f, alpha), clear, radius);
            DrawRoundedBox(new Rect(rect.x, rect.y + 1f, rect.width, rect.height), new Color(0f, 0f, 0f, alpha * 0.5f), clear, radius);
        }

        public static void DrawGradient(Rect rect, Color color, bool horizontal = true, bool reverse = false)
        {
            if (rect.width <= 0f || rect.height <= 0f || color.a <= 0f)
            {
                return;
            }

            EnsureInit();
            Texture2D texture = horizontal ? _fadeTextureHorizontal : _fadeTextureVertical;
            if (texture == null)
            {
                return;
            }

            Color previousColor = GUI.color;
            GUI.color = color;
            Rect uv = horizontal
                ? (reverse ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f))
                : (reverse ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f));
            GUI.DrawTextureWithTexCoords(rect, texture, uv);
            GUI.color = previousColor;
        }

        public static void DrawBorderedBox(Rect rect, Color fill, Color border)
        {
            DrawRect(rect, fill);
            DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), border);
            DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), border);
            DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), border);
            DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), border);
        }

        public static void DrawHorizontalLine(Rect rect, Color color)
        {
            DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), color);
        }

        public static void DrawAccentStripe(Rect rect, Color color, float width = 2f)
        {
            DrawRoundedBox(new Rect(rect.x, rect.y + 2f, width + 1f, Mathf.Max(0f, rect.height - 4f)), color, Color.clear, 2);
        }

        public static bool DrawFlatButton(Rect rect, string label, bool active = false)
        {
            DrawFlatButtonBackground(rect, active);
            GUIStyle style = active ? ToolbarButtonActive : ToolbarButton;
            return GUI.Button(rect, label, style);
        }

        public static bool DrawFlatButton(Rect rect, GUIContent content, bool active = false)
        {
            DrawFlatButtonBackground(rect, active);
            GUIStyle style = active ? ToolbarButtonActive : ToolbarButton;
            return GUI.Button(rect, content, style);
        }

        public static bool DrawPrimaryButton(Rect rect, string label)
        {
            EnsureInit();
            Event currentEvent = Event.current;
            bool hovered = rect.Contains(currentEvent.mousePosition);
            if (currentEvent.type == EventType.Repaint)
            {
                Color fill = hovered ? Color.Lerp(Accent, Color.white, 0.12f) : Accent;
                Color border = hovered ? Color.Lerp(Accent, Color.white, 0.28f) : AccentSoft;
                DrawRoundedBox(rect, fill, border, 3);
            }

            return GUI.Button(rect, label, _primaryButtonStyle);
        }

        public static bool DrawChipButton(Rect rect, string label, bool active, Color accent)
        {
            EnsureInit();
            Event currentEvent = Event.current;
            bool hovered = rect.Contains(currentEvent.mousePosition);
            if (currentEvent.type == EventType.Repaint)
            {
                Color fill;
                Color border;
                if (active)
                {
                    fill = new Color(accent.r * 0.28f, accent.g * 0.28f, accent.b * 0.28f, 1f);
                    border = accent;
                }
                else
                {
                    fill = hovered ? SurfaceHover : SurfaceHeader;
                    border = hovered ? BorderBright : Border;
                }

                DrawRoundedBox(rect, fill, border, 3);
            }

            Color textColor = active ? Color.Lerp(accent, Color.white, 0.25f) : (hovered ? TextPrimary : TextSecondary);
            _chipButtonStyle.normal.textColor = textColor;
            _chipButtonStyle.hover.textColor = textColor;
            _chipButtonStyle.active.textColor = textColor;
            return GUI.Button(rect, label, _chipButtonStyle);
        }

        public static void DrawPill(Rect rect, string text, Color tint)
        {
            EnsureInit();
            int radius = Mathf.Min(5, Mathf.FloorToInt(rect.height * 0.5f));
            Color fill = new Color(tint.r * 0.28f, tint.g * 0.28f, tint.b * 0.28f, 0.95f);
            DrawRoundedBox(rect, fill, new Color(tint.r, tint.g, tint.b, 0.75f), radius);
            Color previousTextColor = PillLabel.normal.textColor;
            PillLabel.normal.textColor = Color.Lerp(tint, Color.white, 0.45f);
            GUI.Label(rect, text, PillLabel);
            PillLabel.normal.textColor = previousTextColor;
        }

        public static float SmoothValue(string key, float target, float speed = 10f)
        {
            double now = EditorApplication.timeSinceStartup;
            if (!SmoothValues.TryGetValue(key, out SmoothState state))
            {
                if (SmoothValues.Count > 128)
                {
                    SmoothValues.Clear();
                }

                state = new SmoothState { Value = target, Target = target, LastTime = now };
                SmoothValues[key] = state;
                return target;
            }

            state.Target = target;
            float deltaTime = (float)(now - state.LastTime);
            if (deltaTime > 0.0001f)
            {
                state.LastTime = now;
                if (deltaTime > 0.25f)
                {
                    deltaTime = 0.25f;
                }

                float factor = 1f - Mathf.Exp(-speed * deltaTime);
                if (Mathf.Abs(target - state.Value) < 0.0005f)
                {
                    state.Value = target;
                }
                else
                {
                    state.Value = Mathf.Lerp(state.Value, target, factor);
                }
            }

            return state.Value;
        }

        public static void DrawGaugeBar(string label, float normalized, string valueText, Color fillColor, string smoothKey = null)
        {
            EnsureInit();
            Rect row = GUILayoutUtility.GetRect(0f, 20f, GUILayout.ExpandWidth(true));
            Rect labelRect = new Rect(row.x, row.y, 88f, row.height);
            Rect valueRect = new Rect(row.xMax - 52f, row.y, 52f, row.height);
            Rect barRect = new Rect(labelRect.xMax + 4f, row.y + (row.height - 6f) * 0.5f, Mathf.Max(20f, valueRect.x - labelRect.xMax - 12f), 6f);

            float target = Mathf.Clamp01(normalized);
            float shown = string.IsNullOrEmpty(smoothKey) ? target : Mathf.Clamp01(SmoothValue(smoothKey, target, 9f));

            GUI.Label(labelRect, label, GaugeLabel);
            DrawRoundedBox(barRect, Track, Border, 3);

            float fillWidth = barRect.width * shown;
            if (Event.current.type == EventType.Repaint)
            {
                if (fillWidth > 1f)
                {
                    float minWidth = Mathf.Min(6f, barRect.height);
                    Rect fillRect = new Rect(barRect.x, barRect.y, Mathf.Max(minWidth, fillWidth), barRect.height);
                    DrawRoundedBox(fillRect, fillColor, Color.clear, 3);
                    if (fillWidth > 6f)
                    {
                        DrawRect(new Rect(barRect.x + 3f, barRect.y + 1f, Mathf.Max(0f, fillWidth - 6f), 1f), new Color(1f, 1f, 1f, 0.22f));
                    }
                }

                DrawRect(new Rect(barRect.xMax - 1f, barRect.y - 1f, 1f, barRect.height + 2f), WithAlpha(TextMuted, 0.55f));
            }

            GUI.Label(valueRect, valueText, GaugeValue);
        }

        public static string DrawSearchField(Rect rect, string text, string placeholder)
        {
            EnsureInit();
            bool hovered = rect.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.Repaint)
            {
                DrawRoundedBox(rect, Track, hovered ? BorderBright : Border, 3);
            }

            if (string.IsNullOrEmpty(text) && Event.current.type == EventType.Repaint)
            {
                GUI.Label(new Rect(rect.x + 8f, rect.y, rect.width - 14f, rect.height), placeholder, Meta);
            }

            return GUI.TextField(new Rect(rect.x + 4f, rect.y + 1f, rect.width - 8f, rect.height - 2f), text, SearchFieldBare);
        }

        public static bool GetFoldout(string key, bool defaultOpen)
        {
            return SessionState.GetBool(key, defaultOpen);
        }

        public static void SetFoldout(string key, bool open)
        {
            SessionState.SetBool(key, open);
        }

        private static void ApplyThemePalette(bool isPro)
        {
            if (isPro)
            {
                Surface = new Color32(56, 56, 56, 255);
                SurfaceCard = new Color32(62, 62, 62, 255);
                SurfaceHeader = new Color32(51, 51, 51, 255);
                SurfaceHover = new Color32(70, 70, 70, 255);
                SurfaceRaised = new Color32(88, 88, 88, 255);
                Border = new Color32(35, 35, 35, 255);
                BorderBright = new Color32(78, 78, 78, 255);
                Track = new Color32(42, 42, 42, 255);

                TextPrimary = new Color32(210, 210, 210, 255);
                TextSecondary = new Color32(168, 168, 168, 255);
                TextMuted = new Color32(128, 128, 128, 255);

                Accent = new Color32(58, 114, 176, 255);
                AccentSoft = new Color32(44, 93, 135, 255);
                AccentFaint = new Color32(45, 69, 92, 255);
                WarnDot = new Color32(224, 168, 60, 255);
                StatusOk = new Color32(91, 184, 122, 255);
                StatusHot = new Color32(217, 91, 91, 255);
                Info = new Color32(76, 166, 255, 255);

                SelectionFill = new Color32(44, 93, 135, 255);
                SelectionUnfocused = new Color32(77, 77, 77, 255);
                PrefabText = new Color32(125, 184, 255, 255);
                PrefabOverride = new Color32(76, 166, 255, 255);
                RowAlt = new Color(1f, 1f, 1f, 0.024f);
                FolderFill = new Color32(50, 50, 50, 255);
                FolderSelected = new Color32(44, 93, 135, 255);
            }
            else
            {
                Surface = new Color32(200, 200, 200, 255);
                SurfaceCard = new Color32(210, 210, 210, 255);
                SurfaceHeader = new Color32(189, 189, 189, 255);
                SurfaceHover = new Color32(184, 184, 184, 255);
                SurfaceRaised = new Color32(222, 222, 222, 255);
                Border = new Color32(153, 153, 153, 255);
                BorderBright = new Color32(128, 128, 128, 255);
                Track = new Color32(228, 228, 228, 255);

                TextPrimary = new Color32(9, 9, 9, 255);
                TextSecondary = new Color32(56, 56, 56, 255);
                TextMuted = new Color32(96, 96, 96, 255);

                Accent = new Color32(58, 114, 176, 255);
                AccentSoft = new Color32(58, 114, 176, 255);
                AccentFaint = new Color32(180, 204, 228, 255);
                WarnDot = new Color32(196, 132, 20, 255);
                StatusOk = new Color32(42, 138, 74, 255);
                StatusHot = new Color32(196, 54, 54, 255);
                Info = new Color32(0, 102, 204, 255);

                SelectionFill = new Color32(58, 114, 176, 255);
                SelectionUnfocused = new Color32(174, 174, 174, 255);
                PrefabText = new Color32(26, 95, 168, 255);
                PrefabOverride = new Color32(0, 102, 204, 255);
                RowAlt = new Color(0f, 0f, 0f, 0.03f);
                FolderFill = new Color32(194, 194, 194, 255);
                FolderSelected = new Color32(58, 114, 176, 255);
            }
        }

        private static void BuildStyles()
        {
            Title = new GUIStyle(EditorStyles.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Clip
            };
            Title.normal.textColor = TextPrimary;

            Meta = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Clip
            };
            Meta.normal.textColor = TextMuted;

            MetaRight = new GUIStyle(Meta)
            {
                alignment = TextAnchor.MiddleRight
            };

            SectionTitle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Clip
            };
            SectionTitle.normal.textColor = TextPrimary;

            SectionCount = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleRight,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            SectionCount.normal.textColor = TextMuted;

            ToolbarButton = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(6, 6, 2, 2),
                margin = new RectOffset(0, 0, 0, 0),
                fixedHeight = 20,
                clipping = TextClipping.Clip
            };
            ToolbarButton.normal.textColor = TextSecondary;
            ToolbarButton.hover.textColor = TextPrimary;
            ToolbarButton.active.textColor = TextPrimary;

            ToolbarButtonActive = new GUIStyle(ToolbarButton);
            ToolbarButtonActive.normal.textColor = Color.white;
            ToolbarButtonActive.hover.textColor = Color.white;
            ToolbarButtonActive.active.textColor = Color.white;

            ActionButton = new GUIStyle(ToolbarButton)
            {
                fontSize = 11,
                fixedHeight = 22
            };
            ActionButton.normal.textColor = TextPrimary;

            SearchField = new GUIStyle(EditorStyles.textField)
            {
                fontSize = 11,
                fixedHeight = 20,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(6, 6, 2, 2)
            };
            SearchField.normal.textColor = TextPrimary;

            SearchFieldBare = new GUIStyle(EditorStyles.textField)
            {
                fontSize = 11,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(4, 4, 2, 2),
                border = new RectOffset(0, 0, 0, 0)
            };
            SearchFieldBare.normal.background = null;
            SearchFieldBare.focused.background = null;
            SearchFieldBare.active.background = null;
            SearchFieldBare.hover.background = null;
            SearchFieldBare.normal.textColor = TextPrimary;
            SearchFieldBare.focused.textColor = TextPrimary;

            GaugeLabel = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            GaugeLabel.normal.textColor = TextSecondary;

            GaugeValue = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Clip
            };
            GaugeValue.normal.textColor = TextPrimary;

            PillLabel = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Clip
            };
            PillLabel.normal.textColor = TextPrimary;

            ChipLabel = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(4, 4, 1, 1),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Clip
            };
            ChipLabel.normal.textColor = TextSecondary;

            BoldSmall = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            BoldSmall.normal.textColor = TextPrimary;

            Hint = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            Hint.normal.textColor = TextMuted;

            _primaryButtonStyle = new GUIStyle(ToolbarButton)
            {
                fontStyle = FontStyle.Bold
            };
            _primaryButtonStyle.normal.textColor = Color.white;
            _primaryButtonStyle.hover.textColor = Color.white;
            _primaryButtonStyle.active.textColor = Color.white;

            _chipButtonStyle = new GUIStyle(ChipLabel);

            if (_panelTexture != null)
            {
                Object.DestroyImmediate(_panelTexture);
                _panelTexture = null;
            }

            _panelTexture = CreateCardTexture(3, SurfaceCard, Border);
            PanelStyle = new GUIStyle
            {
                border = new RectOffset(5, 5, 5, 5),
                padding = new RectOffset(6, 6, 5, 5),
                margin = new RectOffset(0, 0, 0, 0),
                stretchWidth = true,
                stretchHeight = false
            };
            PanelStyle.normal.background = _panelTexture;
        }

        private static void ResetRuntimeState()
        {
            SmoothValues.Clear();
            IconCache.Clear();

            for (int index = 0; index < RoundedFillStyles.Length; index++)
            {
                RoundedFillStyles[index] = null;
                RoundedBorderStyles[index] = null;
            }

            for (int index = 0; index < GeneratedTextures.Count; index++)
            {
                if (GeneratedTextures[index] != null)
                {
                    Object.DestroyImmediate(GeneratedTextures[index]);
                }
            }

            if (_panelTexture != null)
            {
                Object.DestroyImmediate(_panelTexture);
                _panelTexture = null;
            }

            GeneratedTextures.Clear();
            _whiteTexture = null;
            _fadeTextureHorizontal = null;
            _fadeTextureVertical = null;
            _initialized = false;
        }

        private static Texture2D CreateFadeTexture(bool horizontal)
        {
            const int size = 64;
            Texture2D texture = horizontal
                ? new Texture2D(size, 1, TextureFormat.RGBA32, false)
                : new Texture2D(1, size, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size];
            for (int index = 0; index < size; index++)
            {
                float normalized = index / (float)(size - 1);
                float alpha = normalized * normalized * (3f - 2f * normalized);
                pixels[index] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            GeneratedTextures.Add(texture);
            return texture;
        }

        private static float RoundedBoxSdf(float pointX, float pointY, float halfWidth, float halfHeight, float radius)
        {
            float queryX = Mathf.Abs(pointX) - halfWidth + radius;
            float queryY = Mathf.Abs(pointY) - halfHeight + radius;
            float outside = Mathf.Sqrt(Mathf.Max(queryX, 0f) * Mathf.Max(queryX, 0f) + Mathf.Max(queryY, 0f) * Mathf.Max(queryY, 0f));
            float inside = Mathf.Min(Mathf.Max(queryX, queryY), 0f);
            return outside + inside - radius;
        }

        private static Texture2D CreateCardTexture(int radius, Color fill, Color border)
        {
            int size = radius * 2 + 6;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f - 0.5f;

            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    float pointX = column + 0.5f - size * 0.5f;
                    float pointY = row + 0.5f - size * 0.5f;
                    float signedDistance = RoundedBoxSdf(pointX, pointY, half, half, radius);
                    float outerAlpha = Mathf.Clamp01(0.5f - signedDistance);
                    float innerAlpha = Mathf.Clamp01(0.5f - (signedDistance + 1f));
                    float fillAlpha = innerAlpha * fill.a;
                    float borderAlpha = Mathf.Max(0f, outerAlpha - innerAlpha) * border.a;
                    float outAlpha = Mathf.Clamp01(fillAlpha + borderAlpha);
                    Color pixelColor;
                    if (outAlpha <= 0.0001f)
                    {
                        pixelColor = new Color(fill.r, fill.g, fill.b, 0f);
                    }
                    else
                    {
                        pixelColor = new Color(
                            (border.r * borderAlpha + fill.r * fillAlpha) / outAlpha,
                            (border.g * borderAlpha + fill.g * fillAlpha) / outAlpha,
                            (border.b * borderAlpha + fill.b * fillAlpha) / outAlpha,
                            outAlpha);
                    }

                    pixels[row * size + column] = pixelColor;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D CreateWhiteRoundedTexture(int radius, bool borderOnly)
        {
            int size = radius * 2 + 6;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f - 0.5f;

            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    float pointX = column + 0.5f - size * 0.5f;
                    float pointY = row + 0.5f - size * 0.5f;
                    float signedDistance = RoundedBoxSdf(pointX, pointY, half, half, radius);
                    float outerAlpha = Mathf.Clamp01(0.5f - signedDistance);
                    float innerAlpha = Mathf.Clamp01(0.5f - (signedDistance + 1f));
                    float alpha = borderOnly ? Mathf.Max(0f, outerAlpha - innerAlpha) : outerAlpha;
                    byte alphaByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[row * size + column] = new Color32(255, 255, 255, alphaByte);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            GeneratedTextures.Add(texture);
            return texture;
        }

        private static GUIStyle GetRoundedFillStyle(int radius)
        {
            GUIStyle style = RoundedFillStyles[radius];
            if (style != null && style.normal.background != null)
            {
                return style;
            }

            Texture2D texture = CreateWhiteRoundedTexture(radius, false);
            int slice = radius + 2;
            style = new GUIStyle
            {
                border = new RectOffset(slice, slice, slice, slice),
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                stretchWidth = true,
                stretchHeight = true
            };
            style.normal.background = texture;
            RoundedFillStyles[radius] = style;
            return style;
        }

        private static GUIStyle GetRoundedBorderStyle(int radius)
        {
            GUIStyle style = RoundedBorderStyles[radius];
            if (style != null && style.normal.background != null)
            {
                return style;
            }

            Texture2D texture = CreateWhiteRoundedTexture(radius, true);
            int slice = radius + 2;
            style = new GUIStyle
            {
                border = new RectOffset(slice, slice, slice, slice),
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                stretchWidth = true,
                stretchHeight = true
            };
            style.normal.background = texture;
            RoundedBorderStyles[radius] = style;
            return style;
        }

        private static void DrawFlatButtonBackground(Rect rect, bool active)
        {
            EnsureInit();
            Event currentEvent = Event.current;
            bool hovered = rect.Contains(currentEvent.mousePosition);
            if (currentEvent.type != EventType.Repaint)
            {
                return;
            }

            Color fill = active ? AccentSoft : SurfaceCard;
            Color border = active ? Accent : Border;
            if (hovered)
            {
                fill = active ? Color.Lerp(Accent, Color.white, 0.10f) : SurfaceHover;
                border = active ? Accent : BorderBright;
            }

            DrawRoundedBox(rect, fill, border, 3);
            if (hovered && !active)
            {
                DrawGradient(new Rect(rect.x + 1f, rect.y + 1f, rect.width * 0.5f, rect.height - 2f), new Color(1f, 1f, 1f, 0.03f));
            }
        }
    }
}
