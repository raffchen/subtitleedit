using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// TV close effect: the picture collapses to a horizontal line and closes like an old CRT.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectTvClose : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            if (subtitles.Count == 0)
            {
                return result;
            }

            var w = width > 0 ? width : 1280;
            var h = height > 0 ? height : 720;

            foreach (var sub in subtitles)
            {
                var durationMs = sub.Duration.TotalMilliseconds;
                var halfMs = (int)(durationMs / 2);
                var halfH = (h + 1) / 2;

                result.Add(CreateWhiteOverlay(sub.StartTime, halfMs, w, h, halfH));
                result.Add(CreateBar(sub.StartTime, durationMs, halfMs, w, h, startY: -h, endY: -(h - halfH)));
                result.Add(CreateBar(sub.StartTime, durationMs, halfMs, w, h, startY: h, endY: halfH));
                result.Add(AssaEffectUtil.PassThrough(sub));
            }

            return result;
        }

        private static Paragraph CreateWhiteOverlay(TimeCode start, int halfMs, int w, int h, int halfH)
        {
            var overlay = new Paragraph();
            overlay.StartTime = new TimeCode(start.TotalMilliseconds);
            overlay.Layer = 5;
            overlay.EndTime = new TimeCode(start.TotalMilliseconds + halfMs);

            string drawBox = $"m 0 0 l {w} 0 l {w} {h} l 0 {h}";
            overlay.Text = $"{{\\p1\\an7\\pos(0,0)\\bord0\\shad0\\1c&HFFFFFF&\\alpha&HFF&" +
                           $"\\clip(0,0,{w},{h})" +
                           $"\\t(0,{halfMs},\\clip(0,{halfH},{w},{halfH}))" +
                           $"\\t(0,{halfMs},\\alpha&H00&)}}" + drawBox;

            return overlay;
        }

        private static Paragraph CreateBar(TimeCode start, double durationMs, int halfMs, int w, int barH, int startY, int endY)
        {
            var bar = new Paragraph();
            bar.StartTime = new TimeCode(start.TotalMilliseconds);
            bar.Layer = 10;
            bar.EndTime = new TimeCode(start.TotalMilliseconds + durationMs);

            string drawBox = $"m 0 0 l {w} 0 l {w} {barH} l 0 {barH}";
            bar.Text = $"{{\\p1\\an7\\move(0,{startY},0,{endY},0,{halfMs})\\bord0\\shad0\\1c&H000000&}}" + drawBox;

            return bar;
        }
    }
}
