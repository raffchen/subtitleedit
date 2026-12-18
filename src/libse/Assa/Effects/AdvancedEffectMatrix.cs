using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Matrix effect: falling green character columns with a letter-by-letter reveal.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectMatrix : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;
        public int ColumnCount { get; set; } = 55;

        private static readonly char[] MatrixPool =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789$!?@#%&*<>[]{}|/;:".ToCharArray();

        private const string HeadColor = "&HCCFFCC&";
        private const string BrightGreen = "&H00FF00&";
        private const string MidGreen = "&H007800&";
        private const string DarkGreen = "&H003400&";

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
            double totalVideoMs = globalEndMs - globalStartMs;

            int cols = ColumnCount;
            int colW = w / cols;
            int fs = Math.Max(10, (int)(colW * 0.65));

            for (int col = 0; col < cols; col++)
            {
                int colX = col * colW + colW / 2;
                double streamStart = rng.Next(0, (int)(totalVideoMs * 0.25)) + col * 25;

                while (streamStart < totalVideoMs && result.Count < AssaEffectUtil.MaxGeneratedEvents)
                {
                    int streamLen = rng.Next(8, 18);
                    int fallDur = rng.Next(1200, 3500);
                    int interval = fallDur / (streamLen + 2);

                    for (int j = 0; j < streamLen; j++)
                    {
                        double charStartMs = streamStart + j * interval;
                        if (charStartMs >= totalVideoMs)
                        {
                            break;
                        }

                        var entry = new Paragraph();
                        entry.StartTime = new TimeCode(globalStartMs + charStartMs);
                        entry.EndTime = new TimeCode(entry.StartTime.TotalMilliseconds + fallDur);
                        if (entry.StartTime.TotalMilliseconds >= globalEndMs)
                        {
                            continue;
                        }

                        char ch = MatrixPool[rng.Next(MatrixPool.Length)];
                        string color, extra;
                        int alpha;
                        if (j == 0)
                        {
                            color = HeadColor;
                            extra = $"\\blur3.5\\bord0.5\\3c{BrightGreen}";
                            alpha = 0x00;
                        }
                        else
                        {
                            float pos = (float)j / (streamLen - 1);
                            color = pos < 0.35f ? BrightGreen : pos < 0.65f ? MidGreen : DarkGreen;
                            float trailBlur = Math.Max(1.0f, 3.0f - pos * 2.0f);
                            extra = $"\\blur{AssaEffectUtil.Tag(trailBlur)}\\bord0";
                            alpha = Math.Min(0xD0, (int)(pos * 200));
                        }

                        string tags =
                            $"\\an5\\1c{color}{extra}\\alpha&H{alpha:X2}&\\shad0\\fs{fs}" +
                            $"\\move({colX},-20,{colX},{h + 20})";

                        entry.Text = "{" + tags + "}" + ch;
                        result.Add(entry);
                    }

                    streamStart += fallDur + rng.Next(100, 2500);
                }
            }

            for (int subIdx = 0; subIdx < subtitles.Count; subIdx++)
            {
                var sub = subtitles[subIdx];
                double nextSubOffsetMs = subIdx + 1 < subtitles.Count
                    ? subtitles[subIdx + 1].StartTime.TotalMilliseconds - sub.StartTime.TotalMilliseconds
                    : double.MaxValue;
                var cleanText = Utilities.RemoveSsaTags(sub.Text)
                    .Replace("\r\n", " ").Replace("\r", " ").Replace("\n", " ").Trim();
                if (string.IsNullOrEmpty(cleanText))
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                var chars = cleanText.ToCharArray();
                int charCount = chars.Length;
                double fallDuration = sub.Duration.TotalMilliseconds;

                var subRng = new Random(sub.Text.GetHashCode());
                double preRollMs = fallDuration * (h * 0.88 + 20.0) / (h + 40.0);
                var scrambled = new char[charCount];
                for (int k = 0; k < charCount; k++)
                {
                    scrambled[k] = chars[k] == ' ' ? ' ' : MatrixPool[subRng.Next(MatrixPool.Length)];
                }

                int startCol = Math.Max(0, (cols - charCount) / 2);
                int visibleCount = chars.Count(c => c != ' ');

                const double revealFracStart = 0.55;
                const double revealFracEnd = 0.80;

                int visIdx = 0;
                for (int i = 0; i < charCount; i++)
                {
                    int colIdx = Math.Min(startCol + i, cols - 1);
                    int charX = colIdx * colW + colW / 2;

                    if (chars[i] == ' ')
                    {
                        continue;
                    }

                    double revealFrac = visibleCount > 1
                        ? revealFracStart + (revealFracEnd - revealFracStart) * visIdx / (visibleCount - 1)
                        : (revealFracStart + revealFracEnd) / 2.0;

                    double charRevealMs = fallDuration * revealFrac;
                    int revealY = (int)(-20 + (h + 40) * revealFrac);

                    var falling = new Paragraph(sub, generateNewId: true);
                    double fallingStartMs = sub.StartTime.TotalMilliseconds - preRollMs;
                    double fallingEndMs = sub.StartTime.TotalMilliseconds + charRevealMs - preRollMs;
                    falling.StartTime = new TimeCode(fallingStartMs < 0 ? 0 : fallingStartMs);
                    falling.EndTime = new TimeCode(fallingEndMs);
                    falling.Text = $"{{\\an5\\1c{BrightGreen}\\blur3\\bord0\\shad0\\fs{fs}" +
                                   $"\\move({charX},-20,{charX},{revealY})}}" + scrambled[i];
                    if (falling.EndTime.TotalMilliseconds > falling.StartTime.TotalMilliseconds)
                    {
                        result.Add(falling);
                    }

                    int restY = (int)(h * 0.88);
                    double fallToRestMs = (restY - revealY) * fallDuration / (h + 40.0);
                    double restStartMs = charRevealMs + fallToRestMs;

                    if (fallToRestMs > 0)
                    {
                        var revealed = new Paragraph(sub, generateNewId: true);
                        double revealedStartMs = sub.StartTime.TotalMilliseconds + charRevealMs - preRollMs;
                        revealed.StartTime = new TimeCode(revealedStartMs < 0 ? 0 : revealedStartMs);
                        revealed.EndTime = new TimeCode(sub.StartTime.TotalMilliseconds);
                        int flashDur = Math.Min(300, (int)fallToRestMs);
                        revealed.Text = $"{{\\an5\\1c{HeadColor}\\blur3\\bord1\\shad0\\fs{fs}" +
                                        $"\\t(0,{flashDur},\\1c&HFFFFFF&\\blur1)" +
                                        $"\\move({charX},{revealY},{charX},{restY})}}" + chars[i];
                        if (revealed.EndTime.TotalMilliseconds > revealed.StartTime.TotalMilliseconds)
                        {
                            result.Add(revealed);
                        }
                    }

                    double restMs = Math.Min(fallDuration, nextSubOffsetMs);
                    if (restStartMs < fallDuration && restMs > 0)
                    {
                        var resting = new Paragraph(sub, generateNewId: true);
                        resting.StartTime = new TimeCode(sub.StartTime.TotalMilliseconds);
                        resting.EndTime = new TimeCode(sub.StartTime.TotalMilliseconds + restMs);
                        resting.Text = $"{{\\an5\\pos({charX},{restY})\\1c&HFFFFFF&\\blur0.5\\bord1\\shad0\\fs{fs}}}" + chars[i];
                        result.Add(resting);
                    }

                    visIdx++;
                }
            }

            return result;
        }
    }
}
