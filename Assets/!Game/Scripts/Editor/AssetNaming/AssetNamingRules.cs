using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using CoopGame.Editor.Core;

namespace CoopGame.Editor.AssetNaming
{
    public enum AssetCategory
    {
        Model,
        Collision,
        Prefab,
        BoxVolumePrefab,
        Texture,
        Material,
        Sound,
        Music,
        Atlas,
        Sprite,
        Font,
        Data,
        VolumeProfile,
        Timeline,
        Scene
    }

    public sealed class NamingRuleDefinition
    {
        public AssetCategory Category { get; }
        public string DisplayName { get; }
        public string Prefix { get; }
        public string Description { get; }
        public string Examples { get; }

        public NamingRuleDefinition(
            AssetCategory category,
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

    public sealed class SuffixDefinition
    {
        public string Suffix { get; }
        public string Meaning { get; }
        public string Example { get; }

        public SuffixDefinition(string suffix, string meaning, string example)
        {
            Suffix = suffix;
            Meaning = meaning;
            Example = example;
        }
    }

    public static class AssetNamingRules
    {
        private static readonly HashSet<string> LegacyTypeTokens = new HashSet<string>(StringComparer.Ordinal)
        {
            "model", "mdl", "mesh", "sm", "sk",
            "collision", "collider", "coll", "col", "ucx",
            "prefab", "pf",
            "texture", "tex",
            "material", "mat",
            "sound", "sfx",
            "music", "mus", "bgm",
            "atlas", "spriteatlas", "atl",
            "sprite", "spr",
            "font", "fnt",
            "data", "config", "cfg",
            "volumeprofile", "profile", "vp",
            "timeline", "playable", "tl",
            "scene", "scn", "level", "lvl"
        };

        private static readonly Regex SdfSuffixRegex = new Regex(
            @"[_\-\s]?sdf$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static readonly NamingRuleDefinition[] AllRules =
        {
            new NamingRuleDefinition(
                AssetCategory.Model,
                "Модель",
                "mdl_",
                "3D-меши (.fbx, .obj, .blend, .glb). Без путаницы с материалами и музыкой.",
                "mdl_crate_wood, mdl_hero_knight"),
            new NamingRuleDefinition(
                AssetCategory.Collision,
                "Коллизия",
                "col_",
                "Упрощённые меши коллизий под модели. Ищутся рядом с mdl_<объект>.",
                "col_crate_wood, col_arch_stone_01"),
            new NamingRuleDefinition(
                AssetCategory.Prefab,
                "Префаб",
                "pf_",
                "Готовые префабы (.prefab) для сцены, врагов, пропсов и UI.",
                "pf_crate_wood, pf_ui_slot"),
            new NamingRuleDefinition(
                AssetCategory.BoxVolumePrefab,
                "Префаб: Box Volume",
                "pf_vol_",
                "Уточнение префаба для локальных Volume / Box Volume с компонентом Volume.",
                "pf_vol_hall, pf_vol_office_01"),
            new NamingRuleDefinition(
                AssetCategory.Texture,
                "Текстура",
                "t_",
                "Текстуры для 3D/материалов. Обязателен суффикс канала (_bc, _n, _ms и т.д.).",
                "t_crate_wood_bc, t_crate_wood_n"),
            new NamingRuleDefinition(
                AssetCategory.Material,
                "Материал",
                "mat_",
                "Материалы (.mat) для рендера.",
                "mat_crate_wood, mat_glass_clear"),
            new NamingRuleDefinition(
                AssetCategory.Sound,
                "Звук (SFX)",
                "sfx_",
                "Короткие звуковые эффекты, шаги, удары, UI-клики.",
                "sfx_crate_hit_01, sfx_ui_click"),
            new NamingRuleDefinition(
                AssetCategory.Music,
                "Музыка",
                "mus_",
                "Фоновые треки, музыка меню и боёв.",
                "mus_main_menu, mus_forest_night"),
            new NamingRuleDefinition(
                AssetCategory.Atlas,
                "Атлас",
                "atl_",
                "Sprite Atlas (.spriteatlas, .spriteatlasv2) для упаковки спрайтов.",
                "atl_ui_icons, atl_props_dungeon"),
            new NamingRuleDefinition(
                AssetCategory.Sprite,
                "Спрайт",
                "spr_",
                "2D-спрайты и графика для UI (TextureType = Sprite).",
                "spr_icon_sword, spr_ui_btn_bg"),
            new NamingRuleDefinition(
                AssetCategory.Font,
                "Шрифт",
                "fnt_",
                "Шрифты (.ttf/.otf) и TextMeshPro/FontAsset с суффиксом _sdf.",
                "fnt_roboto_regular, fnt_roboto_regular_sdf"),
            new NamingRuleDefinition(
                AssetCategory.Data,
                "Data-файл",
                "data_",
                "ScriptableObject конфиги, JSON, CSV, XML, InputActions.",
                "data_weapon_sword, data_wave_01"),
            new NamingRuleDefinition(
                AssetCategory.VolumeProfile,
                "Volume Profile",
                "vp_",
                "Ассеты настроек постобработки URP VolumeProfile (.asset).",
                "vp_hall, vp_office_01"),
            new NamingRuleDefinition(
                AssetCategory.Timeline,
                "Timeline",
                "tl_",
                "Ассеты катсцен и секвенций Timeline (.playable).",
                "tl_intro_cutscene, tl_door_open"),
            new NamingRuleDefinition(
                AssetCategory.Scene,
                "Сцена",
                "scn_",
                "Игровые и тестовые сцены (.unity).",
                "scn_main_menu, scn_test_leva_art")
        };

        public static readonly SuffixDefinition[] TextureChannelSuffixes =
        {
            new SuffixDefinition("_bc", "Base Color / Albedo (основной цвет)", "t_wood_bc"),
            new SuffixDefinition("_n", "Normal Map (карта нормалей)", "t_wood_n"),
            new SuffixDefinition("_ms", "Metallic + Smoothness (упаковка для URP Lit)", "t_wood_ms"),
            new SuffixDefinition("_orm", "Occlusion + Roughness + Metallic", "t_wood_orm"),
            new SuffixDefinition("_mrao", "Metallic + Roughness + AO", "t_wood_mrao"),
            new SuffixDefinition("_ao", "Ambient Occlusion", "t_wood_ao"),
            new SuffixDefinition("_m", "Metallic", "t_wood_m"),
            new SuffixDefinition("_r", "Roughness", "t_wood_r"),
            new SuffixDefinition("_s", "Smoothness", "t_wood_s"),
            new SuffixDefinition("_e", "Emission (свечение)", "t_lamp_e"),
            new SuffixDefinition("_h", "Height / Displacement", "t_brick_h"),
            new SuffixDefinition("_msk", "Mask (маска для шейдера)", "t_glass_msk")
        };

        private static readonly Dictionary<AssetCategory, NamingRuleDefinition> RuleByCategory;
        private static readonly string[] PrefixesByLengthDesc;

        static AssetNamingRules()
        {
            RuleByCategory = new Dictionary<AssetCategory, NamingRuleDefinition>(AllRules.Length);
            var prefixes = new List<string>(AllRules.Length);

            for (int i = 0; i < AllRules.Length; i++)
            {
                RuleByCategory[AllRules[i].Category] = AllRules[i];
                prefixes.Add(AllRules[i].Prefix);
            }

            prefixes.Sort((a, b) => b.Length.CompareTo(a.Length));
            PrefixesByLengthDesc = prefixes.ToArray();
        }

        public static NamingRuleDefinition GetRule(AssetCategory category)
        {
            return RuleByCategory.TryGetValue(category, out NamingRuleDefinition rule)
                ? rule
                : AllRules[0];
        }

        public static string GetPrefix(AssetCategory category)
        {
            return GetRule(category).Prefix;
        }

        public static string StripKnownPrefix(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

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

        public static bool ValidateName(
            string fileNameWithoutExt,
            AssetCategory category,
            bool isSdfFontAsset,
            out string errorReason)
        {
            return ValidateName(
                fileNameWithoutExt,
                category,
                isSdfFontAsset,
                requireTextureChannelSuffix: true,
                out errorReason);
        }

        public static bool ValidateName(
            string fileNameWithoutExt,
            AssetCategory category,
            bool isSdfFontAsset,
            bool requireTextureChannelSuffix,
            out string errorReason)
        {
            if (string.IsNullOrWhiteSpace(fileNameWithoutExt))
            {
                errorReason = "Пустое имя файла";
                return false;
            }

            string expectedPrefix = GetPrefix(category);
            var issues = new List<string>(4);

            SnakeCaseUtility.CollectSnakeCaseIssues(fileNameWithoutExt, issues);

            if (!fileNameWithoutExt.StartsWith(expectedPrefix, StringComparison.Ordinal))
            {
                string wrongPrefixHint = DetectOtherPrefixHint(fileNameWithoutExt, expectedPrefix);
                if (!string.IsNullOrEmpty(wrongPrefixHint))
                {
                    issues.Insert(0, $"чужой префикс ({wrongPrefixHint}) вместо {expectedPrefix}");
                }
                else
                {
                    issues.Insert(0, $"нет префикса {expectedPrefix}");
                }
            }
            else if (fileNameWithoutExt.Length <= expectedPrefix.Length)
            {
                issues.Add("нет названия после префикса");
            }

            if (category == AssetCategory.Texture &&
                requireTextureChannelSuffix &&
                !HasValidTextureSuffix(fileNameWithoutExt))
            {
                issues.Add("нет суффикса канала (_bc, _n, _ms и т.д.)");
            }

            if (category == AssetCategory.Font && isSdfFontAsset &&
                !fileNameWithoutExt.EndsWith("_sdf", StringComparison.Ordinal))
            {
                issues.Add("для FontAsset нужен суффикс _sdf");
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
            string currentFileNameWithoutExt,
            string assetPath,
            AssetCategory category,
            bool isNormalMap,
            bool isSdfFontAsset,
            bool requireTextureChannelSuffix = true)
        {
            string prefix = GetPrefix(category);
            string working = SnakeCaseUtility.StripDuplicateNumberSuffix(
                currentFileNameWithoutExt ?? string.Empty,
                out int dupIdx);

            // Preserve numeric suffix from "(1)" if present, e.g. "Office_Volume-Profile 1" or "mdl_test(1)"
            working = StripKnownPrefix(working);

            string detectedTextureSuffix = category == AssetCategory.Texture
                ? DetectTextureChannelSuffix(working, requireTextureChannelSuffix && isNormalMap)
                : string.Empty;

            if (!string.IsNullOrEmpty(detectedTextureSuffix))
            {
                working = StripTrailingChannelWords(working, detectedTextureSuffix);
            }

            if (category == AssetCategory.Font && SdfSuffixRegex.IsMatch(working))
            {
                working = SdfSuffixRegex.Replace(working, string.Empty);
            }

            List<string> tokens = SnakeCaseUtility.TokenizeToSnakeParts(working);
            var cleanedTokens = new List<string>(tokens.Count + 1);

            for (int i = 0; i < tokens.Count; i++)
            {
                string token = tokens[i];
                if (IsLegacyTypeToken(token, category))
                {
                    continue;
                }

                cleanedTokens.Add(token);
            }

            if (cleanedTokens.Count == 0 && !string.IsNullOrEmpty(assetPath))
            {
                string parentFolder = Path.GetFileName(Path.GetDirectoryName(assetPath));
                cleanedTokens.AddRange(SnakeCaseUtility.TokenizeToSnakeParts(parentFolder));
            }

            if (cleanedTokens.Count == 0)
            {
                cleanedTokens.Add("unnamed");
            }

            if (dupIdx > 0)
            {
                cleanedTokens.Add(dupIdx.ToString("D2"));
            }

            SnakeCaseUtility.PadTrailingSingleDigit(cleanedTokens);

            string result = prefix + string.Join("_", cleanedTokens);

            if (category == AssetCategory.Texture)
            {
                if (requireTextureChannelSuffix && string.IsNullOrEmpty(detectedTextureSuffix))
                {
                    detectedTextureSuffix = isNormalMap ? "_n" : "_bc";
                }

                if (!string.IsNullOrEmpty(detectedTextureSuffix) &&
                    !result.EndsWith(detectedTextureSuffix, StringComparison.Ordinal))
                {
                    result += detectedTextureSuffix;
                }
            }
            else if (category == AssetCategory.Font && isSdfFontAsset)
            {
                if (!result.EndsWith("_sdf", StringComparison.Ordinal))
                {
                    result += "_sdf";
                }
            }

            return result;
        }

        private static bool HasValidTextureSuffix(string name)
        {
            for (int i = 0; i < TextureChannelSuffixes.Length; i++)
            {
                if (name.EndsWith(TextureChannelSuffixes[i].Suffix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string DetectOtherPrefixHint(string name, string expectedPrefix)
        {
            string lower = name.ToLowerInvariant();
            for (int i = 0; i < PrefixesByLengthDesc.Length; i++)
            {
                string p = PrefixesByLengthDesc[i];
                if (p != expectedPrefix && lower.StartsWith(p, StringComparison.Ordinal))
                {
                    return p;
                }
            }

            if (expectedPrefix != "mdl_" && lower.EndsWith("_model", StringComparison.Ordinal))
            {
                return "_Model";
            }

            if (expectedPrefix != "pf_" && expectedPrefix != "pf_vol_" &&
                lower.EndsWith("_prefab", StringComparison.Ordinal))
            {
                return "_Prefab";
            }

            return string.Empty;
        }

        private static string DetectTextureChannelSuffix(string rawName, bool isNormalMap)
        {
            if (isNormalMap)
            {
                return "_n";
            }

            string lower = rawName.ToLowerInvariant();

            for (int i = 0; i < TextureChannelSuffixes.Length; i++)
            {
                string s = TextureChannelSuffixes[i].Suffix;
                if (lower.EndsWith(s, StringComparison.Ordinal) ||
                    lower.EndsWith(s.Replace("_", "-"), StringComparison.Ordinal))
                {
                    return s;
                }
            }

            if (Regex.IsMatch(lower, @"(base[_\-\s]?color|albedo|diffuse|color|col)$")) return "_bc";
            if (Regex.IsMatch(lower, @"(normal|norm|nrm)$")) return "_n";
            if (Regex.IsMatch(lower, @"(metallic[_\-\s]?smoothness|met[_\-\s]?smooth)$")) return "_ms";
            if (Regex.IsMatch(lower, @"(ambient[_\-\s]?occlusion|occlusion)$")) return "_ao";
            if (Regex.IsMatch(lower, @"(metallic|metalness|metal)$")) return "_m";
            if (Regex.IsMatch(lower, @"(roughness|rough)$")) return "_r";
            if (Regex.IsMatch(lower, @"(smoothness|smooth)$")) return "_s";
            if (Regex.IsMatch(lower, @"(emissive|emission|glow)$")) return "_e";
            if (Regex.IsMatch(lower, @"(height|displacement|disp)$")) return "_h";
            if (Regex.IsMatch(lower, @"(mask)$")) return "_msk";

            return string.Empty;
        }

        private static string StripTrailingChannelWords(string rawName, string suffix)
        {
            string pattern = suffix switch
            {
                "_bc" => @"([_\-\s]+(bc|base[_\-\s]?color|albedo|diffuse|color))$",
                "_n" => @"([_\-\s]+(n|normal|norm|nrm))$",
                "_ms" => @"([_\-\s]+(ms|metallic[_\-\s]?smoothness|met[_\-\s]?smooth))$",
                "_orm" => @"([_\-\s]+orm)$",
                "_mrao" => @"([_\-\s]+mrao)$",
                "_ao" => @"([_\-\s]+(ao|ambient[_\-\s]?occlusion|occlusion))$",
                "_m" => @"([_\-\s]+(m|metallic|metalness|metal))$",
                "_r" => @"([_\-\s]+(r|roughness|rough))$",
                "_s" => @"([_\-\s]+(s|smoothness|smooth))$",
                "_e" => @"([_\-\s]+(e|emissive|emission|glow))$",
                "_h" => @"([_\-\s]+(h|height|displacement|disp))$",
                "_msk" => @"([_\-\s]+(msk|mask))$",
                _ => string.Empty
            };

            return string.IsNullOrEmpty(pattern)
                ? rawName
                : Regex.Replace(rawName, pattern, string.Empty, RegexOptions.IgnoreCase);
        }

        private static bool IsLegacyTypeToken(string token, AssetCategory category)
        {
            if (token == "atlas" && category != AssetCategory.Atlas)
            {
                return false;
            }

            if (token == "volume")
            {
                return category == AssetCategory.VolumeProfile || category == AssetCategory.BoxVolumePrefab;
            }

            if (token == "box" && category == AssetCategory.BoxVolumePrefab)
            {
                return false;
            }

            return LegacyTypeTokens.Contains(token);
        }
    }
}
