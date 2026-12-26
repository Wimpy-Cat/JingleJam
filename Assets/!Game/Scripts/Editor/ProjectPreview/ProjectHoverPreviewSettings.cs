using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.ProjectPreview
{
    internal static class ProjectHoverPreviewSettings
    {
        private const string Prefix = "EditorTools.ProjectHoverPreview.";
        private const string EnabledKey = Prefix + "Enabled";
        private const string HoverDelayKey = Prefix + "HoverDelay";
        private const string RotationSpeedKey = Prefix + "RotationSpeed";
        private const string AutoPlayAnimationsKey = Prefix + "AutoPlayAnimations";
        private const string AutoPlayVfxKey = Prefix + "AutoPlayVfx";
        private const string AutoPlayAudioKey = Prefix + "AutoPlayAudio";
        private const string ShowParametersKey = Prefix + "ShowParameters";
        private const string PopupWidthKey = Prefix + "PopupWidth";

        private static bool _loaded;
        private static bool _enabled = true;
        private static float _hoverDelaySeconds = 0.28f;
        private static float _rotationSpeedDegrees = 38f;
        private static bool _autoPlayAnimations = true;
        private static bool _autoPlayVfx = true;
        private static bool _autoPlayAudio = true;
        private static bool _showParameters = true;
        private static float _popupWidth = 320f;

        public static bool Enabled
        {
            get
            {
                EnsureLoaded();
                return _enabled;
            }
            set
            {
                EnsureLoaded();
                if (_enabled == value)
                {
                    return;
                }

                _enabled = value;
                EditorPrefs.SetBool(EnabledKey, value);
                if (!value)
                {
                    ProjectHoverPreviewPopup.HideNow();
                }
            }
        }

        public static float HoverDelaySeconds
        {
            get
            {
                EnsureLoaded();
                return _hoverDelaySeconds;
            }
            set
            {
                EnsureLoaded();
                float clamped = Mathf.Clamp(value, 0.05f, 1.5f);
                _hoverDelaySeconds = clamped;
                EditorPrefs.SetFloat(HoverDelayKey, clamped);
            }
        }

        public static float RotationSpeedDegrees
        {
            get
            {
                EnsureLoaded();
                return _rotationSpeedDegrees;
            }
            set
            {
                EnsureLoaded();
                float clamped = Mathf.Clamp(value, 0f, 180f);
                _rotationSpeedDegrees = clamped;
                EditorPrefs.SetFloat(RotationSpeedKey, clamped);
            }
        }

        public static bool AutoPlayAnimations
        {
            get
            {
                EnsureLoaded();
                return _autoPlayAnimations;
            }
            set
            {
                EnsureLoaded();
                _autoPlayAnimations = value;
                EditorPrefs.SetBool(AutoPlayAnimationsKey, value);
            }
        }

        public static bool AutoPlayVfx
        {
            get
            {
                EnsureLoaded();
                return _autoPlayVfx;
            }
            set
            {
                EnsureLoaded();
                _autoPlayVfx = value;
                EditorPrefs.SetBool(AutoPlayVfxKey, value);
            }
        }

        public static bool AutoPlayAudio
        {
            get
            {
                EnsureLoaded();
                return _autoPlayAudio;
            }
            set
            {
                EnsureLoaded();
                _autoPlayAudio = value;
                EditorPrefs.SetBool(AutoPlayAudioKey, value);
            }
        }

        public static bool ShowParameters
        {
            get
            {
                EnsureLoaded();
                return _showParameters;
            }
            set
            {
                EnsureLoaded();
                _showParameters = value;
                EditorPrefs.SetBool(ShowParametersKey, value);
            }
        }

        public static float PopupWidth
        {
            get
            {
                EnsureLoaded();
                return _popupWidth;
            }
            set
            {
                EnsureLoaded();
                float clamped = Mathf.Clamp(value, 260f, 460f);
                _popupWidth = clamped;
                EditorPrefs.SetFloat(PopupWidthKey, clamped);
            }
        }

        [MenuItem("Tools/Project Hover Preview/Enabled", false, 40)]
        private static void ToggleEnabledMenu()
        {
            Enabled = !Enabled;
        }

        [MenuItem("Tools/Project Hover Preview/Enabled", true)]
        private static bool ValidateToggleEnabledMenu()
        {
            Menu.SetChecked("Tools/Project Hover Preview/Enabled", Enabled);
            return true;
        }

        [MenuItem("Tools/Project Hover Preview/Settings...", false, 41)]
        private static void OpenSettingsMenu()
        {
            ProjectHoverPreviewSettingsWindow.Open(false);
        }

        [MenuItem("Tools/Project Hover Preview/Help & Guide", false, 42)]
        private static void OpenHelpMenu()
        {
            ProjectHoverPreviewSettingsWindow.Open(true);
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
            _enabled = EditorPrefs.GetBool(EnabledKey, true);
            _hoverDelaySeconds = Mathf.Clamp(EditorPrefs.GetFloat(HoverDelayKey, 0.28f), 0.05f, 1.5f);
            _rotationSpeedDegrees = Mathf.Clamp(EditorPrefs.GetFloat(RotationSpeedKey, 38f), 0f, 180f);
            _autoPlayAnimations = EditorPrefs.GetBool(AutoPlayAnimationsKey, true);
            _autoPlayVfx = EditorPrefs.GetBool(AutoPlayVfxKey, true);
            _autoPlayAudio = EditorPrefs.GetBool(AutoPlayAudioKey, true);
            _showParameters = EditorPrefs.GetBool(ShowParametersKey, true);
            _popupWidth = Mathf.Clamp(EditorPrefs.GetFloat(PopupWidthKey, 320f), 260f, 460f);
        }
    }

    internal sealed class ProjectHoverPreviewSettingsWindow : EditorWindow
    {
        private int _selectedTab;
        private Vector2 _helpScroll;

        public static void Open(bool openHelpTab = false)
        {
            ProjectHoverPreviewSettingsWindow window = GetWindow<ProjectHoverPreviewSettingsWindow>(true, "Project Hover Preview");
            window.minSize = new Vector2(360f, 280f);
            window.maxSize = new Vector2(560f, 520f);
            window._selectedTab = openHelpTab ? 1 : 0;
            window.ShowUtility();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            _selectedTab = GUILayout.Toolbar(_selectedTab, new[] { "Настройки", "Справка и инструкция" });
            EditorGUILayout.Space(6f);

            if (_selectedTab == 0)
            {
                DrawSettingsTab();
            }
            else
            {
                DrawHelpTab();
            }
        }

        private void DrawSettingsTab()
        {
            ProjectHoverPreviewSettings.Enabled = EditorGUILayout.Toggle("Enable Hover Preview", ProjectHoverPreviewSettings.Enabled);
            ProjectHoverPreviewSettings.HoverDelaySeconds = EditorGUILayout.Slider("Hover Delay (sec)", ProjectHoverPreviewSettings.HoverDelaySeconds, 0.05f, 1.5f);
            ProjectHoverPreviewSettings.RotationSpeedDegrees = EditorGUILayout.Slider("Auto-Rotate Speed (deg/s)", ProjectHoverPreviewSettings.RotationSpeedDegrees, 0f, 180f);
            ProjectHoverPreviewSettings.PopupWidth = EditorGUILayout.Slider("Popup Width (px)", ProjectHoverPreviewSettings.PopupWidth, 260f, 460f);
            ProjectHoverPreviewSettings.AutoPlayAnimations = EditorGUILayout.Toggle("Auto-Play Model Animations", ProjectHoverPreviewSettings.AutoPlayAnimations);
            ProjectHoverPreviewSettings.AutoPlayVfx = EditorGUILayout.Toggle("Auto-Play VFX Particles", ProjectHoverPreviewSettings.AutoPlayVfx);
            ProjectHoverPreviewSettings.AutoPlayAudio = EditorGUILayout.Toggle("Auto-Play Audio Clips", ProjectHoverPreviewSettings.AutoPlayAudio);
            ProjectHoverPreviewSettings.ShowParameters = EditorGUILayout.Toggle("Show Material & Asset Details", ProjectHoverPreviewSettings.ShowParameters);
        }

        private void DrawHelpTab()
        {
            _helpScroll = EditorGUILayout.BeginScrollView(_helpScroll);

            EditorGUILayout.LabelField("Project Hover Preview — Справка", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Инструмент показывает интерактивное окно предпросмотра при наведении курсора на ассеты в окне Project. " +
                "3D-объекты автоматически вращаются вокруг оси Y, а при переводе курсора внутрь окна оно остаётся открытым для управления параметрами.",
                MessageType.Info);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Как пользоваться:", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "1. Наведите курсор на ассет в окне Project и задержите его на заданное время.\n" +
                "2. Переведите курсор внутрь всплывающего окна, чтобы менять параметры.\n" +
                "3. Нажмите кнопку P (Pin) или перетащите окно за шапку, чтобы закрепить его.\n" +
                "4. ЛКМ в 3D-окне — вращение камеры, колесо мыши — зум, двойной клик — сброс.\n" +
                "5. Esc или кнопка × закрывает окно.",
                EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Поддерживаемые типы и возможности:", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "• 3D-модели (.fbx, .obj, .glb и др.): автовращение, встроенные клипы анимаций (< / меню / >), Play/Pause, скраббер времени, скорость 0.5x/1x/2x, Import Settings (Scale, Read/Write, Colliders).\n" +
                "• VFX-префабы (ParticleSystem): живая симуляция частиц, Play/Pause, Restart, скорость и счётчик активных частиц.\n" +
                "• Префабы: автовращение 3D-рендера, статистика вершин/треугольников/материалов, раскрывающийся список компонентов (Root/Child).\n" +
                "• Материалы (.mat): выбор примитива (Sphere/Cube/Cylinder/Quad), редактирование Color/HDR, Range, Float, Texture, Vector, GPU Instancing и RenderQueue с Undo.\n" +
                "• Текстуры: просмотр RGB/Alpha, размер в RAM, быстрая смена Type, Max Size, Filter, MipMaps, Read/Write + Apply.\n" +
                "• Аудио (.wav, .mp3, .ogg и др.): автопроигрывание при наведении, Loop, прогресс-бар, быстрая смена Load Type, Quality, Force To Mono + Apply.",
                EditorStyles.wordWrappedLabel);

            EditorGUILayout.EndScrollView();
        }
    }
}
