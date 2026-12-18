using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Digital glitch effect: layers brief corruption overlays on top of each subtitle line.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectGlitch : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            if (subtitles.Count == 0)
            {
                return result;
            }

            int w = width > 0 ? width : 1280;
            int h = height > 0 ? height : 720;
            int baseX = w / 2;
            int baseY = h - 20;

            foreach (var sub in subtitles)
            {
                var cleanText = Utilities.RemoveSsaTags(sub.Text);
                double totalMs = sub.Duration.TotalMilliseconds;
                var rng = new Random(sub.Text.GetHashCode());

                if (string.IsNullOrEmpty(cleanText) || totalMs <= 0)
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                for (double t = 0; t < totalMs;)
                {
                    int frameDur = (int)Math.Min(rng.Next(60, 350), totalMs - t);
                    if (frameDur <= 0)
                    {
                        break;
                    }

                    var frame = new Paragraph(sub, generateNewId: true);
                    frame.StartTime = new TimeCode(sub.StartTime.TotalMilliseconds + t);
                    frame.EndTime = new TimeCode(frame.StartTime.TotalMilliseconds + frameDur);

                    int dx = rng.Next(-5, 6);
                    int dy = rng.Next(-4, 5);
                    frame.Text = $"{{\\an2\\pos({baseX + dx},{baseY + dy})}}" + cleanText;
                    result.Add(frame);

                    t += frameDur;
                }

                int glitchCount = rng.Next(12, 28);
                for (int g = 0; g < glitchCount; g++)
                {
                    double glitchStartMs = rng.NextDouble() * (totalMs * 0.95);
                    int glitchDurMs = rng.Next(100) < 30 ? rng.Next(20, 50) : rng.Next(60, 200);

                    double startTimeMs = sub.StartTime.TotalMilliseconds + glitchStartMs;
                    double endTimeMs = startTimeMs + glitchDurMs;
                    if (endTimeMs > sub.EndTime.TotalMilliseconds)
                    {
                        continue;
                    }

                    var glitch = new Paragraph(sub, generateNewId: true);
                    glitch.StartTime = new TimeCode(startTimeMs);
                    glitch.EndTime = new TimeCode(endTimeMs);

                    string alphaHex = rng.Next(0x70, 0xC0).ToString("X2");
                    string tags;
                    switch (rng.Next(6))
                    {
                        case 0:
                            string flashAlpha = rng.Next(0x55, 0x95).ToString("X2");
                            tags = $"\\1c&HFFFFFF&\\3c&HFFFFFF&\\blur0\\shad0\\alpha&H{flashAlpha}&";
                            break;
                        case 1:
                            int xShad = rng.Next(6, 20);
                            tags = $"\\1c&HFFFF00&\\3c&HFFFF00&\\alpha&H{alphaHex}&\\xshad{xShad}\\yshad0\\4c&H0000FF&\\blur0.5";
                            break;
                        case 2:
                            tags = $"\\1c&HFFFFFF&\\blur{rng.Next(3, 7)}\\fscx{rng.Next(120, 185)}\\shad0\\alpha&H{alphaHex}&";
                            break;
                        case 3:
                            double shear = rng.NextDouble() * 0.6 - 0.3;
                            tags = $"\\fax{AssaEffectUtil.Tag(shear)}\\1c&HFFFFFF&\\alpha&H{alphaHex}&\\blur0.5\\shad0";
                            break;
                        case 4:
                            int glitchFrz = rng.Next(-6, 7);
                            tags = $"\\fscx{rng.Next(82, 118)}\\fscy{rng.Next(82, 118)}\\frz{glitchFrz}\\1c&HFFFFFF&\\alpha&H{alphaHex}&\\shad0";
                            break;
                        default:
                            string stretchAlpha = rng.Next(0x70, 0xA5).ToString("X2");
                            tags = $"\\fscx{rng.Next(90, 106)}\\fscy{rng.Next(130, 210)}\\1c&HFFFFFF&\\alpha&H{stretchAlpha}&\\blur{rng.Next(1, 3)}\\shad0";
                            break;
                    }

                    glitch.Text = "{" + tags + "}" + cleanText;
                    result.Add(glitch);
                }
            }

            return result;
        }
    }
}
