using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Star Wars style perspective scroll in yellow.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectStarWarsScroll : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            if (subtitles.Count == 0)
            {
                return result;
            }

            int screenWidth = width > 0 ? width : 1356;
            int screenHeight = height > 0 ? height : 678;
            int centerX = screenWidth / 2;

            string swYellow = "&H00D7FF&";
            double travelDurationMs = 25000;
            double leadTimeMs = 1500;
            int internalLineSpacing = 80;

            int yStartBase = screenHeight + 50;
            int yEndBase = -300;

            foreach (var sub in subtitles)
            {
                string processedText = sub.Text.Replace("\\N", "\n").Replace("\\n", "\n");
                var clean = Utilities.RemoveSsaTags(processedText);
                if (string.IsNullOrWhiteSpace(clean))
                {
                    continue;
                }

                var lines = clean.Split(new[] { "\n" }, StringSplitOptions.RemoveEmptyEntries);

                for (int i = 0; i < lines.Length; i++)
                {
                    var charLine = new Paragraph(sub, generateNewId: true);

                    double startTimeMs = sub.StartTime.TotalMilliseconds - leadTimeMs;
                    if (startTimeMs < 0)
                    {
                        startTimeMs = 0;
                    }

                    charLine.StartTime = new TimeCode(startTimeMs);
                    charLine.EndTime = new TimeCode(startTimeMs + travelDurationMs + 2000);

                    int yOffset = i * internalLineSpacing;
                    string tags =
                        $@"\an5\b1\bord2\blur0.6\1c{swYellow}" +
                        $@"\frx52" +
                        $@"\fad(1200,0)" +
                        $@"\fscx140\fscy105" +
                        $@"\move({centerX},{yStartBase + yOffset},{centerX},{yEndBase + yOffset},0,{(int)travelDurationMs})" +
                        $@"\t(0,{(int)travelDurationMs},\fscx35\fscy20)" +
                        $@"\t({(int)(travelDurationMs * 0.6)},{(int)(travelDurationMs * 0.9)},\alpha&HFF&)";

                    charLine.Text = "{" + tags + "}" + lines[i].Trim();
                    result.Add(charLine);
                }
            }

            return result;
        }
    }
}
