using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Which subtitle lines an advanced effect should be applied to.
    /// </summary>
    public enum AdvancedEffectApplyMode
    {
        All,
        SelectedLines,
        SelectedLinesAndForward,
    }

    /// <summary>
    /// Inputs for applying an advanced effect. Width/height are the video dimensions (the
    /// effects fall back to their own defaults if these are not positive); WavePeaks is
    /// optional unless the effect uses audio.
    /// </summary>
    public sealed class AdvancedEffectApplySettings
    {
        public AdvancedEffectApplyMode ApplyMode { get; set; } = AdvancedEffectApplyMode.All;
        public int Width { get; set; } = 1920;
        public int Height { get; set; } = 1080;
        public WavePeakData WavePeaks { get; set; }
    }

    /// <summary>
    /// Applies an advanced ASSA effect to a subtitle. Ported from the non-UI orchestration in
    /// Subtitle Edit v5's AssaApplyAdvancedEffectViewModel, adapted to v4 Subtitle/Paragraph.
    /// </summary>
    public static class AdvancedEffectEngine
    {
        /// <summary>
        /// Applies effect defaults that depend on the subtitle: right-to-left karaoke effects
        /// for RTL text, and automatic active-word sequencing for fancy karaoke when the
        /// subtitle has no pre-marked active words. Call once when opening the gallery.
        /// </summary>
        public static void ConfigureEffects(IList<IAdvancedEffectDisplay> effects, Subtitle subtitle)
        {
            if (effects == null)
            {
                return;
            }

            var paragraphs = subtitle != null && subtitle.Paragraphs != null
                ? subtitle.Paragraphs
                : new List<Paragraph>();
            var isRightToLeft = paragraphs.Any(p => p != null && LanguageAutoDetect.ContainsRightToLeftLetter(p.Text ?? string.Empty));
            var hasMarkedActiveWord = paragraphs.Any(p =>
            {
                var text = p == null ? null : p.Text;
                return !string.IsNullOrEmpty(text) &&
                       (text.IndexOf("\\u1", StringComparison.Ordinal) >= 0 ||
                        text.IndexOf("\\1c", StringComparison.Ordinal) >= 0 ||
                        text.IndexOf("\\c&", StringComparison.Ordinal) >= 0);
            });

            foreach (var effect in effects)
            {
                if (isRightToLeft)
                {
                    var karaoke = effect as AdvancedEffectKaraoke;
                    if (karaoke != null)
                    {
                        karaoke.RightToLeft = true;
                    }

                    var fancyKaraoke = effect as AdvancedEffectFancyKaraoke;
                    if (fancyKaraoke != null)
                    {
                        fancyKaraoke.RightToLeft = true;
                    }

                    var smoothFill = effect as AdvancedEffectSmoothFill;
                    if (smoothFill != null)
                    {
                        smoothFill.RightToLeft = true;
                    }
                }

                if (!hasMarkedActiveWord)
                {
                    var fancyKaraoke = effect as AdvancedEffectFancyKaraoke;
                    if (fancyKaraoke != null)
                    {
                        fancyKaraoke.AutoDetectActiveWord = true;
                    }
                }
            }
        }

        public static bool HasAudio(WavePeakData wavePeaks)
        {
            return wavePeaks != null && wavePeaks.Peaks != null && wavePeaks.Peaks.Count > 0;
        }

        /// <summary>
        /// Audio-driven effects are hidden when no waveform is available, matching v5.
        /// </summary>
        public static bool IsEffectAvailable(IAdvancedEffectDisplay effect, WavePeakData wavePeaks)
        {
            return effect != null && (!effect.UsesAudio || HasAudio(wavePeaks));
        }

        public static List<IAdvancedEffectDisplay> GetAvailableEffects(IEnumerable<IAdvancedEffectDisplay> effects, WavePeakData wavePeaks)
        {
            if (effects == null)
            {
                return new List<IAdvancedEffectDisplay>();
            }

            return effects.Where(e => IsEffectAvailable(e, wavePeaks)).ToList();
        }

        /// <summary>
        /// Returns a new subtitle with the effect applied to the requested lines. Unaffected
        /// lines and header/footer are preserved; paragraphs are stably sorted by start time
        /// (effects that emit overlay + text events at the same time rely on emit order for
        /// z-ordering). The input subtitle is never modified.
        /// </summary>
        public static Subtitle Apply(Subtitle subtitle, IAdvancedEffectDisplay effect, IList<int> selectedIndices, AdvancedEffectApplySettings settings)
        {
            if (subtitle == null)
            {
                throw new ArgumentNullException(nameof(subtitle));
            }

            var result = new Subtitle
            {
                Header = string.IsNullOrEmpty(subtitle.Header) ? AdvancedSubStationAlpha.DefaultHeader : subtitle.Header,
                Footer = subtitle.Footer ?? string.Empty,
            };

            var paragraphs = subtitle.Paragraphs ?? new List<Paragraph>();
            if (effect == null || paragraphs.Count == 0)
            {
                foreach (var paragraph in paragraphs)
                {
                    result.Paragraphs.Add(new Paragraph(paragraph, true));
                }

                return result;
            }

            if (settings == null)
            {
                settings = new AdvancedEffectApplySettings();
            }

            var selected = new HashSet<int>();
            var firstSelected = int.MaxValue;
            if (selectedIndices != null)
            {
                foreach (var index in selectedIndices)
                {
                    if (index >= 0 && index < paragraphs.Count && selected.Add(index) && index < firstSelected)
                    {
                        firstSelected = index;
                    }
                }
            }

            if (firstSelected == int.MaxValue)
            {
                firstSelected = 0;
            }

            var affected = new bool[paragraphs.Count];
            var toAffect = new List<Paragraph>();
            for (var i = 0; i < paragraphs.Count; i++)
            {
                bool shouldAffect;
                switch (settings.ApplyMode)
                {
                    case AdvancedEffectApplyMode.SelectedLines:
                        shouldAffect = selected.Contains(i);
                        break;
                    case AdvancedEffectApplyMode.SelectedLinesAndForward:
                        shouldAffect = i >= firstSelected;
                        break;
                    default:
                        shouldAffect = true;
                        break;
                }

                if (shouldAffect)
                {
                    affected[i] = true;
                    toAffect.Add(new Paragraph(paragraphs[i], true));
                }
            }

            var headerUpdater = effect as IAdvancedEffectHeaderUpdater;
            if (headerUpdater != null)
            {
                result.Header = headerUpdater.UpdateHeader(result.Header, toAffect);
            }

            var width = settings.Width > 0 ? settings.Width : 1920;
            var height = settings.Height > 0 ? settings.Height : 1080;
            var transformed = effect.ApplyEffect(result.Header, toAffect, width, height, settings.WavePeaks) ?? new List<Paragraph>();

            for (var i = 0; i < paragraphs.Count; i++)
            {
                if (!affected[i])
                {
                    result.Paragraphs.Add(new Paragraph(paragraphs[i], true));
                }
            }

            result.Paragraphs.AddRange(transformed.Where(p => p != null));
            var sorted = result.Paragraphs.OrderBy(p => p.StartTime.TotalMilliseconds).ToList();
            result.Paragraphs.Clear();
            result.Paragraphs.AddRange(sorted);

            return result;
        }
    }
}
