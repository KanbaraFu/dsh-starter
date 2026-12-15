using System;
using System.Text.RegularExpressions;

namespace DshStarter.Core
{
    public static class VersionRules
    {
        private static readonly Regex NodeVersionRegex = new Regex(
            @"(?<![0-9A-Za-z.])v?([0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?)",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly Regex PackageSpecRegex = new Regex(
            @"^(@[A-Za-z0-9][A-Za-z0-9._~-]*/)?[A-Za-z0-9][A-Za-z0-9._~-]*(@[A-Za-z0-9._~+-]+)?$",
            RegexOptions.CultureInvariant);

        private static readonly Regex PackageJsonVersionRegex = new Regex(
            @"""version""\s*:\s*""([^""]+)""",
            RegexOptions.CultureInvariant);

        public static string NormalizeVersionInput(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            string value = input.Trim().Trim('"').Trim();
            const string prefix = "@deepseek-ai/dsh@";
            if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(prefix.Length);
            }
            value = value.Trim();
            if (value.Length > 1 && (value[0] == 'v' || value[0] == 'V') && char.IsDigit(value[1]))
            {
                value = value.Substring(1);
            }
            return value;
        }

        public static bool TryNormalizeVersion(string input, out string normalized)
        {
            normalized = NormalizeVersionInput(input);
            SemVer parsed;
            return SemVer.TryParse(normalized, out parsed);
        }

        public static bool IsValidPackageSpec(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            string value = input.Trim().Trim('"').Trim();
            return PackageSpecRegex.IsMatch(value);
        }

        public static bool TryExtractNodeVersion(string output, out string version, out string display)
        {
            version = null;
            display = string.Empty;
            if (string.IsNullOrEmpty(output)) return false;

            string raw = output.Trim();
            int newline = raw.IndexOfAny(new[] { '\r', '\n' });
            if (newline >= 0) raw = raw.Substring(0, newline).Trim();
            display = raw;

            Match match = NodeVersionRegex.Match(output);
            if (!match.Success) return false;
            version = match.Groups[1].Value;
            display = "v" + version;
            return true;
        }

        public static string TryReadPackageVersion(string packageJsonPath)
        {
            try
            {
                if (!System.IO.File.Exists(packageJsonPath)) return null;
                string text = System.IO.File.ReadAllText(packageJsonPath);
                Match match = PackageJsonVersionRegex.Match(text);
                return match.Success ? match.Groups[1].Value : null;
            }
            catch
            {
                return null;
            }
        }
    }
}
