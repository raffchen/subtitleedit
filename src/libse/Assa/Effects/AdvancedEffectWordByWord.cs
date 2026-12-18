using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Reveals text one word at a time: produces N sequential subtitle entries where entry i
    /// shows the first i+1 words and spans 1/N of the original duration.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectWordByWord : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            foreach (var subtitle in subtitles)
            {
                var cleanText = Utilities.RemoveSsaTags(subtitle.Text)
                    .Replace("\r\n", " ")
                    .Replace("\r", " ")
                    .Replace("\n", " ");

                if (string.IsNullOrWhiteSpace(cleanText))
                {
                    result.Add(AssaEffectUtil.PassThrough(subtitle));
                    continue;
                }

                var words = cleanText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length <= 1)
                {
                    result.Add(AssaEffectUtil.PassThrough(subtitle));
                    continue;
                }

                var totalMs = subtitle.Duration.TotalMilliseconds;
                var msPerWord = totalMs / words.Length;

                for (var i = 0; i < words.Length; i++)
                {
                    var line = new Paragraph(subtitle, generateNewId: true);
                    line.StartTime = new TimeCode(subtitle.StartTime.TotalMilliseconds + i * msPerWord);
                    line.EndTime = i == words.Length - 1
                        ? new TimeCode(subtitle.EndTime.TotalMilliseconds)
                        : new TimeCode(subtitle.StartTime.TotalMilliseconds + (i + 1) * msPerWord);
                    line.Text = string.Join(" ", words, 0, i + 1);
                    result.Add(line);
                }
            }
            return result;
        }
    }
}
