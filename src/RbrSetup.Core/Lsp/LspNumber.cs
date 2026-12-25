using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace RbrSetup.Core.Lsp
{
    /// <summary>
    /// Number parsing and formatting for .lsp files. Always culture-invariant: on a Romanian (or German,
    /// French...) Windows the current culture uses a decimal comma, which RBR would not read.
    /// </summary>
    public static class LspNumber
    {
        // [0-9] rather than \d, because \d also matches non-ASCII digits in .NET.
        private static readonly Regex NumberPattern = new Regex(
            @"^[+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)([eE][+-]?[0-9]+)?$",
            RegexOptions.CultureInvariant);

        public static bool IsNumberText(string text) => text != null && NumberPattern.IsMatch(text);

        public static bool TryParse(string text, out double value)
        {
            if (!IsNumberText(text))
            {
                value = 0;
                return false;
            }
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>
        /// Formats a value in the same style as an existing number, so an edit changes as few characters
        /// as possible: a leading '+' is kept, the decimal count is kept as a minimum (more digits are
        /// added only if needed), and zero-padded integers like "05.56" keep their width.
        /// </summary>
        public static string Format(double value, string templateText)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Value must be a finite number.");

            templateText = templateText ?? string.Empty;
            bool templateHasPlus = templateText.StartsWith("+", StringComparison.Ordinal);

            string sign = value < 0 ? "-" : (templateHasPlus ? "+" : string.Empty);

            // Exponent notation in the template is rare; just write a shortest round-trip value.
            if (templateText.IndexOfAny(new[] { 'e', 'E' }) >= 0)
                return sign + Math.Abs(value).ToString("R", CultureInfo.InvariantCulture);

            string body = templateText.TrimStart('+', '-');
            int dot = body.IndexOf('.');
            bool templateHasDot = dot >= 0;
            int templateIntDigits = templateHasDot ? dot : body.Length;
            int templateFracDigits = templateHasDot ? body.Length - dot - 1 : 0;
            bool zeroPadded = body.Length > 1 && body[0] == '0' && templateIntDigits > 1;

            SplitPlain(Math.Abs(value), out string intPart, out string fracPart);

            if (zeroPadded) intPart = intPart.PadLeft(templateIntDigits, '0');
            fracPart = fracPart.PadRight(templateFracDigits, '0');

            bool writeDot = templateHasDot || fracPart.Length > 0;
            return sign + intPart + (writeDot ? "." + fracPart : string.Empty);
        }

        /// <summary>Writes a non-negative value as plain digits (never exponent notation).</summary>
        private static void SplitPlain(double absValue, out string intPart, out string fracPart)
        {
            string plain;
            try
            {
                // decimal keeps ~15 significant digits and never uses exponent notation,
                // so 0.1 becomes "0.1" rather than "0.1000000000000000055511151231257827".
                plain = ((decimal)absValue).ToString(CultureInfo.InvariantCulture);
            }
            catch (OverflowException)
            {
                plain = absValue.ToString("F0", CultureInfo.InvariantCulture);
            }

            int dot = plain.IndexOf('.');
            intPart = dot < 0 ? plain : plain.Substring(0, dot);
            fracPart = dot < 0 ? string.Empty : plain.Substring(dot + 1);
        }
    }
}
