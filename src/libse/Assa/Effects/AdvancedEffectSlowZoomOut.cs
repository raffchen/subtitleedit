using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Slow zoom-out: each subtitle starts at 110% scale and smoothly eases down to 100%
    /// over the full subtitle duration.
    /// </summary>
    public class AdvancedEffectSlowZoomOut : IAdvancedEffectDisplay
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
                var newSub = new Paragraph(sub, generateNewId: true);
                int durationMs = (int)sub.Duration.TotalMilliseconds;
                newSub.Text = $"{{\\fscx110\\fscy110\\t(0,{durationMs},\\fscx100\\fscy100)}}" + sub.Text;
                result.Add(newSub);
            }

            return result;
        }
    }
}
