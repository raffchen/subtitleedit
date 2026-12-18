using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// UI-agnostic helpers for ASSA Set Position, ported from v5
    /// AssaSetPositionViewModel: PlayRes handling, alignment resolution, tag
    /// building/applying and rotation reading that preserves \t animations.
    /// </summary>
    public static class AssaPositionTags
    {
        private static readonly Regex FrzRegex = new Regex(@"\\frz\(?(-?\d+(\.\d+)?)\)?", RegexOptions.Compiled);
        private static readonly Regex PosRegex = new Regex(@"\\pos\(\s*-?\d+(\.\d+)?\s*,\s*-?\d+(\.\d+)?\s*\)", RegexOptions.Compiled);
        private static readonly Regex InlineAlignmentRegex = new Regex(@"\\an([1-9])", RegexOptions.Compiled);

        public const double SafeAreaMargin = 0.05;

        /// <summary>
        /// The effective \an alignment (1-9) of the line: an inline \an tag wins over the
        /// style, and bottom-center is the ASS default.
        /// </summary>
        public static string ResolveAlignment(string styleAlignment, string text)
        {
            var inline = InlineAlignmentRegex.Match(text ?? string.Empty);
            if (inline.Success)
            {
                return inline.Groups[1].Value;
            }

            if (!string.IsNullOrEmpty(styleAlignment) && styleAlignment.Length == 1 &&
                styleAlignment[0] >= '1' && styleAlignment[0] <= '9')
            {
                return styleAlignment;
            }

            return "2";
        }

        /// <summary>
        /// Where libass rotates the text: \org defaults to the \pos point, which is the
        /// alignment anchor of the text box - not its center.
        /// </summary>
        public static (double X, double Y) GetRotationOrigin(string alignment)
        {
            var x = alignment == "1" || alignment == "4" || alignment == "7"
                ? 0.0
                : alignment == "3" || alignment == "6" || alignment == "9" ? 1.0 : 0.5;
            var y = alignment == "7" || alignment == "8" || alignment == "9"
                ? 0.0
                : alignment == "4" || alignment == "5" || alignment == "6" ? 0.5 : 1.0;
            return (x, y);
        }

        /// <summary>
        /// Writes the OK tags into the line, replacing any previous \pos/\frz. When the
        /// line already starts with an override block the tags join it, so
        /// "{\an8\i1}Hi" becomes "{\pos(..)\an8\i1}Hi".
        /// </summary>
        public static string ApplyPositionTags(string text, string tags)
        {
            return ApplyPositionTags(text, tags, true);
        }

        public static string ApplyPositionTags(string text, string tags, bool removeRotation)
        {
            var rest = PosRegex.Replace(text ?? string.Empty, string.Empty);
            if (removeRotation)
            {
                rest = RemoveOutsideTransforms(rest, FrzRegex);
            }

            rest = rest.Replace("{}", string.Empty);
            if (rest.StartsWith("{\\", StringComparison.Ordinal) && rest.IndexOf('}') > 0)
            {
                return "{" + tags + rest.Substring(1);
            }

            return "{" + tags + "}" + rest;
        }

        /// <summary>
        /// Removes tag names such as frx/fry/frz/fax/fay from override blocks, but leaves
        /// tags inside \t(...) animations untouched. Empty blocks left behind are removed.
        /// </summary>
        public static string RemoveTagsOutsideTransforms(string text, params string[] tagNames)
        {
            if (string.IsNullOrEmpty(text) || tagNames == null || tagNames.Length == 0)
            {
                return text ?? string.Empty;
            }

            var pattern = @"\\(" + string.Join("|", tagNames.Select(Regex.Escape)) + @")\(?[\d+\-\.]*\)?";
            return RemoveOutsideTransforms(text, new Regex(pattern, RegexOptions.Compiled)).Replace("{}", string.Empty);
        }

        /// <summary>
        /// The line's static rotation: its first \frz outside a \t(...) animation, else
        /// the style angle. A \frz inside \t is where the animation ends, not the rotation
        /// the line starts at.
        /// </summary>
        public static decimal ReadRotation(string text, decimal styleAngle)
        {
            text = text ?? string.Empty;
            foreach (var segment in GetSegmentsOutsideTransforms(text))
            {
                var match = FrzRegex.Match(text, segment.Start, segment.Length);
                if (match.Success)
                {
                    decimal frz;
                    if (decimal.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out frz))
                    {
                        return frz;
                    }

                    return styleAngle;
                }
            }

            return styleAngle;
        }

        public static string BuildPositionTags(int x, int y, decimal rotation, decimal styleAngle)
        {
            var tags = "\\pos(" + x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + ")";
            if (rotation != 0 || styleAngle != 0)
            {
                tags += "\\frz" + rotation.ToString("0.##", CultureInfo.InvariantCulture);
            }

            return tags;
        }

        /// <summary>
        /// Returns the header with a guaranteed PlayResX/PlayResY (stamping the fallback
        /// when either is missing or invalid) together with the effective values.
        /// </summary>
        public static (string Header, int PlayResX, int PlayResY) EnsurePlayRes(string header, int fallbackWidth, int fallbackHeight)
        {
            int w;
            int h;
            var hasX = int.TryParse(AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResX", "[Script Info]", header ?? string.Empty), out w) && w > 0;
            var hasY = int.TryParse(AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResY", "[Script Info]", header ?? string.Empty), out h) && h > 0;
            if (hasX && hasY)
            {
                return (header, w, h);
            }

            return (AdvancedSubStationAlpha.SetResolution(header, fallbackWidth, fallbackHeight), fallbackWidth, fallbackHeight);
        }

        /// <summary>
        /// Converts a render/video pixel coordinate to PlayRes script space; libass
        /// interprets \pos and drawings in script space.
        /// </summary>
        public static int ToScriptSpace(double renderValue, int playRes, int renderSize)
        {
            if (playRes <= 0 || renderSize <= 0)
            {
                return (int)Math.Round(renderValue, MidpointRounding.AwayFromZero);
            }

            return (int)Math.Round(renderValue * playRes / renderSize, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Snaps a box start so its start, center or end lands on a guide within 1% of
        /// the frame (safe-area margin, center, opposite safe-area margin).
        /// </summary>
        public static double Snap(double start, double size, double frameSize)
        {
            var threshold = frameSize * 0.01;
            var margin = frameSize * SafeAreaMargin;
            var best = start;
            var bestDistance = threshold;
            var guides = new[]
            {
                new[] { margin, 0.0 },
                new[] { frameSize / 2, size / 2 },
                new[] { frameSize - margin, size },
            };
            foreach (var guide in guides)
            {
                var candidate = guide[0] - guide[1];
                var distance = Math.Abs(candidate - start);
                if (distance <= bestDistance)
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>
        /// Anchor grid cell placement (0 = top-left ... 8 = bottom-right) inside the
        /// title-safe frame, returned as render-space top-left and rounded to whole pixels.
        /// </summary>
        public static (int X, int Y) GetAnchorPosition(int anchorIndex, int width, int height, int renderWidth, int renderHeight)
        {
            if (anchorIndex < 0 || anchorIndex > 8)
            {
                return (0, 0);
            }

            var marginX = renderWidth * SafeAreaMargin;
            var marginY = renderHeight * SafeAreaMargin;
            var column = anchorIndex % 3;
            var row = anchorIndex / 3;
            double x;
            if (column == 0)
            {
                x = marginX;
            }
            else if (column == 1)
            {
                x = (renderWidth - width) / 2.0;
            }
            else
            {
                x = renderWidth - marginX - width;
            }

            double y;
            if (row == 0)
            {
                y = marginY;
            }
            else if (row == 1)
            {
                y = (renderHeight - height) / 2.0;
            }
            else
            {
                y = renderHeight - marginY - height;
            }

            return ((int)Math.Round(x, MidpointRounding.AwayFromZero), (int)Math.Round(y, MidpointRounding.AwayFromZero));
        }

        private static string RemoveOutsideTransforms(string text, Regex regex)
        {
            var sb = new StringBuilder(text.Length);
            var last = 0;
            foreach (var segment in GetSegmentsOutsideTransforms(text))
            {
                if (segment.Start > last)
                {
                    sb.Append(text, last, segment.Start - last);
                }

                sb.Append(regex.Replace(text.Substring(segment.Start, segment.Length), string.Empty));
                last = segment.Start + segment.Length;
            }

            if (last < text.Length)
            {
                sb.Append(text, last, text.Length - last);
            }

            return sb.ToString();
        }

        private static List<(int Start, int Length)> GetSegmentsOutsideTransforms(string text)
        {
            var segments = new List<(int Start, int Length)>();
            var segmentStart = 0;
            var t = text.IndexOf("\\t(", StringComparison.Ordinal);
            while (t >= 0)
            {
                var depth = 0;
                var end = t + 2;
                for (; end < text.Length; end++)
                {
                    if (text[end] == '(')
                    {
                        depth++;
                    }
                    else if (text[end] == ')' && --depth == 0)
                    {
                        break;
                    }
                    else if (text[end] == '}')
                    {
                        end--;
                        break;
                    }
                }

                end = Math.Min(end, text.Length - 1);
                segments.Add((segmentStart, t - segmentStart));
                segmentStart = end + 1;
                t = text.IndexOf("\\t(", segmentStart, StringComparison.Ordinal);
            }

            if (segmentStart <= text.Length)
            {
                segments.Add((segmentStart, text.Length - segmentStart));
            }

            return segments;
        }
    }
}
