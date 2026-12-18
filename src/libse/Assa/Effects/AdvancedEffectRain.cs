using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Rain effect: layered falling drops across the screen, capped at MaxGeneratedEvents.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectRain : IAdvancedEffectDisplay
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

            int screenWidth = width > 0 ? width : 1280;
            int screenHeight = height > 0 ? height : 720;

            var globalStart = subtitles.OrderBy(s => s.StartTime.TotalMilliseconds).First().StartTime;
            var globalEnd = subtitles.OrderByDescending(s => s.EndTime.TotalMilliseconds).First().EndTime;
            double totalVideoMs = globalEnd.TotalMilliseconds - globalStart.TotalMilliseconds;

            int dropCount = 350;

            for (int i = 0; i < dropCount && result.Count < AssaEffectUtil.MaxGeneratedEvents; i++)
            {
                double currentTimeMs = 0;
                while (currentTimeMs < totalVideoMs && result.Count < AssaEffectUtil.MaxGeneratedEvents)
                {
                    var drop = new Paragraph();

                    int layerRoll = rng.Next(0, 100);
                    int fallDuration, dropWidth, dropLength, alpha;
                    double blur;
                    string color;

                    if (layerRoll < 60)
                    {
                        fallDuration = rng.Next(2500, 3500);
                        dropWidth = rng.Next(4, 8);
                        dropLength = rng.Next(80, 150);
                        blur = 0.2;
                        alpha = 180;
                        color = "&HA0A0A0&";
                    }
                    else if (layerRoll < 90)
                    {
                        fallDuration = rng.Next(1200, 1800);
                        dropWidth = rng.Next(10, 18);
                        dropLength = rng.Next(200, 350);
                        blur = 0.8;
                        alpha = 100;
                        color = "&HD0D0D0&";
                    }
                    else
                    {
                        fallDuration = rng.Next(600, 900);
                        dropWidth = rng.Next(25, 45);
                        dropLength = rng.Next(500, 800);
                        blur = 3.5;
                        alpha = 60;
                        color = "&HFFFFFF&";
                    }

                    var dropStart = new TimeCode(globalStart.TotalMilliseconds + currentTimeMs);
                    drop.StartTime = dropStart;
                    drop.EndTime = new TimeCode(dropStart.TotalMilliseconds + fallDuration);

                    if (drop.StartTime.TotalMilliseconds >= globalEnd.TotalMilliseconds)
                    {
                        break;
                    }

                    int startX = rng.Next(-100, screenWidth + 100);
                    int endX = startX + rng.Next(15, 40);

                    string hexAlpha = alpha.ToString("X2");
                    string tags = $@"\an5\bord0\shad0\blur{AssaEffectUtil.Tag(blur)}\1c{color}\alpha&H{hexAlpha}&\fad(150,150)" +
                                  $@"\fscx{dropWidth}\fscy{dropLength}" +
                                  $@"\move({startX},-100,{endX},{screenHeight + 100})";

                    drop.Text = "{" + tags + "}·";
                    result.Add(drop);

                    currentTimeMs += fallDuration * (0.35 + 0.65 * rng.NextDouble());
                }
            }

            result.AddRange(subtitles.Select(AssaEffectUtil.PassThrough));
            return result;
        }
    }
}
