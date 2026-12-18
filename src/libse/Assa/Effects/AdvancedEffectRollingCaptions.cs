using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Rolling captions, like a live chat or a teleprompter: each line slides up into place from
    /// below, and when the next line arrives the previous one moves up above it and dims.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectRollingCaptions : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        private const double MaxRollGapMs = 1000;
        private const int SlideMs = 220;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            var lines = subtitles.OrderBy(s => s.StartTime.TotalMilliseconds).ToList();
            var scriptResolution = AssaEffectUtil.GetScriptResolution(header, width, height);
            var scriptWidth = scriptResolution.Width;
            var scriptHeight = scriptResolution.Height;
            var x = scriptWidth / 2;

            var rolls = new bool[lines.Count];
            for (var i = 0; i + 1 < lines.Count; i++)
            {
                rolls[i] = lines[i + 1].StartTime.TotalMilliseconds > lines[i].StartTime.TotalMilliseconds &&
                           lines[i + 1].StartTime.TotalMilliseconds <= lines[i].EndTime.TotalMilliseconds + MaxRollGapMs;
            }

            TimeCode BottomEnd(int index) => rolls[index]
                ? new TimeCode(lines[index + 1].StartTime.TotalMilliseconds)
                : new TimeCode(lines[index].EndTime.TotalMilliseconds);

            for (var i = 0; i < lines.Count; i++)
            {
                var sub = lines[i];
                var style = CaptionWords.GetStyle(header, sub);
                int parsedMarginV;
                var marginV = int.TryParse(sub.MarginV, out parsedMarginV) && parsedMarginV > 0
                    ? parsedMarginV
                    : style.MarginVertical;
                var baseY = scriptHeight - marginV;
                var lineHeight = (double)style.FontSize * 1.2 * Math.Max(1, (double)style.ScaleY / 100);
                var text = AssaEffectUtil.RemovePositionTags(sub.Text);
                var slide = (int)Math.Round(lineHeight * 0.8);

                var current = AssaEffectUtil.PassThrough(sub);
                current.EndTime = BottomEnd(i);
                current.Text = $"{{\\an2\\move({x},{baseY + slide},{x},{baseY},0,{SlideMs})\\fad(150,{(rolls[i] ? 0 : 150)})}}" + text;
                result.Add(current);

                if (rolls[i])
                {
                    var next = lines[i + 1];
                    var upY = baseY - (int)Math.Round(lineHeight * CountLines(next.Text));
                    var previous = AssaEffectUtil.PassThrough(sub);
                    previous.StartTime = new TimeCode(next.StartTime.TotalMilliseconds);
                    previous.EndTime = BottomEnd(i + 1);
                    previous.Text = $"{{\\an2\\move({x},{baseY},{x},{upY},0,{SlideMs})\\t(0,{SlideMs},\\alpha&H70&)\\fad(0,150)}}" + text;
                    result.Add(previous);
                }
            }

            return result;
        }

        private static int CountLines(string text)
        {
            var normalized = text.Replace("\\N", "\n").Replace("\\n", "\n").Replace("\r\n", "\n");
            return normalized.Split('\n').Length;
        }
    }
}
