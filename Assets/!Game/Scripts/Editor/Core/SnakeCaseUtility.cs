using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;

namespace CoopGame.Editor.Core
{
    public static class SnakeCaseUtility
    {
        private static readonly Regex StrictSnakeCaseRegex = new Regex(
            "^[a-z0-9]+(_[a-z0-9]+)*$",
            RegexOptions.Compiled);

        private static readonly Regex CamelBoundaryRegex1 = new Regex(
            "([a-z])([A-Z0-9])",
            RegexOptions.Compiled);

        private static readonly Regex CamelBoundaryRegex2 = new Regex(
            "([A-Z]+)([A-Z][a-z])",
            RegexOptions.Compiled);

        private static readonly Regex DigitLetterBoundaryRegex = new Regex(
            "([0-9])([a-zA-Z])",
            RegexOptions.Compiled);

        private static readonly Regex TrailingParenNumberRegex = new Regex(
            @"^(?<base>.*?)(?<suffix>\s*\((?<num>\d+)\))\s*$",
            RegexOptions.Compiled);

        private static readonly Regex TrailingDotNumberRegex = new Regex(
            @"^(?<base>.+?)(?<suffix>\.(?<num>\d+))\s*$",
            RegexOptions.Compiled);

        private static readonly Regex TrailingUnderscoreNumberRegex = new Regex(
            @"^(?<base>.+?)(?<suffix>_(?<num>\d+))\s*$",
            RegexOptions.Compiled);

        private static readonly Dictionary<char, string> CyrillicTranslitMap = new Dictionary<char, string>
        {
            { 'а', "a" }, { 'б', "b" }, { 'в', "v" }, { 'г', "g" }, { 'д', "d" },
            { 'е', "e" }, { 'ё', "yo" }, { 'ж', "zh" }, { 'з', "z" }, { 'и', "i" },
            { 'й', "y" }, { 'к', "k" }, { 'л', "l" }, { 'м', "m" }, { 'н', "n" },
            { 'о', "o" }, { 'п', "p" }, { 'р', "r" }, { 'с', "s" }, { 'т', "t" },
            { 'у', "u" }, { 'ф', "f" }, { 'х', "kh" }, { 'ц', "ts" }, { 'ч', "ch" },
            { 'ш', "sh" }, { 'щ', "shch" }, { 'ъ', "" }, { 'ы', "y" }, { 'ь', "" },
            { 'э', "e" }, { 'ю', "yu" }, { 'я', "ya" }
        };

        public static bool IsStrictSnakeCase(string value)
        {
            return !string.IsNullOrEmpty(value) && StrictSnakeCaseRegex.IsMatch(value);
        }

        public static void CollectSnakeCaseIssues(string value, List<string> issues)
        {
            if (IsStrictSnakeCase(value))
            {
                return;
            }

            if (HasUppercase(value))
            {
                issues.Add("заглавные буквы");
            }

            if (value.Contains(" "))
            {
                issues.Add("пробелы");
            }

            if (value.Contains("-") || value.Contains(".") || value.Contains("(") || value.Contains(")"))
            {
                issues.Add("дефисы, точки или скобки");
            }

            if (HasNonAscii(value))
            {
                issues.Add("не-латинские символы");
            }

            if (value.Contains("__") ||
                value.StartsWith("_", StringComparison.Ordinal) ||
                value.EndsWith("_", StringComparison.Ordinal))
            {
                issues.Add("лишние «_»");
            }

            if (issues.Count == 0)
            {
                issues.Add("не формат snake_case");
            }
        }

        public static string StripDuplicateNumberSuffix(string rawName, out int duplicateIndex)
        {
            return StripDuplicateNumberSuffix(rawName, out duplicateIndex, out _);
        }

        public static string StripDuplicateNumberSuffix(
            string rawName,
            out int duplicateIndex,
            out string rawSuffix,
            bool includeUnderscoreSuffix = false)
        {
            duplicateIndex = 0;
            rawSuffix = string.Empty;
            if (string.IsNullOrEmpty(rawName))
            {
                return string.Empty;
            }

            Match match = TrailingDotNumberRegex.Match(rawName);
            if (!match.Success)
            {
                match = TrailingParenNumberRegex.Match(rawName);
            }

            if (!match.Success && includeUnderscoreSuffix)
            {
                match = TrailingUnderscoreNumberRegex.Match(rawName);
            }

            if (!match.Success)
            {
                return rawName;
            }

            if (int.TryParse(match.Groups["num"].Value, out int parsed))
            {
                duplicateIndex = parsed;
            }

            rawSuffix = match.Groups["suffix"].Value;
            return match.Groups["base"].Value.TrimEnd();
        }

        public static string FormatDotCopyName(string baseName, int copyNumber)
        {
            if (string.IsNullOrEmpty(baseName))
            {
                return string.Empty;
            }

            return copyNumber > 0 ? $"{baseName}.{copyNumber}" : baseName;
        }

        public static List<string> TokenizeToSnakeParts(string input)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(input))
            {
                return result;
            }

            var sb = new StringBuilder(input.Length * 2);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                char lower = char.ToLowerInvariant(c);

                if (CyrillicTranslitMap.TryGetValue(lower, out string translit))
                {
                    if (char.IsUpper(c) && translit.Length > 0)
                    {
                        sb.Append(char.ToUpperInvariant(translit[0]));
                        if (translit.Length > 1)
                        {
                            sb.Append(translit.Substring(1));
                        }
                    }
                    else
                    {
                        sb.Append(translit);
                    }
                }
                else if (c <= 127 && char.IsLetterOrDigit(c))
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append(' ');
                }
            }

            string normalized = CamelBoundaryRegex1.Replace(sb.ToString(), "$1 $2");
            normalized = CamelBoundaryRegex2.Replace(normalized, "$1 $2");
            normalized = DigitLetterBoundaryRegex.Replace(normalized, "$1 $2");

            string[] rawParts = normalized.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < rawParts.Length; i++)
            {
                string part = rawParts[i].ToLowerInvariant();
                if (!string.IsNullOrEmpty(part))
                {
                    result.Add(part);
                }
            }

            return result;
        }

        public static void PadTrailingSingleDigit(List<string> tokens)
        {
            if (tokens == null || tokens.Count == 0)
            {
                return;
            }

            int lastIdx = tokens.Count - 1;
            if (int.TryParse(tokens[lastIdx], out int trailingNum) &&
                tokens[lastIdx].Length == 1)
            {
                tokens[lastIdx] = trailingNum.ToString("D2");
            }
        }

        public static bool EnsureFolderExists(string assetFolderPath)
        {
            if (string.IsNullOrWhiteSpace(assetFolderPath))
            {
                return false;
            }

            string normalized = assetFolderPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
            {
                return true;
            }

            if (!normalized.StartsWith("Assets/", StringComparison.Ordinal) && normalized != "Assets")
            {
                return false;
            }

            string[] segments = normalized.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = $"{current}/{segments[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    string guid = AssetDatabase.CreateFolder(current, segments[i]);
                    if (string.IsNullOrEmpty(guid))
                    {
                        return false;
                    }
                }

                current = next;
            }

            return AssetDatabase.IsValidFolder(normalized);
        }

        private static bool HasUppercase(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                if (char.IsUpper(value[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasNonAscii(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] > 127)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
