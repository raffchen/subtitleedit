using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Cinematic title reveal: letter spacing animates from wide tracking to normal while the
    /// text resolves from a soft blur into focus, with a slow fade. Long lines get a mirrored
    /// defocus/tracking-out exit. Coordinate-free, so it works at any script resolution.
    /// </summary>
    public class AdvancedEffectCinematicTitle : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();

            foreach (var sub in subtitles)
            {
                int durationMs = (int)sub.Duration.TotalMilliseconds;
                if (durationMs <= 0 || string.IsNullOrWhiteSpace(sub.Text))
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                int revealMs = System.Math.Min(1200, durationMs / 2);
                int fadeInMs = System.Math.Min(700, durationMs / 3);
                int fadeOutMs = System.Math.Min(500, durationMs / 4);

                var tags = $"{{\\fad({fadeInMs},{fadeOutMs})\\fsp20\\blur16" +
                           $"\\t(0,{revealMs},\\fsp0\\blur0)";

                const int exitMs = 800;
                if (durationMs > revealMs + exitMs + 500)
                {
                    tags += $"\\t({durationMs - exitMs},{durationMs},\\fsp12\\blur10)";
                }
                tags += "}";

                var title = new Paragraph(sub, generateNewId: true);
                title.Text = tags + sub.Text;
                result.Add(title);
            }

            return result;
        }
    }
}
