using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Fancy karaoke effect for subtitles with a pre-marked active word (via {\u1} underline
    /// or a highlight \1c color), or auto-sequenced word-by-word karaoke.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph and System.Drawing.Color.
    /// </summary>
    public class AdvancedEffectFancyKaraoke : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        private static readonly Regex UnderlineTagRegex = new Regex(@"\\u1", RegexOptions.Compiled);
        private static readonly Regex PrimaryColorTagRegex = new Regex(@"\\1?c(&H[0-9A-Fa-f]{6}&)", RegexOptions.Compiled);

        public bool AutoDetectActiveWord { get; set; } = false;
        public bool RightToLeft { get; set; }

        public Color GlowColor { get; set; } = Color.FromArgb(255, 221, 0);
        public Color ActiveWordColor { get; set; } = Color.FromArgb(255, 255, 255);
        public Color InactiveWordColor { get; set; } = Color.FromArgb(0xEE, 0xEE, 0xEE, 0xEE);
        public bool ApplyGlow { get; set; } = true;

        private static string ToAssColor(Color color) => AssaEffectUtil.ToAssColor(color);

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            var sb = new StringBuilder();
            foreach (var sub in subtitles)
            {
                if (AutoDetectActiveWord)
                {
                    var auto = TryAutoSequenceByWords(sub);
                    if (auto != null)
                    {
                        result.AddRange(auto);
                        continue;
                    }
                }

                var parsed = ParseActiveWord(sub.Text);
                var newSub = new Paragraph(sub, generateNewId: true);
                string posTags = AssaEffectUtil.ExtractPositionalTags(sub.Text);
                sb.Clear();
                if (!string.IsNullOrEmpty(posTags))
                {
                    sb.Append(posTags);
                }

                string inactiveTags = $"{{\\alpha&H{(255 - InactiveWordColor.A):X2}&\\1c{ToAssColor(InactiveWordColor)}\\bord0\\shad0\\blur0\\fscx100\\fscy100}}";

                if (!parsed.HasValue || string.IsNullOrEmpty(parsed.Value.Active))
                {
                    string cleanText = Utilities.RemoveSsaTags(sub.Text)
                        .Replace("\r\n", "\\N").Replace("\r", "\\N").Replace("\n", "\\N");
                    sb.Append(inactiveTags).Append(cleanText);
                }
                else
                {
                    var before = parsed.Value.Before;
                    var active = parsed.Value.Active;
                    var after = parsed.Value.After;

                    if (!string.IsNullOrEmpty(before))
                    {
                        sb.Append(inactiveTags).Append(before);
                    }

                    string activeTag;
                    if (ApplyGlow)
                    {
                        activeTag = "{\\alpha&H00&\\1c" + ToAssColor(ActiveWordColor) +
                                    "\\bord2\\shad0\\blur4\\3c" + ToAssColor(GlowColor) +
                                    "\\fscx115\\fscy115\\t(0,250,\\fscx100\\fscy100)}";
                    }
                    else
                    {
                        activeTag = "{\\alpha&H00&\\1c" + ToAssColor(ActiveWordColor) +
                                    "\\bord0\\shad0\\blur0\\fscx100\\fscy100}";
                    }

                    sb.Append(activeTag).Append(active);

                    if (!string.IsNullOrEmpty(after))
                    {
                        sb.Append(inactiveTags).Append(after);
                    }
                }

                newSub.Text = sb.ToString();
                result.Add(newSub);
            }
            return result;
        }

        private List<Paragraph> TryAutoSequenceByWords(Paragraph sub)
        {
            var cleanText = Utilities.RemoveSsaTags(sub.Text);
            if (string.IsNullOrWhiteSpace(cleanText))
            {
                return null;
            }
            cleanText = cleanText.Replace("\r\n", "\n").Replace("\r", "\n");

            var matches = Regex.Matches(cleanText, @"\S+|\s+");
            var tokens = new List<string>(matches.Count);
            foreach (Match m in matches)
            {
                tokens.Add(m.Value);
            }

            var wordCount = tokens.Count(t => !string.IsNullOrWhiteSpace(t));
            if (wordCount == 0)
            {
                return null;
            }

            var totalMs = sub.Duration.TotalMilliseconds;
            var msPerWord = totalMs / wordCount;

            string posTags = AssaEffectUtil.ExtractPositionalTags(sub.Text);
            string inactiveTags = $"{{\\alpha&H{255 - InactiveWordColor.A:X2}&\\1c{ToAssColor(InactiveWordColor)}\\bord0\\shad0\\blur0\\fscx100\\fscy100}}";

            string activeTags;
            if (ApplyGlow)
            {
                activeTags = "{\\alpha&H00&\\1c" + ToAssColor(ActiveWordColor) +
                             "\\bord2\\shad0\\blur4\\3c" + ToAssColor(GlowColor) +
                             "\\fscx115\\fscy115\\t(0,250,\\fscx100\\fscy100)}";
            }
            else
            {
                activeTags = "{\\alpha&H00&\\1c" + ToAssColor(ActiveWordColor) +
                             "\\bord0\\shad0\\blur0\\fscx100\\fscy100}";
            }

            var result = new List<Paragraph>();
            var sb = new StringBuilder();

            for (int w = 0; w < wordCount; w++)
            {
                var line = new Paragraph(sub, generateNewId: true);
                line.StartTime = new TimeCode(sub.StartTime.TotalMilliseconds + w * msPerWord);
                line.EndTime = w == wordCount - 1
                    ? new TimeCode(sub.EndTime.TotalMilliseconds)
                    : new TimeCode(sub.StartTime.TotalMilliseconds + (w + 1) * msPerWord);

                sb.Clear();
                if (!string.IsNullOrEmpty(posTags))
                {
                    sb.Append(AssaEffectUtil.AdjustMoveForSegment(
                        posTags, w * msPerWord, line.EndTime.TotalMilliseconds - line.StartTime.TotalMilliseconds, totalMs));
                }

                var activeWordIndex = RightToLeft ? wordCount - 1 - w : w;

                string currentColor = null;
                int localWordCounter = 0;

                foreach (var token in tokens)
                {
                    if (string.IsNullOrWhiteSpace(token))
                    {
                        if (token.IndexOf('\n') >= 0)
                        {
                            var parts = token.Split(new[] { '\n' });
                            for (var p = 0; p < parts.Length; p++)
                            {
                                if (parts[p].Length > 0)
                                {
                                    if (currentColor != inactiveTags)
                                    {
                                        sb.Append(inactiveTags);
                                        currentColor = inactiveTags;
                                    }
                                    sb.Append(parts[p]);
                                }
                                if (p < parts.Length - 1)
                                {
                                    sb.Append(@"\N");
                                    currentColor = null;
                                }
                            }
                        }
                        else
                        {
                            if (currentColor != inactiveTags)
                            {
                                sb.Append(inactiveTags);
                                currentColor = inactiveTags;
                            }
                            sb.Append(token);
                        }
                        continue;
                    }

                    var colorTag = localWordCounter == activeWordIndex ? activeTags : inactiveTags;
                    if (colorTag != currentColor)
                    {
                        sb.Append(colorTag);
                        currentColor = colorTag;
                    }
                    sb.Append(token);
                    localWordCounter++;
                }

                line.Text = sb.ToString();
                result.Add(line);
            }

            return result;
        }

        private static (string Before, string Active, string After)? ParseActiveWord(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }
            var segments = BuildSegments(text);
            if (segments.Count == 0)
            {
                return null;
            }

            for (int i = 0; i < segments.Count; i++)
            {
                if (UnderlineTagRegex.IsMatch(segments[i].Tags)
                    && !string.IsNullOrWhiteSpace(segments[i].Text))
                {
                    return BuildResult(segments, i);
                }
            }

            var colorCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var segment in segments)
            {
                var m = PrimaryColorTagRegex.Match(segment.Tags);
                if (m.Success)
                {
                    string c = m.Groups[1].Value.ToUpperInvariant();
                    if (!colorCounts.TryGetValue(c, out int cnt))
                    {
                        cnt = 0;
                    }
                    colorCounts[c] = cnt + 1;
                }
            }
            if (colorCounts.Count == 0)
            {
                return null;
            }

            string highlightColor;
            if (colorCounts.Count == 1)
            {
                var singleColor = colorCounts.Keys.First();
                if (!IsColorfulAssColor(singleColor))
                {
                    return null;
                }
                highlightColor = singleColor;
            }
            else
            {
                highlightColor = colorCounts
                    .OrderBy(p => p.Value)
                    .ThenByDescending(p => IsColorfulAssColor(p.Key))
                    .First().Key;
            }

            for (int i = 0; i < segments.Count; i++)
            {
                var m = PrimaryColorTagRegex.Match(segments[i].Tags);
                if (m.Success
                    && m.Groups[1].Value.Equals(highlightColor, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(segments[i].Text))
                {
                    return BuildResult(segments, i);
                }
            }
            return null;
        }

        private static (string Before, string Active, string After) BuildResult(
            List<(string Tags, string Text)> segments, int activeIdx)
        {
            string before = string.Concat(segments.Take(activeIdx).Select(s => s.Text));
            string rawActive = segments[activeIdx].Text;
            string after = string.Concat(segments.Skip(activeIdx + 1).Select(s => s.Text));
            string active = rawActive.Trim();
            int leadingLength = rawActive.Length - rawActive.TrimStart().Length;
            string leadingSpaces = rawActive.Substring(0, leadingLength);
            int trailingStart = rawActive.TrimEnd().Length;
            string trailingSpaces = rawActive.Substring(trailingStart);
            return (before + leadingSpaces, active, trailingSpaces + after);
        }

        private static List<(string Tags, string Text)> BuildSegments(string text)
        {
            var result = new List<(string Tags, string Text)>();
            var tags = new StringBuilder();
            int pos = 0;
            while (pos < text.Length)
            {
                tags.Clear();
                while (pos < text.Length && text[pos] == '{')
                {
                    int end = text.IndexOf('}', pos);
                    if (end < 0)
                    {
                        break;
                    }
                    tags.Append(text, pos, end - pos + 1);
                    pos = end + 1;
                }
                int textStart = pos;
                while (pos < text.Length && text[pos] != '{')
                {
                    pos++;
                }
                if (pos == textStart && pos < text.Length)
                {
                    pos = text.Length;
                }
                string plainText = text.Substring(textStart, pos - textStart);
                if (tags.Length > 0 || !string.IsNullOrEmpty(plainText))
                {
                    result.Add((tags.ToString(), plainText));
                }
            }
            return result;
        }

        private static bool IsColorfulAssColor(string assColor)
        {
            string hex = assColor.Replace("&", "").Replace("H", "").ToUpperInvariant();
            if (hex.Length != 6)
            {
                return false;
            }
            int b = Convert.ToInt32(hex.Substring(0, 2), 16);
            int g = Convert.ToInt32(hex.Substring(2, 2), 16);
            int r = Convert.ToInt32(hex.Substring(4, 2), 16);
            return Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 40;
        }
    }
}
