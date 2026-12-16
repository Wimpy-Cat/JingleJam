using System;
using System.Collections.Generic;
using CoopGame.Editor.Core;

namespace CoopGame.Editor.SceneNaming
{
    public enum SceneObjectCategory
    {
        Canvas,
        Timeline,
        Light,
        Camera,
        Volume,
        AudioSource,
        ParticleSystem,
        Trigger,
        ColliderBarrier,
        Probe,
        GroupContainer,
        PrefabInstance
    }

    public sealed class SceneRuleDefinition
    {
        public SceneObjectCategory Category { get; }
        public string DisplayName { get; }
        public string Prefix { get; }
        public string Description { get; }
        public string Examples { get; }

        public SceneRuleDefinition(
            SceneObjectCategory category,
            string displayName,
            string prefix,
            string description,
            string examples)
        {
            Category = category;
            DisplayName = displayName;
            Prefix = prefix;
            Description = description;
            Examples = examples;
        }
    }

    public static class SceneNamingRules
    {
        private static readonly HashSet<string> LegacySceneTokens = new HashSet<string>(StringComparer.Ordinal)
        {
            "canvas", "cnv",
            "timeline", "director", "tl",
            "light", "lgt",
            "camera", "cam", "vcam",
            "volume", "vol",
            "audiosource", "audio", "aud",
            "particle", "particles", "particlesystem", "vfx",
            "trigger", "trg",
            "collider", "collision", "col",
            "probe", "prb",
            "group", "grp", "folder", "container",
            "prefab", "pf"
        };

        public static readonly SceneRuleDefinition[] AllRules =
        {
            new SceneRuleDefinition(
                SceneObjectCategory.Canvas,
                "Canvas (UI)",
                "cnv_",
                "Корневые UI Canvas на сцене.",
                "cnv_hud, cnv_main_menu, cnv_pause"),
            new SceneRuleDefinition(
                SceneObjectCategory.Timeline,
                "Timeline",
                "tl_",
                "Объекты с PlayableDirector для катсцен и секвенций.",
                "tl_intro_cutscene, tl_door_open"),
            new SceneRuleDefinition(
                SceneObjectCategory.Light,
                "Light (Свет)",
                "lgt_",
                "Источники света (+ рекомендуемый суффикс _dir, _pnt, _spt, _area).",
                "lgt_sun_dir, lgt_hall_01_pnt"),
            new SceneRuleDefinition(
                SceneObjectCategory.Camera,
                "Camera",
                "cam_",
                "Обычные Camera и виртуальные CinemachineCamera.",
                "cam_main, cam_cutscene_01"),
            new SceneRuleDefinition(
                SceneObjectCategory.Volume,
                "Volume (URP)",
                "vol_",
                "Локальные Box Volume и Global Volume на сцене (не из префаба).",
                "vol_main_global, vol_hall_box"),
            new SceneRuleDefinition(
                SceneObjectCategory.AudioSource,
                "AudioSource",
                "aud_",
                "Точечные и фоновые источники звука на сцене.",
                "aud_ambient_wind, aud_generator_01"),
            new SceneRuleDefinition(
                SceneObjectCategory.ParticleSystem,
                "VFX / Particles",
                "vfx_",
                "Системы частиц и визуальные эффекты на сцене.",
                "vfx_dust_motes, vfx_fire_torch"),
            new SceneRuleDefinition(
                SceneObjectCategory.Trigger,
                "Trigger",
                "trg_",
                "Невидимые зоны-триггеры (Collider с isTrigger = true без Renderer).",
                "trg_cutscene_enter, trg_damage_zone"),
            new SceneRuleDefinition(
                SceneObjectCategory.ColliderBarrier,
                "Invisible Collider",
                "col_",
                "Невидимые физические барьеры (Collider без Renderer).",
                "col_wall_bounds_01"),
            new SceneRuleDefinition(
                SceneObjectCategory.Probe,
                "Probe (Refl/Light)",
                "prb_",
                "ReflectionProbe и LightProbeGroup.",
                "prb_hall_refl, prb_office_light"),
            new SceneRuleDefinition(
                SceneObjectCategory.GroupContainer,
                "Group / Папка",
                "grp_",
                "Пустые объекты-контейнеры в Hierarchy для группировки.",
                "grp_lights, grp_props_hall"),
            new SceneRuleDefinition(
                SceneObjectCategory.PrefabInstance,
                "Prefab на сцене",
                "pf_",
                "Корневые инстансы префабов (также разрешено pf_vol_).",
                "pf_crate_wood_01, pf_vol_hall")
        };

        private static readonly Dictionary<SceneObjectCategory, SceneRuleDefinition> RuleByCategory;
        private static readonly string[] PrefixesByLengthDesc;

        static SceneNamingRules()
        {
            RuleByCategory = new Dictionary<SceneObjectCategory, SceneRuleDefinition>(AllRules.Length);
            var prefixes = new List<string>(AllRules.Length + 1) { "pf_vol_" };

            for (int i = 0; i < AllRules.Length; i++)
            {
                RuleByCategory[AllRules[i].Category] = AllRules[i];
                prefixes.Add(AllRules[i].Prefix);
            }

            prefixes.Sort((a, b) => b.Length.CompareTo(a.Length));
            PrefixesByLengthDesc = prefixes.ToArray();
        }

