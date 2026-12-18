using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Fireflies effect: warm-yellow glowing dots that drift across the screen and blink.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectFireflies : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;
        public int FireflyCount { get; set; } = 60;

        private static readonly string[] CoreColors = { "&H00FFFF&", "&H00E8FF&", "&H00D7FF&", "&H00C0FF&" };

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            if (subtitles.Count == 0)
            {
                return result;
            }

            var rng = new Random(subtitles[0].Text.GetHashCode());
            int w = width > 80 ? width : 1280;
            int h = height > 80 ? height : 720;

            var globalStart = subtitles.OrderBy(s => s.StartTime.TotalMilliseconds).First().StartTime;
            var globalEnd = subtitles.OrderByDescending(s => s.EndTime.TotalMilliseconds).First().EndTime;
            double totalVideoMs = globalEnd.TotalMilliseconds - globalStart.TotalMilliseconds;

            for (int i = 0; i < FireflyCount && result.Count < AssaEffectUtil.MaxGeneratedEvents; i++)
            {
                double currentTimeMs = rng.Next(0, 3000) + (i * 30);

                while (currentTimeMs < totalVideoMs && result.Count < AssaEffectUtil.MaxGeneratedEvents)
                {
                    var fly = new Paragraph();

                    int layerRoll = rng.Next(0, 100);
                    int size, alpha;
                    double glowBorder, glowBlur;

                    if (layerRoll < 55)
                    {
                        size = rng.Next(8, 20);
                        glowBorder = 1.0;
                        glowBlur = 2.5;
                        alpha = 0xA0;
                    }
                    else if (layerRoll < 85)
                    {
                        size = rng.Next(22, 42);
                        glowBorder = 2.5;
                        glowBlur = 5.5;
                        alpha = 0x40;
                    }
                    else
                    {
                        size = rng.Next(45, 75);
                        glowBorder = 4.5;
                        glowBlur = 10.0;
                        alpha = 0x20;
                    }

                    int flightDuration = rng.Next(1800, 5500);
                    var flyStart = new TimeCode(globalStart.TotalMilliseconds + currentTimeMs);
                    fly.StartTime = flyStart;
                    fly.EndTime = new TimeCode(flyStart.TotalMilliseconds + flightDuration);

                    if (fly.StartTime.TotalMilliseconds >= globalEnd.TotalMilliseconds)
                    {
                        break;
                    }

                    int startX = rng.Next(40, w - 40);
                    int startY = rng.Next(40, h - 40);
                    int endX = Clamp(startX + rng.Next(-200, 201), 40, w - 40);
                    int endY = Clamp(startY + rng.Next(-130, 131), 40, h - 40);

                    string color = CoreColors[rng.Next(CoreColors.Length)];
                    string hexAlpha = alpha.ToString("X2");
                    int fadeDur = rng.Next(400, 900);

                    int pulseTime = flightDuration / 2;
                    int maxBlur = (int)(glowBlur * 1.7);
                    int minBlur = (int)(glowBlur * 0.6);

                    string tags =
                        $"\\an5\\bord{AssaEffectUtil.Tag(glowBorder)}\\shad0\\3c&H00FFFF&\\blur{(int)glowBlur}" +
                        $"\\1c{color}\\alpha&H{hexAlpha}&\\fad({fadeDur},{fadeDur})" +
                        $"\\fscx{size}\\fscy{size}" +
                        $"\\move({startX},{startY},{endX},{endY})" +
                        $"\\t(0,{pulseTime},\\blur{maxBlur})\\t({pulseTime},{flightDuration},\\blur{minBlur})";

                    fly.Text = "{" + tags + "}•";
                    result.Add(fly);

                    currentTimeMs += flightDuration + rng.Next(300, 2000);
                }
            }

            result.AddRange(subtitles.Select(AssaEffectUtil.PassThrough));
            return result;
        }

        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}
