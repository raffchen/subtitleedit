using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Audio-reactive subtitle glow: border, blur and colour pulse with the audio volume.
    /// Uses v4 WavePeakData peaks; with no waveform data it rests at the quiet glow level.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph/WavePeakData.
    /// </summary>
    public class AdvancedEffectAudioTextPulse : IAdvancedEffectDisplay
    {
        public bool UsesAudio => true;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            if (subtitles.Count == 0)
            {
                return result;
            }

            const int frameMs = 50;

            foreach (var sub in subtitles)
            {
                var cleanText = Utilities.RemoveSsaTags(sub.Text)
                    .Replace("\r\n", "\\N").Replace("\r", "\\N").Replace("\n", "\\N").Trim();
                double durationMs = sub.Duration.TotalMilliseconds;
                if (string.IsNullOrEmpty(cleanText) || durationMs <= 0)
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                double localPeak = ComputeLocalPeak(wavePeaks, sub.StartTime.TotalSeconds - 1.0, sub.EndTime.TotalSeconds + 1.0);
                if (localPeak <= 0)
                {
                    localPeak = 1;
                }

                for (double t = 0; t < durationMs; t += frameMs)
                {
                    double frameCenterSec = (sub.StartTime.TotalMilliseconds + t) / 1000.0;
                    double amp = GetAverageAmplitude(wavePeaks, frameCenterSec, 0.05, localPeak);

                    int scale = 100 + (int)(amp * 15);
                    double bord = 1.5 + amp * 4.5;
                    double blur = amp * 7.0;

                    string glowColor;
                    if (amp > 0.85)
                    {
                        glowColor = "&H0000FF&";
                    }
                    else if (amp > 0.70)
                    {
                        glowColor = "&H0066FF&";
                    }
                    else if (amp > 0.55)
                    {
                        glowColor = "&H00FFFF&";
                    }
                    else if (amp > 0.35)
                    {
                        glowColor = "&H00FF00&";
                    }
                    else
                    {
                        glowColor = "&H007800&";
                    }

                    var frame = new Paragraph(sub, generateNewId: true);
                    frame.StartTime = new TimeCode(sub.StartTime.TotalMilliseconds + t);
                    frame.EndTime = new TimeCode(sub.StartTime.TotalMilliseconds + Math.Min(t + frameMs, durationMs));
                    frame.Text = $"{{\\an2\\1c&HFFFFFF&\\3c{glowColor}\\bord{AssaEffectUtil.Tag(bord)}\\blur{AssaEffectUtil.Tag(blur)}\\shad0\\fscx{scale}\\fscy{scale}}}" + cleanText;
                    result.Add(frame);
                }
            }

            return result;
        }

        private static double GetAverageAmplitude(WavePeakData wavePeaks, double centerSec, double windowSec, double localPeak)
        {
            if (wavePeaks == null || localPeak <= 0)
            {
                return 0;
            }
            double half = windowSec / 2.0;
            int start = Math.Max(0, (int)((centerSec - half) * wavePeaks.SampleRate));
            int end = Math.Min(wavePeaks.Peaks.Count - 1, (int)((centerSec + half) * wavePeaks.SampleRate));
            if (start > end)
            {
                return 0;
            }
            long sum = 0;
            for (int i = start; i <= end; i++)
            {
                sum += wavePeaks.Peaks[i].Abs;
            }
            return sum / (end - start + 1) / localPeak;
        }

        private static double ComputeLocalPeak(WavePeakData wavePeaks, double startSec, double endSec)
        {
            if (wavePeaks == null)
            {
                return 1;
            }
            int start = Math.Max(0, (int)(startSec * wavePeaks.SampleRate));
            int end = Math.Min(wavePeaks.Peaks.Count - 1, (int)(endSec * wavePeaks.SampleRate));
            int peak = 0;
            for (int i = start; i <= end; i++)
            {
                int abs = wavePeaks.Peaks[i].Abs;
                if (abs > peak)
                {
                    peak = abs;
                }
            }
            return peak > 0 ? peak : Math.Max(1, wavePeaks.HighestPeak);
        }
    }
}