        public static SceneRuleDefinition GetRule(SceneObjectCategory category)
        {
            return RuleByCategory.TryGetValue(category, out SceneRuleDefinition rule)
                ? rule
                : AllRules[0];
        }

        public static string GetPrefix(SceneObjectCategory category)
        {
            return GetRule(category).Prefix;
        }

        public static bool ValidateName(
            string objectName,
            SceneObjectCategory category,
            out string errorReason)
        {
            if (string.IsNullOrWhiteSpace(objectName))
            {
                errorReason = "Пустое имя объекта";
                return false;
            }

            string expectedPrefix = GetPrefix(category);
            var issues = new List<string>(4);

            SnakeCaseUtility.CollectSnakeCaseIssues(objectName, issues);

            bool hasValidPrefix = category == SceneObjectCategory.PrefabInstance
                ? (objectName.StartsWith("pf_", StringComparison.Ordinal) ||
                   objectName.StartsWith("pf_vol_", StringComparison.Ordinal))
                : objectName.StartsWith(expectedPrefix, StringComparison.Ordinal);

            if (!hasValidPrefix)
            {
                issues.Insert(0, $"нет префикса {expectedPrefix}");
            }
            else if (objectName.Length <= expectedPrefix.Length)
            {
                issues.Add("нет названия после префикса");
            }

            if (issues.Count > 0)
            {
                errorReason = string.Join("; ", issues);
                return false;
            }

            errorReason = string.Empty;
            return true;
        }

        public static string SuggestName(
            string currentName,
            SceneObjectCategory category,
            string roleSuffixHint = "")
        {
            string prefix = GetPrefix(category);
            if (category == SceneObjectCategory.PrefabInstance &&
                currentName != null &&
                currentName.StartsWith("pf_vol_", StringComparison.OrdinalIgnoreCase))
            {
                prefix = "pf_vol_";
            }

            string working = SnakeCaseUtility.StripDuplicateNumberSuffix(
                currentName ?? string.Empty,
                out int dupIdx);
            working = StripKnownPrefix(working);

            List<string> tokens = SnakeCaseUtility.TokenizeToSnakeParts(working);
            var cleaned = new List<string>(tokens.Count + 2);

            for (int i = 0; i < tokens.Count; i++)
            {
                string t = tokens[i];
                if (IsLegacyTokenToStrip(t, category, tokens.Count))
                {
                    continue;
                }

                cleaned.Add(t);
            }

            if (cleaned.Count == 0)
            {
                cleaned.Add(GetFallbackBody(category));
            }

            if (dupIdx > 0)
            {
                cleaned.Add(dupIdx.ToString("D2"));
            }

            SnakeCaseUtility.PadTrailingSingleDigit(cleaned);

            string result = prefix + string.Join("_", cleaned);

            if (!string.IsNullOrEmpty(roleSuffixHint) &&
                !result.EndsWith(roleSuffixHint, StringComparison.Ordinal))
            {
                result += roleSuffixHint;
            }

            return result;
        }

        private static string StripKnownPrefix(string name)
        {
            string lower = name.ToLowerInvariant();
            for (int i = 0; i < PrefixesByLengthDesc.Length; i++)
            {
                string p = PrefixesByLengthDesc[i];
                if (lower.StartsWith(p, StringComparison.Ordinal))
                {
                    return name.Substring(p.Length);
                }
            }

            return name;
        }

        private static bool IsLegacyTokenToStrip(string token, SceneObjectCategory category, int totalTokens)
        {
            // Keep "main" (cam_main), "sun", "hud", etc., and keep descriptive word if it's the ONLY token
            if (totalTokens <= 1)
            {
                return false;
            }

            if (token == "light" && category == SceneObjectCategory.Light) return true;
            if (token == "camera" && category == SceneObjectCategory.Camera) return true;
            if (token == "canvas" && category == SceneObjectCategory.Canvas) return true;
            if (token == "volume" && category == SceneObjectCategory.Volume) return true;
            if (token == "timeline" && category == SceneObjectCategory.Timeline) return true;
            if (token == "group" && category == SceneObjectCategory.GroupContainer) return true;
            if (token == "prefab" && category == SceneObjectCategory.PrefabInstance) return true;

            return LegacySceneTokens.Contains(token) && token != "box" && token != "global";
        }

        private static string GetFallbackBody(SceneObjectCategory category)
        {
            return category switch
            {
                SceneObjectCategory.Canvas => "main",
                SceneObjectCategory.Timeline => "cutscene",
                SceneObjectCategory.Light => "light",
                SceneObjectCategory.Camera => "main",
                SceneObjectCategory.Volume => "volume",
                SceneObjectCategory.AudioSource => "source",
                SceneObjectCategory.ParticleSystem => "particles",
                SceneObjectCategory.Trigger => "zone",
                SceneObjectCategory.ColliderBarrier => "barrier",
                SceneObjectCategory.Probe => "probe",
                SceneObjectCategory.GroupContainer => "group",
                _ => "object"
            };
        }
    }
}
