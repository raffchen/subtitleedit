using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Reveals text one character at a time: produces N sequential subtitle entries where entry i
    /// shows the first i+1 characters and spans 1/N of the original duration.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectTypewriter : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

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

                var chars = cleanText.ToCharArray();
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
                    line.Text = new string(chars, 0, i + 1)
                        .Replace("\r\n", "\\N")
                        .Replace("\r", "\\N")
                        .Replace("\n", "\\N");
                    result.Add(line);
                }
            }
            return result;
        }
    }
}
