using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// The ASSA lines ASSA draw writes for text and outlines.
    /// Ported from Subtitle Edit v5 (AssaDrawTextLine.cs), adapted to System.Drawing.Color
    /// and an injectable text measurer so it can live in libse.
    /// </summary>
    public static class AssaDrawTextLine
    {
        public const string StyleName = "AssaDrawText";

        private static readonly Regex MarkerRegex = new Regex(
            @"\{assadraw-text box=(-?[\d.]+),(-?[\d.]+),(-?[\d.]+),(-?[\d.]+)(?: fit=([\d.]+))?\}",
            RegexOptions.Compiled);
        private static readonly Regex TagBlockRegex = new Regex(@"\{[^}]*\}", RegexOptions.Compiled);
        private static readonly Regex PosRegex = new Regex(@"\\pos\(\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)\s*\)", RegexOptions.Compiled);
        private static readonly Regex FontNameRegex = new Regex(@"\\fn([^\\}]+)", RegexOptions.Compiled);
        private static readonly Regex RotationRegex = new Regex(@"\\frz?(-?[\d.]+)", RegexOptions.Compiled);
        private static readonly Regex FontSizeRegex = new Regex(@"\\fs([\d.]+)", RegexOptions.Compiled);
        private static readonly Regex BoldRegex = new Regex(@"\\b(\d+)", RegexOptions.Compiled);
        private static readonly Regex PrimaryColorRegex = new Regex(@"\\1?c&H([0-9a-fA-F]+)&?", RegexOptions.Compiled);
        private static readonly Regex PrimaryAlphaRegex = new Regex(@"\\1a&H([0-9a-fA-F]+)&?", RegexOptions.Compiled);
        private static readonly Regex OutlineWidthRegex = new Regex(@"\\bord([\d.]+)", RegexOptions.Compiled);
        private static readonly Regex OutlineColorRegex = new Regex(@"\\3c&H([0-9a-fA-F]+)&?", RegexOptions.Compiled);
        private static readonly Regex OutlineAlphaRegex = new Regex(@"\\3a&H([0-9a-fA-F]+)&?", RegexOptions.Compiled);

        public sealed class Parsed
        {
            public string Text { get; set; } = string.Empty;
            public (float Left, float Top, float Right, float Bottom) Box { get; set; }
            public string FontName { get; set; } = "Arial";
            public float FontSize { get; set; } = 48;

            /// <summary>
            /// Degrees clockwise on screen (\frz is counter-clockwise).
            /// </summary>
            public float Angle { get; set; }
            public bool Bold { get; set; }
            public bool ShrinkToFit { get; set; }
            public Color? Color { get; set; }
            public float OutlineWidth { get; set; }
            public Color OutlineColor { get; set; } = System.Drawing.Color.Black;
        }

        /// <summary>
        /// A line written by ASSA draw for text (it carries the text area comment).
        /// </summary>
        public static bool IsTextLine(string text)
        {
            return !string.IsNullOrEmpty(text) && MarkerRegex.IsMatch(text);
        }

        /// <summary>
        /// The text line for a shape with text; outline only for a text box (a bubble's outline is the bubble's).
        /// </summary>
        public static string Format(DrawShape shape, IAssaTextMeasurer measurer)
        {
            var bounds = shape.GetTextBounds();
            var left = bounds.Left;
            var top = bounds.Top;
            var right = bounds.Right;
            var bottom = bounds.Bottom;
            var angle = shape.GetTextFrame().Angle;
            var layout = AssaTextLayout.Layout(shape.Text, shape.FontName, shape.FontSize, shape.FontBold, right - left, bottom - top, shape.ShrinkToFit, measurer);

            var sb = new StringBuilder();
            sb.Append(FormattableString.Invariant($"{{\\an5\\pos({N((left + right) / 2)},{N((top + bottom) / 2)})\\q2\\fn{shape.FontName}\\fs{N(layout.FontSize)}"));
            if (Math.Abs(angle) >= 0.01f)
            {
                // Turns around \pos (the center) - the text area is stored unrotated
                sb.Append(FormattableString.Invariant($"\\frz{N(-angle)}"));
            }

            if (shape.FontBold)
            {
                sb.Append("\\b1");
            }

            sb.Append("\\c").Append(ToAssaColor(shape.TextColor));
            if (shape.TextColor.A < 255)
            {
                sb.Append("\\1a").Append(ToAssaAlpha(shape.TextColor));
            }

            AppendOutline(sb, shape.IsTextBox ? shape.OutlineWidth : 0, shape.OutlineColor);
            sb.Append("\\shad0}");

            sb.Append(FormattableString.Invariant($"{{assadraw-text box={N(left)},{N(top)},{N(right)},{N(bottom)}"));
            if (shape.ShrinkToFit)
            {
                sb.Append(FormattableString.Invariant($" fit={N(shape.FontSize)}"));
            }

            sb.Append('}');

            // Wrapped lines of one paragraph are joined with the soft \n, paragraphs with \N
            var paragraphs = shape.Text.Replace("\r\n", "\n").Split('\n');
            var lineIndex = 0;
            for (var p = 0; p < paragraphs.Length; p++)
            {
                if (p > 0)
                {
                    sb.Append("\\N");
                }

                var wordCount = paragraphs[p].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
                var first = true;
                var words = 0;
                while (lineIndex < layout.Lines.Count && (first || words < wordCount))
                {
                    var line = layout.Lines[lineIndex++];
                    if (!first)
                    {
                        sb.Append("\\n");
                    }

                    sb.Append(Escape(line));
                    words += line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    first = false;
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// "\bord2\3c&amp;H000000&amp;" (and \3a when translucent), or "\bord0".
        /// </summary>
        public static void AppendOutline(StringBuilder sb, float width, Color color)
        {
            sb.Append(FormattableString.Invariant($"\\bord{N(Math.Max(0, width))}"));
            if (width > 0)
            {
                sb.Append("\\3c").Append(ToAssaColor(color));
                if (color.A < 255)
                {
                    sb.Append("\\3a").Append(ToAssaAlpha(color));
                }
            }
        }

        public static bool TryParse(string text, out Parsed result)
        {
            result = new Parsed();
            var source = text ?? string.Empty;
            var marker = MarkerRegex.Match(source);
            if (!marker.Success)
            {
                return false;
            }

            var box = (F(marker.Groups[1].Value), F(marker.Groups[2].Value), F(marker.Groups[3].Value), F(marker.Groups[4].Value));
            var tags = GetTagBlocks(source);

            // \pos wins over the comment, so a line moved in the grid (or resampled) keeps its new place
            var pos = PosRegex.Match(tags);
            if (pos.Success)
            {
                var dx = F(pos.Groups[1].Value) - (box.Item1 + box.Item3) / 2;
                var dy = F(pos.Groups[2].Value) - (box.Item2 + box.Item4) / 2;
                box = (box.Item1 + dx, box.Item2 + dy, box.Item3 + dx, box.Item4 + dy);
            }

            result.Box = box;

            var fontNameMatch = FontNameRegex.Match(tags);
            if (fontNameMatch.Success)
            {
                result.FontName = fontNameMatch.Groups[1].Value.Trim();
            }

            if (marker.Groups[5].Success)
            {
                result.ShrinkToFit = true;
                result.FontSize = F(marker.Groups[5].Value);
            }
            else
            {
                var fontSizeMatch = FontSizeRegex.Match(tags);
                if (fontSizeMatch.Success)
                {
                    result.FontSize = F(fontSizeMatch.Groups[1].Value);
                }
            }

            var rotationMatch = RotationRegex.Match(tags);
            if (rotationMatch.Success)
            {
                result.Angle = -F(rotationMatch.Groups[1].Value);
            }

            var boldMatch = BoldRegex.Match(tags);
            result.Bold = boldMatch.Success && boldMatch.Groups[1].Value != "0";

            var colorMatch = PrimaryColorRegex.Match(tags);
            if (colorMatch.Success)
            {
                var alphaMatch = PrimaryAlphaRegex.Match(tags);
                result.Color = FromAssaColor(colorMatch.Groups[1].Value, alphaMatch.Success ? alphaMatch.Groups[1].Value : null);
            }

            float outlineWidth;
            Color outlineColor;
            ParseOutline(tags, out outlineWidth, out outlineColor);
            result.OutlineWidth = outlineWidth;
            result.OutlineColor = outlineColor;

            var body = TagBlockRegex.Replace(source, string.Empty);
            result.Text = body.Replace("\\N", "\n").Replace("\\n", " ").Replace("\\h", " ").Replace('\u29F5', '\\');
            return true;
        }

        /// <summary>
        /// \bord and \3c (\3a) from a line's tags; width 0 when there are none.
        /// </summary>
        public static void ParseOutline(string text, out float width, out Color color)
        {
            width = 0;
            color = System.Drawing.Color.Black;
            var source = text ?? string.Empty;
            var tags = GetTagBlocks(source);
            var bordMatch = OutlineWidthRegex.Match(tags);
            if (bordMatch.Success)
            {
                width = F(bordMatch.Groups[1].Value);
            }

            var outlineMatch = OutlineColorRegex.Match(tags);
            if (outlineMatch.Success)
            {
                var alphaMatch = OutlineAlphaRegex.Match(tags);
                color = FromAssaColor(outlineMatch.Groups[1].Value, alphaMatch.Success ? alphaMatch.Groups[1].Value : null);
            }
        }

        private static string GetTagBlocks(string source)
        {
            var sb = new StringBuilder();
            foreach (Match match in TagBlockRegex.Matches(source))
            {
                sb.Append(match.Value);
            }

            return sb.ToString();
        }

        public static string ToAssaColor(Color color)
        {
            return FormattableString.Invariant($"&H{color.B:X2}{color.G:X2}{color.R:X2}&");
        }

        public static string ToAssaAlpha(Color color)
        {
            return FormattableString.Invariant($"&H{255 - color.A:X2}&");
        }

        private static Color FromAssaColor(string hex, string alphaHex)
        {
            var value = uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
            var alpha = (byte)255;
            if (alphaHex != null)
            {
                byte a;
                if (byte.TryParse(alphaHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out a))
                {
                    alpha = (byte)(255 - a);
                }
            }

            return Color.FromArgb(alpha, (byte)(value & 0xFF), (byte)((value >> 8) & 0xFF), (byte)((value >> 16) & 0xFF));
        }

        /// <summary>
        /// Braces would start an override block, a backslash a tag.
        /// </summary>
        private static string Escape(string text)
        {
            return text.Replace('{', '(').Replace('}', ')').Replace("\\", "\u29F5");
        }

        private static string N(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static float F(string value)
        {
            return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : 0;
        }
    }
}
