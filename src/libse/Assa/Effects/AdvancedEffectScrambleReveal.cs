using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Scramble reveal: entry i shows the correct characters at positions 0..i and deterministic
    /// random placeholder characters at the remaining positions.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectScrambleReveal : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        private static readonly char[] ScramblePool =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789#@$%&".ToCharArray();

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

                var rng = new Random(subtitle.Text.GetHashCode());
                var scrambled = new char[charCount];
                for (var k = 0; k < charCount; k++)
                {
                    scrambled[k] = chars[k] == '\n' || chars[k] == ' '
                        ? chars[k]
                        : ScramblePool[rng.Next(ScramblePool.Length)];
                }

                for (var i = 0; i < charCount; i++)
                {
                    var line = new Paragraph(subtitle, generateNewId: true);
                    line.StartTime = new TimeCode(subtitle.StartTime.TotalMilliseconds + i * msPerChar);
                    line.EndTime = i == charCount - 1
                        ? new TimeCode(subtitle.EndTime.TotalMilliseconds)
                        : new TimeCode(subtitle.StartTime.TotalMilliseconds + (i + 1) * msPerChar);
                    line.Text = BuildScrambledText(chars, scrambled, i);
                    result.Add(line);
                }
            }
            return result;
        }

        private static string BuildScrambledText(char[] real, char[] scrambled, int revealedUpTo)
        {
            var sb = new StringBuilder(real.Length);
            for (var j = 0; j < real.Length; j++)
            {
                if (real[j] == '\n')
                {
                    sb.Append("\\N");
                    continue;
                }
                sb.Append(j <= revealedUpTo ? real[j] : scrambled[j]);
            }
            return sb.ToString();
        }
    }
}
