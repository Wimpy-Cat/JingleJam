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

        private static readonly Regex StrictSnakeCaseWithDotCopyRegex = new Regex(
            @"^[a-z0-9]+(_[a-z0-9]+)*(\.[1-9]\d*)?$",
            RegexOptions.Compiled);

        private static readonly Regex CamelBoundaryLowerToUpperRegex = new Regex(
            "([a-z])([A-Z])",
            RegexOptions.Compiled);

        private static readonly Regex CamelBoundaryAcronymToWordRegex = new Regex(
            "([A-Z]+)([A-Z][a-z])",
            RegexOptions.Compiled);

        private static readonly Regex LetterToDigitBoundaryRegex = new Regex(
            "([a-zA-Z])([0-9])",
            RegexOptions.Compiled);

        private static readonly Regex DigitToLetterBoundaryRegex = new Regex(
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

        private static readonly Regex VersionBaseEndingRegex = new Regex(
            @"(?:^|[_\-\s])v?\d+$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly HashSet<string> CompactAlphaDigitPrefixes = new HashSet<string>(StringComparer.Ordinal)
        {
            "lod",
            "uv",
            "mp",
            "ps"
        };

        private static readonly HashSet<string> CompactDigitAlphaSuffixes = new HashSet<string>(StringComparer.Ordinal)
        {
            "d",
            "k",
            "bit",
            "fps"
        };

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

        public static bool IsStrictSnakeCaseAllowingDotCopy(string value)
        {
            return !string.IsNullOrEmpty(value) && StrictSnakeCaseWithDotCopyRegex.IsMatch(value);
        }

        public static void CollectSnakeCaseIssues(string value, List<string> issues, bool allowDotCopySuffix = false)
        {
            if (allowDotCopySuffix)
            {
                if (IsStrictSnakeCaseAllowingDotCopy(value))
                {
                    return;
                }
            }
            else if (IsStrictSnakeCase(value))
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

            string checkedForPunctuation = allowDotCopySuffix ? StripValidDotCopyForIssueCheck(value) : value;
            if (checkedForPunctuation.Contains("-") ||
                checkedForPunctuation.Contains(".") ||
                checkedForPunctuation.Contains("(") ||
                checkedForPunctuation.Contains(")"))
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
            if (match.Success)
            {
                string candidateBase = match.Groups["base"].Value;
                bool looksLikeDecimalVersion = VersionBaseEndingRegex.IsMatch(candidateBase);
                bool isZeroDotSuffix = int.TryParse(match.Groups["num"].Value, out int dotNumber) && dotNumber <= 0;
                if (looksLikeDecimalVersion || isZeroDotSuffix)
                {
                    match = Match.Empty;
                }
            }

            if (!match.Success)
            {
                match = TrailingParenNumberRegex.Match(rawName);
                if (match.Success && int.TryParse(match.Groups["num"].Value, out int parenNumber) && parenNumber <= 0)
                {
                    match = Match.Empty;
                }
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

        public static bool TryMatchAssetInstanceCopyName(
            string instanceName,
            string assetBaseName,
            out int copyIndex,
            out string rawSuffix)
        {
            copyIndex = 0;
            rawSuffix = string.Empty;

            if (string.IsNullOrEmpty(instanceName) || string.IsNullOrEmpty(assetBaseName))
            {
                return false;
            }

            if (string.Equals(instanceName, assetBaseName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!instanceName.StartsWith(assetBaseName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string remainder = instanceName.Substring(assetBaseName.Length);
            if (remainder.StartsWith(".", StringComparison.Ordinal))
            {
                string numberPart = remainder.Substring(1).Trim();
                if (int.TryParse(numberPart, out int dotCopy) && dotCopy > 0)
                {
                    copyIndex = dotCopy;
                    rawSuffix = remainder;
                    return true;
                }
            }

            Match parenMatch = Regex.Match(remainder, @"^\s*\((?<num>\d+)\)\s*$");
            if (parenMatch.Success &&
                int.TryParse(parenMatch.Groups["num"].Value, out int parenCopy) &&
                parenCopy > 0)
            {
                copyIndex = parenCopy;
                rawSuffix = remainder;
                return true;
            }

            return false;
        }

        public static string FormatDotCopyName(string baseName, int copyNumber)
        {
            if (string.IsNullOrEmpty(baseName))
            {
                return string.Empty;
            }

            if (copyNumber > 0)
            {
                return $"{baseName}.{copyNumber}";
            }

            return baseName;
        }

        public static List<string> TokenizeToSnakeParts(string input)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrWhiteSpace(input))
            {
                return result;
            }

            StringBuilder stringBuilder = new StringBuilder(input.Length * 2);
            for (int charIndex = 0; charIndex < input.Length; charIndex++)
            {
                char currentChar = input[charIndex];
                char lowerChar = char.ToLowerInvariant(currentChar);

                if (CyrillicTranslitMap.TryGetValue(lowerChar, out string transliterated))
                {
                    if (char.IsUpper(currentChar) && transliterated.Length > 0)
                    {
                        stringBuilder.Append(char.ToUpperInvariant(transliterated[0]));
                        if (transliterated.Length > 1)
                        {
                            stringBuilder.Append(transliterated.Substring(1));
                        }
                    }
                    else
                    {
                        stringBuilder.Append(transliterated);
                    }
                }
                else if (currentChar <= 127 && char.IsLetterOrDigit(currentChar))
                {
                    stringBuilder.Append(currentChar);
                }
                else
                {
                    stringBuilder.Append(' ');
                }
            }

            string normalized = CamelBoundaryLowerToUpperRegex.Replace(stringBuilder.ToString(), "$1 $2");
            normalized = CamelBoundaryAcronymToWordRegex.Replace(normalized, "$1 $2");
            normalized = LetterToDigitBoundaryRegex.Replace(normalized, "$1 $2");
            normalized = DigitToLetterBoundaryRegex.Replace(normalized, "$1 $2");

            string[] rawParts = normalized.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> loweredParts = new List<string>(rawParts.Length);
            for (int index = 0; index < rawParts.Length; index++)
            {
                string part = rawParts[index].ToLowerInvariant();
                if (!string.IsNullOrEmpty(part))
                {
                    loweredParts.Add(part);
                }
            }

            MergeCompactTechnicalTokens(loweredParts, result);
            return result;
        }

        public static void PadTrailingSingleDigit(List<string> tokens)
        {
            if (tokens == null || tokens.Count == 0)
            {
                return;
            }

            int lastIndex = tokens.Count - 1;
            if (int.TryParse(tokens[lastIndex], out int trailingNumber) &&
                tokens[lastIndex].Length == 1)
            {
                tokens[lastIndex] = trailingNumber.ToString("D2");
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
            string currentPath = segments[0];
            for (int segmentIndex = 1; segmentIndex < segments.Length; segmentIndex++)
            {
                string nextPath = $"{currentPath}/{segments[segmentIndex]}";
                if (!AssetDatabase.IsValidFolder(nextPath))
                {
                    string createdGuid = AssetDatabase.CreateFolder(currentPath, segments[segmentIndex]);
                    if (string.IsNullOrEmpty(createdGuid))
                    {
                        return false;
                    }
                }

                currentPath = nextPath;
            }

            return AssetDatabase.IsValidFolder(normalized);
        }

        private static void MergeCompactTechnicalTokens(List<string> sourceTokens, List<string> mergedTokens)
        {
            int index = 0;
            while (index < sourceTokens.Count)
            {
                string currentToken = sourceTokens[index];
                if (index + 1 < sourceTokens.Count)
                {
                    string nextToken = sourceTokens[index + 1];

                    // Merge "lod" + "0" -> "lod0", "uv" + "2" -> "uv2", "mp" + "3" -> "mp3"
                    if (CompactAlphaDigitPrefixes.Contains(currentToken) &&
                        IsSingleOrDoubleDigit(nextToken) &&
                        nextToken.Length == 1)
                    {
                        mergedTokens.Add(currentToken + nextToken);
                        index += 2;
                        continue;
                    }

                    // Merge "2" + "d" -> "2d", "3" + "d" -> "3d", "4" + "k" -> "4k"
                    if (IsAllDigits(currentToken) &&
                        currentToken.Length <= 2 &&
                        CompactDigitAlphaSuffixes.Contains(nextToken))
                    {
                        mergedTokens.Add(currentToken + nextToken);
                        index += 2;
                        continue;
                    }
                }

                mergedTokens.Add(currentToken);
                index++;
            }
        }

        private static string StripValidDotCopyForIssueCheck(string value)
        {
            Match match = Regex.Match(value, @"^(?<stem>.+)\.[1-9]\d*$");
            if (match.Success)
            {
                return match.Groups["stem"].Value;
            }

            return value;
        }

        private static bool IsSingleOrDoubleDigit(string token)
        {
            return !string.IsNullOrEmpty(token) && token.Length <= 2 && IsAllDigits(token);
        }

        private static bool IsAllDigits(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return false;
            }

            for (int index = 0; index < token.Length; index++)
            {
                if (!char.IsDigit(token[index]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HasUppercase(string value)
        {
            for (int index = 0; index < value.Length; index++)
            {
                if (char.IsUpper(value[index]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasNonAscii(string value)
        {
            for (int index = 0; index < value.Length; index++)
            {
                if (value[index] > 127)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
