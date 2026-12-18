using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Bounce-in effect: each character springs in one at a time (staggered left to right)
    /// using elastic scale physics - 0% -> 140% -> 85% -> 110% -> 100%.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectBounceIn : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            var sb = new StringBuilder();

            foreach (var sub in subtitles)
            {
                var cleanText = Utilities.RemoveSsaTags(sub.Text);
                if (string.IsNullOrEmpty(cleanText))
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                var chars = cleanText.Replace("\r\n", "\n").Replace("\r", "\n").ToCharArray();
                int nonSpaceCount = chars.Count(c => c != ' ' && c != '\n');
                int staggerMs = nonSpaceCount > 0
                    ? (int)Math.Max(20, Math.Min(80, sub.Duration.TotalMilliseconds / 3.0 / nonSpaceCount))
                    : 50;

                double maxStartOffsetMs = Math.Max(0, sub.Duration.TotalMilliseconds - 500);
                int visibleIndex = 0;

                for (int i = 0; i < chars.Length; i++)
                {
                    if (chars[i] == ' ' || chars[i] == '\n')
                    {
                        continue;
                    }

                    var line = new Paragraph(sub, generateNewId: true);
                    line.StartTime = new TimeCode(sub.StartTime.TotalMilliseconds +
                        Math.Min(visibleIndex * staggerMs, maxStartOffsetMs));
                    line.EndTime = new TimeCode(sub.EndTime.TotalMilliseconds);
                    visibleIndex++;

                    sb.Clear();
                    for (int j = 0; j < chars.Length; j++)
                    {
                        if (chars[j] == '\n')
                        {
                            sb.Append("\\N");
                            continue;
                        }

                        if (j == i)
                        {
                            sb.Append("{\\alpha&H00&\\fscx0\\fscy0" +
                                      "\\t(0,180,\\fscx140\\fscy140)" +
                                      "\\t(180,300,\\fscx85\\fscy85)" +
                                      "\\t(300,420,\\fscx110\\fscy110)" +
                                      "\\t(420,500,\\fscx100\\fscy100)}");
                        }
                        else
                        {
                            sb.Append("{\\alpha&HFF&\\fscx100\\fscy100}");
                        }

                        sb.Append(chars[j]);
                    }

                    line.Text = sb.ToString();
                    result.Add(line);
                }
            }

            return result;
        }
    }
}
