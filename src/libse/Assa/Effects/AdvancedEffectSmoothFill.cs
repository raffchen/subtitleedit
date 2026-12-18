using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Smooth karaoke fill: a highlight color sweeps through each word as it is spoken (\kf).
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph and System.Drawing.Color.
    /// </summary>
    public class AdvancedEffectSmoothFill : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public Color FillColor { get; set; } = Color.FromArgb(255, 214, 10);
        public Color BaseColor { get; set; } = Color.FromArgb(255, 255, 255);
        public bool UpperCase { get; set; }
        public bool RightToLeft { get; set; }

        private static string FillDirectionTags(bool rightToLeft, decimal angle) => rightToLeft
            ? "\\frx180\\fry180\\frz" + AssaEffectUtil.Tag(((angle + 180) % 360 + 360) % 360)
            : "\\frx0\\fry0\\frz" + AssaEffectUtil.Tag(angle);

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            var sb = new StringBuilder();
            foreach (var sub in subtitles)
            {
                var words = CaptionWords.Parse(sub, UpperCase);
                if (words == null)
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                var rightToLeft = RightToLeft && LanguageAutoDetect.ContainsRightToLeftLetter(sub.Text);
                var angle = rightToLeft ? CaptionWords.GetStyle(header, sub).Angle : 0m;

                sb.Clear();
                sb.Append(AssaEffectUtil.ExtractPositionalTags(sub.Text))
                  .Append("{\\1c").Append(AssaEffectUtil.ToAssColor(FillColor))
                  .Append("\\2c").Append(AssaEffectUtil.ToAssColor(BaseColor))
                  .Append(rightToLeft ? "\\fe-1" : string.Empty).Append('}');

                var doneCs = 0;
                bool? wordRightToLeft = null;
                foreach (var token in words.Tokens)
                {
                    if (token.IsWord)
                    {
                        var endCs = (int)Math.Round(words.WordStartMs[token.WordIndex + 1] / 10.0);
                        sb.Append("{\\kf").Append(Math.Max(0, endCs - doneCs));
                        doneCs = Math.Max(doneCs, endCs);

                        if (rightToLeft)
                        {
                            var isRightToLeft = LanguageAutoDetect.ContainsRightToLeftLetter(token.Text);
                            if (isRightToLeft != wordRightToLeft)
                            {
                                sb.Append(FillDirectionTags(isRightToLeft, angle));
                                wordRightToLeft = isRightToLeft;
                            }
                        }

                        sb.Append('}');
                    }

                    sb.Append(token.Text);
                }

                var line = AssaEffectUtil.PassThrough(sub);
                line.Text = sb.ToString();
                result.Add(line);
            }

            return result;
        }
    }
}
