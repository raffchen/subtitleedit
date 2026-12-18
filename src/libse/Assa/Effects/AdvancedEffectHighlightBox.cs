using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// CapCut-style "highlight" captions: a solid colored box jumps from word to word as the
    /// line is spoken. Each word slice is a box event and a text event on separate layers.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph and System.Drawing.Color.
    /// </summary>
    public class AdvancedEffectHighlightBox : IAdvancedEffectDisplay, IAdvancedEffectHeaderUpdater
    {
        public bool UsesAudio => false;

        public Color BoxColor { get; set; } = Color.FromArgb(0x7C, 0x3A, 0xED);
        public Color ActiveTextColor { get; set; } = Color.FromArgb(255, 255, 255);
        public bool UpperCase { get; set; }

        public static string GetBoxStyleName(string styleName) => styleName + " - highlight box";

        public string UpdateHeader(string header, List<Paragraph> subtitles)
        {
            if (string.IsNullOrEmpty(header))
            {
                header = AdvancedSubStationAlpha.DefaultHeader;
            }

            foreach (var styleName in subtitles.Select(CaptionWords.GetStyleName).Distinct())
            {
                var style = AdvancedSubStationAlpha.GetSsaStyle(styleName, header);
                var box = new SsaStyle(style)
                {
                    Name = GetBoxStyleName(styleName),
                    BorderStyle = "3",
                    OutlineWidth = Math.Max(1, Math.Round(style.FontSize * 0.14m, 1)),
                    ShadowWidth = 0,
                    Outline = BoxColor,
                    Background = BoxColor,
                };
                header = AdvancedSubStationAlpha.UpdateOrAddStyle(header, box);
            }

            return header;
        }

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            var sb = new StringBuilder();
            var boxColor = AssaEffectUtil.ToAssColor(BoxColor);
            var activeColor = AssaEffectUtil.ToAssColor(ActiveTextColor);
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
                var pop = CaptionWords.Scale(style, 110) + "\\t(0,120," + CaptionWords.Scale(style, 100) + ")";
                var normalScale = CaptionWords.Scale(style, 100);
                var posTags = AssaEffectUtil.ExtractPositionalTags(sub.Text);
                var boxStyle = GetBoxStyleName(CaptionWords.GetStyleName(sub));

                for (var w = 0; w < words.Words.Count; w++)
                {
                    var box = words.MakeSlice(sub, w, posTags, out var slicePosTags);
                    box.Style = boxStyle;
                    box.Layer = sub.Layer;
                    sb.Clear();
                    sb.Append(slicePosTags).Append("{\\1a&HFF&\\3a&HFF&\\4a&HFF&\\3c").Append(boxColor).Append('}');
                    foreach (var token in words.Tokens)
                    {
                        if (token.WordIndex == w)
                        {
                            sb.Append("{\\3a&H00&").Append(pop).Append('}').Append(token.Text).Append("{\\3a&HFF&").Append(normalScale).Append('}');
                        }
                        else
                        {
                            sb.Append(token.Text);
                        }
                    }

                    box.Text = sb.ToString();
                    result.Add(box);

                    var text = words.MakeSlice(sub, w, posTags, out var ignoredPosTags);
                    text.Layer = sub.Layer + 1;
                    sb.Clear();
                    sb.Append(slicePosTags);
                    foreach (var token in words.Tokens)
                    {
                        if (token.WordIndex == w)
                        {
                            sb.Append("{\\1c").Append(activeColor).Append(pop).Append('}').Append(token.Text)
                              .Append("{\\1c").Append(primary).Append(normalScale).Append('}');
                        }
                        else
                        {
                            sb.Append(token.Text);
                        }
                    }

                    text.Text = sb.ToString();
                    result.Add(text);
                }
            }

            return result;
        }
    }
}
