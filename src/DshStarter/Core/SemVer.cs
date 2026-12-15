using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DshStarter.Core
{
    public sealed class SemVer : IComparable<SemVer>
    {
        public const string Pattern =
            @"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)" +
            @"(?:-((?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*))?" +
            @"(?:\+([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$";

        private static readonly Regex VersionRegex = new Regex(Pattern, RegexOptions.CultureInvariant);

        public long Major { get; private set; }
        public long Minor { get; private set; }
        public long Patch { get; private set; }
        public string Prerelease { get; private set; }
        public string Build { get; private set; }

        public SemVer(long major, long minor, long patch, string prerelease, string build)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
            Prerelease = string.IsNullOrEmpty(prerelease) ? null : prerelease;
            Build = string.IsNullOrEmpty(build) ? null : build;
        }

        public static bool TryParse(string text, out SemVer version)
        {
            version = null;
            if (string.IsNullOrEmpty(text)) return false;
            Match match = VersionRegex.Match(text);
            if (!match.Success) return false;

            long major;
            long minor;
            long patch;
            if (!long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out major)) return false;
            if (!long.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out minor)) return false;
            if (!long.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out patch)) return false;

            version = new SemVer(
                major,
                minor,
                patch,
                match.Groups[4].Success ? match.Groups[4].Value : null,
                match.Groups[5].Success ? match.Groups[5].Value : null);
            return true;
        }

        public int CompareTo(SemVer other)
        {
            if (other == null) return 1;
            int result = Major.CompareTo(other.Major);
            if (result != 0) return result;
            result = Minor.CompareTo(other.Minor);
            if (result != 0) return result;
            result = Patch.CompareTo(other.Patch);
            if (result != 0) return result;
            return ComparePrerelease(Prerelease, other.Prerelease);
        }

        public override string ToString()
        {
            string result = Major.ToString(CultureInfo.InvariantCulture) + "." +
                            Minor.ToString(CultureInfo.InvariantCulture) + "." +
                            Patch.ToString(CultureInfo.InvariantCulture);
            if (Prerelease != null) result += "-" + Prerelease;
            if (Build != null) result += "+" + Build;
            return result;
        }

        private static int ComparePrerelease(string left, string right)
        {
            bool leftEmpty = string.IsNullOrEmpty(left);
            bool rightEmpty = string.IsNullOrEmpty(right);
            if (leftEmpty && rightEmpty) return 0;
            if (leftEmpty) return 1;
            if (rightEmpty) return -1;

            string[] leftParts = left.Split('.');
            string[] rightParts = right.Split('.');
            int count = Math.Max(leftParts.Length, rightParts.Length);
            for (int i = 0; i < count; i++)
            {
                if (i >= leftParts.Length) return -1;
                if (i >= rightParts.Length) return 1;

                string a = leftParts[i];
                string b = rightParts[i];
                bool aNumeric = IsNumericIdentifier(a);
                bool bNumeric = IsNumericIdentifier(b);
                int result;
                if (aNumeric && bNumeric)
                {
                    result = CompareNumericStrings(a, b);
                }
                else if (aNumeric)
                {
                    result = -1;
                }
                else if (bNumeric)
                {
                    result = 1;
                }
                else
                {
                    result = string.CompareOrdinal(a, b);
                }
                if (result != 0) return result;
            }
            return 0;
        }

        private static bool IsNumericIdentifier(string value)
        {
            if (value.Length == 0) return false;
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < '0' || value[i] > '9') return false;
            }
            return true;
        }

        private static int CompareNumericStrings(string a, string b)
        {
            string left = a.TrimStart('0');
            string right = b.TrimStart('0');
            if (left.Length == 0) left = "0";
            if (right.Length == 0) right = "0";
            int lengthCompare = left.Length.CompareTo(right.Length);
            if (lengthCompare != 0) return lengthCompare;
            return string.CompareOrdinal(left, right);
        }
    }
}
