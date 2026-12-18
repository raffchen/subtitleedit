using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Confetti burst: colorful spinning paper pieces from corner poppers and center bursts.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectConfetti : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;
        public int PieceCount { get; set; } = 150;

        private static readonly string[] ConfettiColors =
        {
            "&H0000FF&", "&H001ECC&", "&HFF0000&", "&HCC1400&", "&H00FF00&",
            "&H00CC22&", "&H00FFFF&", "&H00BBFF&", "&H0066FF&", "&H0033EE&",
            "&HFF00FF&", "&HCC00FF&", "&H8800EE&", "&HFFFF00&", "&HFF8800&",
            "&H00D455&", "&H00FF88&", "&H9900CC&", "&HFF0088&", "&HFFFFFF&",
        };

        private static readonly string[] ConfettiChars = { "■", "◆", "●" };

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

                int originCount = rng.Next(3, 7);
                var originList = new List<(int X, int Y, double AngleMin, double AngleMax, int Weight)>(originCount);

                for (int o = 0; o < originCount; o++)
                {
                    int type = rng.Next(5);
                    int ox, oy, weight;
                    double aMin, aMax;

                    if (type == 0)
                    {
                        ox = rng.Next(w / 10, 9 * w / 10);
                        oy = h + rng.Next(5, 25);
                        aMin = -175.0 + rng.NextDouble() * 20;
                        aMax = aMin + rng.Next(130, 170);
                        weight = rng.Next(18, 38);
                    }
                    else if (type == 1)
                    {
                        ox = rng.Next(-25, 10);
                        oy = rng.Next(h / 6, 5 * h / 6);
                        aMin = -100.0 + rng.NextDouble() * 20;
                        aMax = aMin + rng.Next(160, 200);
                        weight = rng.Next(12, 28);
                    }
                    else if (type == 2)
                    {
                        ox = w + rng.Next(-10, 25);
                        oy = rng.Next(h / 6, 5 * h / 6);
                        aMin = 80.0 + rng.NextDouble() * 20;
                        aMax = aMin + rng.Next(160, 200);
                        weight = rng.Next(12, 28);
                    }
                    else if (type == 3)
                    {
                        ox = rng.Next(w / 5, 4 * w / 5);
                        oy = rng.Next(h / 6, 3 * h / 4);
                        aMin = 0.0;
                        aMax = 360.0;
                        weight = rng.Next(15, 32);
                    }
                    else
                    {
                        ox = rng.Next(w / 8, 7 * w / 8);
                        oy = rng.Next(-20, 15);
                        aMin = 20.0 + rng.NextDouble() * 20;
                        aMax = aMin + rng.Next(100, 140);
                        weight = rng.Next(8, 20);
                    }

                    originList.Add((ox, oy, aMin, aMax, weight));
                }

                var origins = originList.ToArray();
                int totalWeight = origins.Sum(o => o.Weight);

                for (int p = 0; p < PieceCount; p++)
                {
                    int roll = rng.Next(totalWeight);
                    int cumulative = 0;
                    int oi = 0;
                    for (; oi < origins.Length - 1; oi++)
                    {
                        cumulative += origins[oi].Weight;
                        if (roll < cumulative)
                        {
                            break;
                        }
                    }
                    var chosen = origins[oi];
                    int bx = chosen.X;
                    int by = chosen.Y;
                    double aMin = chosen.AngleMin;
                    double aMax = chosen.AngleMax;

                    double delay = Math.Pow(rng.NextDouble(), 1.6) * 450;
                    double pieceDur = durationMs - delay;
                    if (pieceDur < 300)
                    {
                        continue;
                    }

                    var piece = new Paragraph(sub, generateNewId: true);
                    piece.StartTime = new TimeCode(sub.StartTime.TotalMilliseconds + delay);
                    piece.EndTime = new TimeCode(sub.EndTime.TotalMilliseconds);

                    double angleRad = (aMin + rng.NextDouble() * (aMax - aMin)) * Math.PI / 180.0;
                    double travelFactor = Math.Pow(rng.NextDouble(), 0.65);
                    int travel = (int)(h * 0.15 + travelFactor * h * 1.0);
                    double gravFactor = rng.NextDouble() * rng.NextDouble();
                    int gravity = (int)(gravFactor * h * 0.75);

                    int endX = bx + (int)(Math.Cos(angleRad) * travel);
                    int endY = by + (int)(Math.Sin(angleRad) * travel) + gravity;

                    string color = ConfettiColors[rng.Next(ConfettiColors.Length)];
                    string ch = ConfettiChars[rng.Next(ConfettiChars.Length)];

                    int sizeX = rng.Next(55, 290);
                    int sizeY = rng.Next(18, 95);
                    int startAngle = rng.Next(0, 360);
                    int spin = rng.Next(1, 5) * 360 * (rng.Next(2) == 0 ? 1 : -1);
                    int moveDur = (int)(pieceDur * (0.65 + rng.NextDouble() * 0.35));
                    int fs = rng.Next(8, 24);
                    int fadeOut = (int)(pieceDur * (0.28 + rng.NextDouble() * 0.30));
                    string blurTag = rng.Next(5) == 0 ? $"\\blur{rng.Next(1, 4)}" : "";
                    string alphaTag = rng.Next(8) == 0 ? $"\\alpha&H{rng.Next(0x30, 0x90):X2}&" : "";

                    string tags =
                        $"\\an5\\1c{color}\\bord0\\shad0\\fs{fs}{blurTag}{alphaTag}" +
                        $"\\fscx{sizeX}\\fscy{sizeY}" +
                        $"\\frz{startAngle}\\t(0,{(int)pieceDur},\\frz{startAngle + spin})" +
                        $"\\move({bx},{by},{endX},{endY},0,{moveDur})" +
                        $"\\fad(50,{fadeOut})";

                    piece.Text = "{" + tags + "}" + ch;
                    result.Add(piece);
                }

                result.Add(AssaEffectUtil.PassThrough(sub));
            }

            return result;
        }
    }
}
