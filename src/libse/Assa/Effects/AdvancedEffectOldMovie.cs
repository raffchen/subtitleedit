using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Old movie effect: film grain, scratches, gate flicker and a vignette overlay.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectOldMovie : IAdvancedEffectDisplay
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
            int w = width > 0 ? width : 1280;
            int h = height > 0 ? height : 720;

            var globalStartMs = subtitles.Min(s => s.StartTime.TotalMilliseconds);
            var globalEndMs = subtitles.Max(s => s.EndTime.TotalMilliseconds);
            double totalMs = globalEndMs - globalStartMs;

            for (int i = 0; i < 40 && result.Count < AssaEffectUtil.MaxGeneratedEvents; i++)
            {
                double currentTimeMs = rng.Next(0, 1000);
                while (currentTimeMs < totalMs && result.Count < AssaEffectUtil.MaxGeneratedEvents)
                {
                    var grain = new Paragraph();
                    int life = 33;
                    grain.StartTime = new TimeCode(globalStartMs + currentTimeMs);
                    grain.EndTime = new TimeCode(grain.StartTime.TotalMilliseconds + life);

                    int x = rng.Next(0, w);
                    int y = rng.Next(0, h);
                    string color = rng.Next(0, 2) == 0 ? "&H000000&" : "&H333333&";
                    grain.Text = "{\\an5\\pos(" + x + "," + y + ")\\bord0\\shad0\\1c" + color + "\\alpha&H90&\\fs" + rng.Next(2, 8) + "}·";

                    result.Add(grain);
                    currentTimeMs += life + rng.Next(10, 100);
                }
            }

            for (int i = 0; i < 6 && result.Count < AssaEffectUtil.MaxGeneratedEvents; i++)
            {
                double currentTimeMs = rng.Next(0, 5000);
                while (currentTimeMs < totalMs && result.Count < AssaEffectUtil.MaxGeneratedEvents)
                {
                    var scratch = new Paragraph();
                    int life = rng.Next(50, 150);
                    scratch.StartTime = new TimeCode(globalStartMs + currentTimeMs);
                    scratch.EndTime = new TimeCode(scratch.StartTime.TotalMilliseconds + life);

                    int x = rng.Next(50, w - 50);
                    int startY = rng.Next(-100, h / 2);
                    string sDraw = $"m 0 0 l 1 0 l {rng.Next(0, 3)} {h} l {rng.Next(-2, 1)} {h}";
                    scratch.Text = "{\\p1\\an7\\pos(" + x + "," + startY + ")\\bord0\\shad0\\1c&H666666&\\alpha&HA0&\\blur1}" + sDraw;

                    result.Add(scratch);
                    currentTimeMs += life + rng.Next(1000, 4000);
                }
            }

            double flickerTime = 0;
            while (flickerTime < totalMs && result.Count < AssaEffectUtil.MaxGeneratedEvents)
            {
                var flicker = new Paragraph();
                int life = rng.Next(180, 400);
                flicker.StartTime = new TimeCode(globalStartMs + flickerTime);
                flicker.EndTime = new TimeCode(flicker.StartTime.TotalMilliseconds + life);

                string alpha = rng.Next(242, 252).ToString("X2");
                flicker.Text = "{\\p1\\an7\\pos(0,0)\\bord0\\shad0\\1c&HFFFFFF&\\alpha&H" + alpha + "}" + $"m 0 0 l {w} 0 l {w} {h} l 0 {h}";

                result.Add(flicker);
                flickerTime += life;
            }

            var vignette = new Paragraph { StartTime = new TimeCode(globalStartMs), EndTime = new TimeCode(globalEndMs) };
            int inset = Math.Min(180, Math.Min(w, h) / 4);
            string vDraw = $"m 0 0 l {w} 0 l {w} {h} l 0 {h} " +
                           $"m {inset} {inset} l {inset} {h - inset} l {w - inset} {h - inset} l {w - inset} {inset}";
            vignette.Text = "{\\p1\\an7\\pos(0,0)\\bord0\\shad0\\1c&H000000&\\alpha&HA0&\\be90}" + vDraw;
            result.Add(vignette);

            result.AddRange(subtitles.Select(AssaEffectUtil.PassThrough));
            return result;
        }
    }
}
