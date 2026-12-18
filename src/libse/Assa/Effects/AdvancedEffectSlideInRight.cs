using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Slide-in from right + slide-out to right: subtitle flies in from off-screen right,
    /// holds at its natural position, then exits back off-screen to the right.
    /// </summary>
    public class AdvancedEffectSlideInRight : IAdvancedEffectDisplay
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
            int cx = w / 2;
            int cy = h - 60;
            int offscreenX = w * 2;

            foreach (var sub in subtitles)
            {
                int durationMs = (int)sub.Duration.TotalMilliseconds;
                int slideMs = Math.Max(0, (int)Math.Min(400, durationMs / 3.0));
                var text = AssaEffectUtil.RemovePositionTags(sub.Text);

                var inSub = new Paragraph(sub, generateNewId: true);
                inSub.StartTime = new TimeCode(sub.StartTime.TotalMilliseconds);
                inSub.EndTime = new TimeCode(sub.StartTime.TotalMilliseconds + slideMs);
                inSub.Text = $"{{\\an2\\move({offscreenX},{cy},{cx},{cy},0,{slideMs})}}" + text;
                result.Add(inSub);

                var holdSub = new Paragraph(sub, generateNewId: true);
                holdSub.StartTime = new TimeCode(sub.StartTime.TotalMilliseconds + slideMs);
                holdSub.EndTime = new TimeCode(sub.EndTime.TotalMilliseconds - slideMs);
                holdSub.Text = $"{{\\an2\\pos({cx},{cy})}}" + text;
                result.Add(holdSub);

                var outSub = new Paragraph(sub, generateNewId: true);
                outSub.StartTime = new TimeCode(sub.EndTime.TotalMilliseconds - slideMs);
                outSub.EndTime = new TimeCode(sub.EndTime.TotalMilliseconds);
                outSub.Text = $"{{\\an2\\move({cx},{cy},{offscreenX},{cy},0,{slideMs})}}" + text;
                result.Add(outSub);
            }

            return result;
        }
    }
}
