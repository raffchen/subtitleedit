using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;
using System.Text;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Karaoke-style progressive color reveal: produces N sequential subtitle entries where entry i
    /// has characters 0..i in white and the remaining characters dimmed, batching consecutive
    /// same-color characters to keep the output compact.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectKaraoke : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        private const string HighlightColor = @"{\1c&HFFFFFF&}";
        private const string DimColor = @"{\1c&H808080&}";

        /// <summary>
        /// When true, reveal the characters from the end of the text towards the start so the
        /// highlight progresses visually right-to-left.
        /// </summary>
        public bool RightToLeft { get; set; }

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            foreach (var subtitle in subtitles)
            {
                var cleanText = Utilities.RemoveSsaTags(subtitle.Text);
                if (string.IsNullOrEmpty(cleanText))
                {
                    result.Add(AssaEffectUtil.PassThrough(subtitle));
                    continue;
                }

                var chars = cleanText
                    .Replace("\r\n", "\n")
                    .Replace("\r", "\n")
                    .ToCharArray();
                var charCount = chars.Length;
                var totalMs = subtitle.Duration.TotalMilliseconds;
                var msPerChar = totalMs / charCount;

                for (var i = 0; i < charCount; i++)
                {
                    var line = new Paragraph(subtitle, generateNewId: true);
                    line.StartTime = new TimeCode(subtitle.StartTime.TotalMilliseconds + i * msPerChar);
                    line.EndTime = i == charCount - 1
                        ? new TimeCode(subtitle.EndTime.TotalMilliseconds)
                        : new TimeCode(subtitle.StartTime.TotalMilliseconds + (i + 1) * msPerChar);
                    line.Text = BuildKaraokeText(chars, i, RightToLeft);
                    result.Add(line);
                }
            }
            return result;
        }

        private static string BuildKaraokeText(char[] chars, int step, bool rightToLeft)
        {
            var sb = new StringBuilder(chars.Length * 12);
            string currentColor = null;

            var revealFromEnd = chars.Length - 1 - step;

            for (var j = 0; j < chars.Length; j++)
            {
                if (chars[j] == '\n')
                {
                    sb.Append("\\N");
                    currentColor = null;
                    continue;
                }

                var highlight = rightToLeft ? j >= revealFromEnd : j <= step;
                var color = highlight ? HighlightColor : DimColor;
                if (color != currentColor)
                {
                    sb.Append(color);
                    currentColor = color;
                }
                sb.Append(chars[j]);
            }

            return sb.ToString();
        }
    }
}
