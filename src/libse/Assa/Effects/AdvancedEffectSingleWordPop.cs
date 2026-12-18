using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;
using System.Drawing;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// CapCut-style single word captions: one big word at a time, popping in as it is spoken.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph and System.Drawing.Color.
    /// </summary>
    public class AdvancedEffectSingleWordPop : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public Color TextColor { get; set; } = Color.FromArgb(255, 255, 255);
        public bool UpperCase { get; set; } = true;
        public int TextSizePercent { get; set; } = 150;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            var color = AssaEffectUtil.ToAssColor(TextColor);
            var size = TextSizePercent >= 50 && TextSizePercent <= 500 ? TextSizePercent : 150;
            foreach (var sub in subtitles)
            {
                var words = CaptionWords.Parse(sub, UpperCase);
                if (words == null)
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                var style = CaptionWords.GetStyle(header, sub);
                var posTags = AssaEffectUtil.ExtractPositionalTags(sub.Text);
                for (var w = 0; w < words.Words.Count; w++)
                {
                    var slice = words.MakeSlice(sub, w, posTags, out var slicePosTags);
                    var token = words.Tokens.Find(t => t.WordIndex == w);
                    slice.Text = slicePosTags +
                                 "{\\1c" + color +
                                 CaptionWords.Scale(style, size * 0.55) +
                                 "\\t(0,90," + CaptionWords.Scale(style, size * 1.12) + ")" +
                                 "\\t(90,180," + CaptionWords.Scale(style, size) + ")}" +
                                 token.Text;
                    result.Add(slice);
                }
            }

            return result;
        }
    }
}
