using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Splits a line into words and line breaks for the word-by-word caption styles (highlight
    /// box, single word pop, bold captions), and times each word by its length - a long word is
    /// spoken longer than "a", which an even split ignores.
    /// Ported from Subtitle Edit v5 (CaptionWords), adapted to v4 Paragraph.
    /// </summary>
    public sealed class CaptionWords
    {
        private static readonly Regex TokenRegex = new Regex(@"\n|[^\S\n]+|\S+", RegexOptions.Compiled);

        public sealed class Token
        {
            public string Text { get; set; }
            public bool IsWord { get; set; }
            public bool IsLineBreak { get; set; }
            public int WordIndex { get; set; } = -1;
        }

        public List<Token> Tokens { get; } = new List<Token>();
        public List<string> Words { get; } = new List<string>();

        /// <summary>Word i is active from WordStartMs[i] to WordStartMs[i + 1] (ms from the line start).</summary>
        public double[] WordStartMs { get; private set; } = new double[0];

        public static CaptionWords Parse(Paragraph line, bool upperCase)
        {
            var text = HtmlUtil.RemoveHtmlTags(Utilities.RemoveSsaTags(line.Text ?? string.Empty), true)
                .Replace("\\N", "\n").Replace("\\n", "\n").Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            if (upperCase)
            {
                text = text.ToUpper(CultureInfo.CurrentCulture);
            }

            var result = new CaptionWords();
            foreach (Match m in TokenRegex.Matches(text))
            {
                if (m.Value == "\n")
                {
                    result.Tokens.Add(new Token { Text = "\\N", IsLineBreak = true });
                }
                else if (string.IsNullOrWhiteSpace(m.Value))
                {
                    result.Tokens.Add(new Token { Text = " " });
                }
                else
                {
                    result.Tokens.Add(new Token { Text = EscapeBraces(m.Value), IsWord = true, WordIndex = result.Words.Count });
                    result.Words.Add(m.Value);
                }
            }

            if (result.Words.Count == 0)
            {
                return null;
            }

            result.WordStartMs = MakeTiming(result.Words, line.Duration.TotalMilliseconds);
            return result;
        }

        private static double[] MakeTiming(List<string> words, double totalMs)
        {
            // weight = letters + a constant, so short words still get a readable slice
            var weights = new double[words.Count];
            var sum = 0.0;
            for (var i = 0; i < words.Count; i++)
            {
                weights[i] = words[i].Length + 2.0;
                sum += weights[i];
            }

            var starts = new double[words.Count + 1];
            for (var i = 0; i < words.Count; i++)
            {
                starts[i + 1] = starts[i] + Math.Max(0, totalMs) * weights[i] / sum;
            }

            starts[words.Count] = Math.Max(0, totalMs);
            return starts;
        }

        /// <summary>
        /// A copy of the line covering only word <paramref name="wordIndex"/>'s time slice, with the
        /// line's positioning tags (a \move continues across the slices).
        /// </summary>
        public Paragraph MakeSlice(Paragraph line, int wordIndex, string posTags, out string slicePosTags)
        {
            var slice = new Paragraph(line, generateNewId: true);
            var startMs = WordStartMs[wordIndex];
            var endMs = WordStartMs[wordIndex + 1];
            slice.StartTime = new TimeCode(line.StartTime.TotalMilliseconds + startMs);
            slice.EndTime = wordIndex == Words.Count - 1
                ? new TimeCode(line.EndTime.TotalMilliseconds)
                : new TimeCode(line.StartTime.TotalMilliseconds + endMs);
            slicePosTags = string.IsNullOrEmpty(posTags)
                ? string.Empty
                : AssaEffectUtil.AdjustMoveForSegment(posTags, startMs, endMs - startMs, line.Duration.TotalMilliseconds);
            return slice;
        }

        public static string GetStyleName(Paragraph line) => string.IsNullOrWhiteSpace(line.Style) ? "Default" : line.Style;

        public static SsaStyle GetStyle(string header, Paragraph line) =>
            AdvancedSubStationAlpha.GetSsaStyle(GetStyleName(line), string.IsNullOrEmpty(header) ? AdvancedSubStationAlpha.DefaultHeader : header);

        /// <summary>\fscx/\fscy for a percentage of the style's own scale.</summary>
        public static string Scale(SsaStyle style, double percent) =>
            $"\\fscx{AssaEffectUtil.Tag((double)style.ScaleX * percent / 100)}\\fscy{AssaEffectUtil.Tag((double)style.ScaleY * percent / 100)}";

        public static string ToAssColor(Color color) => AssaEffectUtil.ToAssColor(color);

        // a literal brace would open/close an override block
        private static string EscapeBraces(string s) => s.Replace("{", "(").Replace("}", ")");
    }
}
