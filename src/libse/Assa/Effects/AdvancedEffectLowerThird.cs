using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Lower third: a documentary-style banner bottom-left with an accent bar, name and role.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph and System.Drawing.Color.
    /// </summary>
    public class AdvancedEffectLowerThird : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public Color AccentColor { get; set; } = Color.FromArgb(0x00, 0xB4, 0xFF);

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            var resolution = AssaEffectUtil.GetScriptResolution(header, width, height);
            var w = resolution.Width;
            var h = resolution.Height;

            int x = (int)(w * 0.06);
            int nameY = (int)(h * 0.83);
            int barY = (int)(h * 0.845);
            int roleY = (int)(h * 0.90);
            int barWidth = (int)(w * 0.30);
            int barHeight = Math.Max(2, (int)(h * 0.010));
            string accent = AssaEffectUtil.ToAssColor(AccentColor);

            foreach (var sub in subtitles)
            {
                int durationMs = (int)sub.Duration.TotalMilliseconds;
                var cleanText = Utilities.RemoveSsaTags(sub.Text)
                    .Replace("\r\n", "\n").Replace("\r", "\n").Trim();
                if (durationMs <= 0 || string.IsNullOrEmpty(cleanText))
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                var lines = cleanText.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim())
                    .Where(l => l.Length > 0)
                    .ToArray();
                if (lines.Length == 0)
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                string nameText = lines[0];
                string roleText = string.Join("\\N", lines.Skip(1));
                int slideMs = Math.Max(1, Math.Min(500, durationMs / 3));

                var bar = new Paragraph
                {
                    StartTime = new TimeCode(sub.StartTime.TotalMilliseconds),
                    EndTime = new TimeCode(sub.EndTime.TotalMilliseconds),
                    Layer = sub.Layer + 1,
                    Text = $"{{\\p1\\an7\\bord0\\shad0\\1c{accent}\\fad(150,250)" +
                           $"\\move({-barWidth},{barY},{x},{barY},0,{slideMs})}}" +
                           $"m 0 0 l {barWidth} 0 l {barWidth} {barHeight} l 0 {barHeight}",
                };
                result.Add(bar);

                var name = new Paragraph(sub, generateNewId: true);
                name.Layer = sub.Layer + 2;
                name.Text = $"{{\\an1\\b1\\fad(200,250)" +
                            $"\\move({x - (int)(w * 0.04)},{nameY},{x},{nameY},0,{slideMs})}}" + nameText;
                result.Add(name);

                if (roleText.Length > 0)
                {
                    var role = new Paragraph(sub, generateNewId: true);
                    role.Layer = sub.Layer + 3;
                    role.Text = $"{{\\an1\\fscx80\\fscy80\\1c&HDDDDDD&\\fad(300,250)" +
                                $"\\move({x - (int)(w * 0.03)},{roleY},{x},{roleY},0,{slideMs})}}" + roleText;
                    result.Add(role);
                }
            }

            return result;
        }
    }
}
