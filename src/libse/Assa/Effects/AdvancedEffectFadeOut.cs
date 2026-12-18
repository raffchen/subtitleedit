using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Fade-out to black: a full-screen black overlay fades in over the line duration.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectFadeOut : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            if (subtitles.Count == 0)
            {
                return result;
            }

            int w = width > 0 ? width : 1280;
            int h = height > 0 ? height : 720;

            foreach (var sub in subtitles)
            {
                result.Add(CreateBlackOverlay(sub.StartTime, sub.Duration.TotalMilliseconds, w, h));
                result.Add(AssaEffectUtil.PassThrough(sub));
            }

            return result;
        }

        private Paragraph CreateBlackOverlay(TimeCode lineStart, double durationMs, int w, int h)
        {
            var fadeOut = new Paragraph();
            fadeOut.StartTime = new TimeCode(lineStart.TotalMilliseconds);
            fadeOut.EndTime = new TimeCode(lineStart.TotalMilliseconds + durationMs);

            // Layer is a Dialogue-line field, not an override tag.
            fadeOut.Layer = 10;

            string drawBox = $"m 0 0 l {w} 0 l {w} {h} l 0 {h}";
            fadeOut.Text = "{\\p1\\an7\\pos(0,0)\\bord0\\shad0\\1c&H000000&\\fad(" + (int)Math.Round(durationMs) + ",0)}" + drawBox;

            return fadeOut;
        }
    }
}
