using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// A UI-agnostic ASSA advanced effect. Effects work on v4 Paragraph instances so both the
    /// WinForms UI and the shared libse tests can use them without a view-model dependency.
    /// </summary>
    public interface IAdvancedEffectDisplay
    {
        bool UsesAudio { get; }

        List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks);
    }
}
