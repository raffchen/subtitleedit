using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Typewriter reveal that highlights the currently revealed character with a glow.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectTypewriterWithHighlight : IAdvancedEffectDisplay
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

                var text = cleanText.Replace("\r\n", "\n").Replace("\r", "\n");
                var chars = text.ToCharArray();
                var charCount = chars.Length;
                var msPerChar = subtitle.Duration.TotalMilliseconds / charCount;

                for (var i = 0; i < charCount; i++)
                {
                    var line = new Paragraph(subtitle, generateNewId: true);

                    line.StartTime = new TimeCode(subtitle.StartTime.TotalMilliseconds + i * msPerChar);
                    line.EndTime = i == charCount - 1
                        ? new TimeCode(subtitle.EndTime.TotalMilliseconds)
                        : new TimeCode(subtitle.StartTime.TotalMilliseconds + (i + 1) * msPerChar);

                    string previousText = new string(chars, 0, i).Replace("\n", "\\N");
                    string activeChar = chars[i].ToString().Replace("\n", "\\N");

                    line.Text = "{\\r}" + previousText +
                                "{\\bord3\\blur8\\3c&HFFFFFF&\\1c&HFFFFFF&}" + activeChar;

                    result.Add(line);
                }
            }
            return result;
        }
    }
}
