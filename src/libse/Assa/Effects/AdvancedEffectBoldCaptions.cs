using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// CapCut/short-video "bold" captions: upper case, thick outline and shadow, and the spoken
    /// word lights up in a highlight color and grows.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph and System.Drawing.Color.
    /// </summary>
    public class AdvancedEffectBoldCaptions : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public Color HighlightColor { get; set; } = Color.FromArgb(255, 214, 10);
        public bool UpperCase { get; set; } = true;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            var highlight = AssaEffectUtil.ToAssColor(HighlightColor);
            var sb = new StringBuilder();
            foreach (var sub in subtitles)
            {
                var words = CaptionWords.Parse(sub, UpperCase);
                if (words == null)
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                var style = CaptionWords.GetStyle(header, sub);
                var primary = CaptionWords.ToAssColor(style.Primary);
                var outline = AssaEffectUtil.Tag(Math.Max((double)style.OutlineWidth, (double)style.FontSize * 0.09));
                var shadow = AssaEffectUtil.Tag((double)style.FontSize * 0.05);
                var normalScale = CaptionWords.Scale(style, 100);
                var posTags = AssaEffectUtil.ExtractPositionalTags(sub.Text);
                for (var w = 0; w < words.Words.Count; w++)
                {
                    var slice = words.MakeSlice(sub, w, posTags, out var slicePosTags);
                    sb.Clear();
                    sb.Append(slicePosTags)
                      .Append("{\\b1\\3c&H000000&\\4c&H000000&\\4a&H60&\\bord").Append(outline)
                      .Append("\\shad").Append(shadow).Append('}');
                    foreach (var token in words.Tokens)
                    {
                        if (token.WordIndex == w)
                        {
                            sb.Append("{\\1c").Append(highlight)
                              .Append(CaptionWords.Scale(style, 125)).Append("\\t(0,110,").Append(CaptionWords.Scale(style, 115)).Append(")}")
                              .Append(token.Text)
                              .Append("{\\1c").Append(primary).Append(normalScale).Append('}');
                        }
                        else
                        {
                            sb.Append(token.Text);
                        }
                    }

                    slice.Text = sb.ToString();
                    result.Add(slice);
                }
            }

            return result;
        }
    }
}
