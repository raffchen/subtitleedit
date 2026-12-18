using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Fade-in / fade-out: subtitle fades in at the start and fades out at the end
    /// using the ASS \fad tag applied directly to each subtitle line.
    /// </summary>
    public class AdvancedEffectFadeInOut : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            if (subtitles.Count == 0)
            {
                return result;
            }

            foreach (var sub in subtitles)
            {
                int durationMs = (int)sub.Duration.TotalMilliseconds;
                int fadeMs = Math.Max(0, (int)Math.Min(500, durationMs / 3.0));

                var fadeSub = new Paragraph(sub, generateNewId: true);
                fadeSub.Text = $"{{\\fad({fadeMs},{fadeMs})}}" + sub.Text;
                result.Add(fadeSub);
            }

            return result;
        }
    }
}
