using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// End credits scroll: rolls each subtitle line upward from below the screen.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectEndCreditsScroll : IAdvancedEffectDisplay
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

            double travelDurationMs = 12000;
            double leadTimeMs = 500;
            int internalLineSpacing = 60;

            int yStartBase = screenHeight + 20;
            int yEndBase = -150;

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
                    charLine.EndTime = new TimeCode(startTimeMs + travelDurationMs);

                    int yOffset = i * internalLineSpacing;
                    string tags =
                        $@"\an8\fad(300,300)" +
                        $@"\move({centerX},{yStartBase + yOffset},{centerX},{yEndBase + yOffset},0,{(int)travelDurationMs})";

                    charLine.Text = "{" + tags + "}" + lines[i].Trim();
                    result.Add(charLine);
                }
            }

            return result;
        }
    }
}
