using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Neon burst effect: a glowing neon layer behind a sharp white core, with a quick pop-in.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectNeonBurst : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            if (subtitles.Count == 0)
            {
                return result;
            }

            var rng = new Random(subtitles[0].Text.GetHashCode());

            foreach (var sub in subtitles)
            {
                string[] neonColors = { "&H00FF00&", "&HFFFF00&", "&HFF00FF&", "&H00FFFF&" };
                string chosenColor = neonColors[rng.Next(neonColors.Length)];
                var cleanText = HtmlUtil.RemoveHtmlTags(sub.Text, true);

                var glowLayer = new Paragraph(sub, generateNewId: true);
                glowLayer.Layer = sub.Layer;
                glowLayer.Text = "{\\bord5\\blur8\\shad0\\1c" + chosenColor + "\\3c" + chosenColor + "\\alpha&H60&" +
                                 GetPopTags(0, 150) + "}" + cleanText;

                var coreLayer = new Paragraph(sub, generateNewId: true);
                coreLayer.Layer = sub.Layer + 1;
                coreLayer.Text = "{\\bord2\\blur0.5\\shad0\\1c&HFFFFFF&\\3c" + chosenColor +
                                 GetPopTags(0, 150) + "}" + cleanText;

                result.Add(glowLayer);
                result.Add(coreLayer);
            }

            return result;
        }

        private static string GetPopTags(int startOffset, int duration)
        {
            return $"\\fscx125\\fscy125\\t({startOffset},{duration},\\fscx100\\fscy100)";
        }
    }
}
