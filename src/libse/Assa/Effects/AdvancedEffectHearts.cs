using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Hearts rain: bezier-drawn hearts fall from the top of the screen in layered depths.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectHearts : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;
        public int HeartCount { get; set; } = 120;

        private static readonly string[] HeartShapes =
        {
            "m 0 -35 b -14 -52 -52 -52 -52 -25 b -52 0 -28 25 0 50 b 28 25 52 0 52 -25 b 52 -52 14 -52 0 -35",
            "m 0 -30 b -10 -50 -58 -48 -58 -20 b -58 4 -30 28 0 52 b 30 28 58 4 58 -20 b 58 -48 10 -50 0 -30",
            "m 0 -42 b -12 -58 -46 -55 -46 -26 b -46 -4 -24 22 0 55 b 24 22 46 -4 46 -26 b 46 -55 12 -58 0 -42",
        };

        private static readonly string[] HeartColors =
        {
            "&H0000FF&", "&H0000CC&", "&H3C14DC&", "&H5A07FF&",
            "&H9314FF&", "&HB469FF&", "&HC1B6FF&", "&H6400E6&",
        };

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            if (subtitles.Count == 0)
            {
                return result;
            }

            int w = width > 0 ? width : 1280;
            int h = height > 0 ? height : 720;

            foreach (var sub in subtitles)
            {
                var rng = new Random(sub.Text.GetHashCode() ^ sub.StartTime.GetHashCode());
                double durationMs = sub.Duration.TotalMilliseconds;

                for (int p = 0; p < HeartCount; p++)
                {
                    double launchMs = Math.Pow(rng.NextDouble(), 0.4) * durationMs * 0.75;

                    int layerRoll = rng.Next(0, 100);
                    int size, alpha;
                    double blur;

                    if (layerRoll < 55)
                    {
                        size = rng.Next(22, 48);
                        blur = 0.3;
                        alpha = 0x70;
                    }
                    else if (layerRoll < 88)
                    {
                        size = rng.Next(45, 95);
                        blur = 0.0;
                        alpha = 0x18;
                    }
                    else
                    {
                        size = rng.Next(90, 148);
                        blur = 1.5;
                        alpha = 0x50;
                    }

                    const double preRollMs = 700;
                    double heartStartOffset = launchMs - preRollMs;
                    double actualDur = durationMs - heartStartOffset;
                    if (actualDur < 600)
                    {
                        continue;
                    }

                    var heart = new Paragraph(sub, generateNewId: true);
                    double startMs = sub.StartTime.TotalMilliseconds + heartStartOffset;
                    heart.StartTime = new TimeCode(startMs < 0 ? 0 : startMs);
                    heart.EndTime = new TimeCode(sub.EndTime.TotalMilliseconds);

                    int startX = rng.Next(-30, w + 30);
                    int drift = rng.Next(-90, 91);
                    int endX = startX + drift;
                    int startY = rng.Next(-(size * 2), -(size / 2));
                    int endY = startY + h + size * 3 + rng.Next(50, 200);

                    int startAngle = rng.Next(0, 360);
                    int tumble = rng.Next(-60, 61);
                    int fadeIn = rng.Next(150, 451);
                    int fadeOut = rng.Next(250, 551);

                    string color = HeartColors[rng.Next(HeartColors.Length)];
                    string shape = HeartShapes[rng.Next(HeartShapes.Length)];
                    string hexAlpha = alpha.ToString("X2");
                    string blurTag = blur > 0 ? $"\\blur{AssaEffectUtil.Tag(blur)}" : "";

                    string tags =
                        $"\\p1\\an5\\1c{color}\\bord0\\shad0{blurTag}\\alpha&H{hexAlpha}&" +
                        $"\\fscx{size}\\fscy{size}" +
                        $"\\frz{startAngle}\\t(0,{(int)actualDur},\\frz{startAngle + tumble})" +
                        $"\\move({startX},{startY},{endX},{endY})" +
                        $"\\fad({fadeIn},{fadeOut})";

                    heart.Layer = -1000;
                    heart.Text = "{" + tags + "}" + shape;
                    result.Add(heart);
                }

                result.Add(AssaEffectUtil.PassThrough(sub));
            }

            return result;
        }
    }
}
