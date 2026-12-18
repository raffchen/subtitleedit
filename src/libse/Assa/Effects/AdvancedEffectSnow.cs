using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Snow effect: layered falling snowflakes with drift, rotation and glow.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectSnow : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;
        public int FlakeCount { get; set; } = 200;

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

            for (int i = 0; i < FlakeCount && result.Count < AssaEffectUtil.MaxGeneratedEvents; i++)
            {
                double currentTimeMs = rng.Next(0, 5000) + (i * 20);

                while (currentTimeMs < totalVideoMs && result.Count < AssaEffectUtil.MaxGeneratedEvents)
                {
                    var flake = new Paragraph();

                    int layerRoll = rng.Next(0, 100);
                    int fallDuration, size, alpha, xDrift;
                    double glowBorder, glowBlur;

                    if (layerRoll < 70)
                    {
                        fallDuration = rng.Next(10000, 15000);
                        size = rng.Next(10, 25);
                        glowBorder = 0.8;
                        glowBlur = 1.5;
                        alpha = 180;
                        xDrift = rng.Next(-50, 50);
                    }
                    else if (layerRoll < 95)
                    {
                        fallDuration = rng.Next(6000, 9000);
                        size = rng.Next(30, 50);
                        glowBorder = 1.5;
                        glowBlur = 2.5;
                        alpha = 100;
                        xDrift = rng.Next(-100, 100);
                    }
                    else
                    {
                        fallDuration = rng.Next(4000, 6000);
                        size = rng.Next(60, 110);
                        glowBorder = 3.0;
                        glowBlur = 6.0;
                        alpha = 60;
                        xDrift = rng.Next(-160, 160);
                    }

                    var flakeStart = new TimeCode(globalStart.TotalMilliseconds + currentTimeMs);
                    flake.StartTime = flakeStart;
                    flake.EndTime = new TimeCode(flakeStart.TotalMilliseconds + fallDuration);

                    if (flake.StartTime.TotalMilliseconds >= globalEnd.TotalMilliseconds)
                    {
                        break;
                    }

                    int startX = rng.Next(-100, screenWidth + 100);
                    int endX = startX + xDrift;

                    int startRotation = rng.Next(0, 360);
                    int endRotation = startRotation + rng.Next(-270, 270);

                    string hexAlpha = alpha.ToString("X2");
                    string tags = $@"\an5\bord{AssaEffectUtil.Tag(glowBorder)}\shad0\3c&HFFFFFF&\blur{AssaEffectUtil.Tag(glowBlur)}\1c&HFFFFFF&\alpha&H{hexAlpha}&\fad(1200,1200)" +
                                  $@"\fscx{size}\fscy{size}\frz{startRotation}\t(0,{fallDuration},\frz{endRotation})" +
                                  $@"\move({startX},-50,{endX},{screenHeight + 50})";

                    flake.Text = "{" + tags + "}•";
                    result.Add(flake);

                    currentTimeMs += fallDuration + rng.Next(0, 2000);
                }
            }

            result.AddRange(subtitles.Select(AssaEffectUtil.PassThrough));
            return result;
        }
    }
}
