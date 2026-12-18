using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;
using System.Text;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Add letter spacing around every plain-text space.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectWordSpacing : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        public decimal SpacingPixels { get; set; } = 10m;

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();

            foreach (var sub in subtitles)
            {
                var newSub = new Paragraph(sub, generateNewId: true);
                newSub.Text = ProcessTextWithSpacing(sub.Text);
                result.Add(newSub);
            }

            return result;
        }

        private string ProcessTextWithSpacing(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            var result = new StringBuilder();
            bool insideTags = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c == '{')
                {
                    insideTags = true;
                    result.Append(c);
                }
                else if (c == '}')
                {
                    insideTags = false;
                    result.Append(c);
                }
                else if (c == ' ' && !insideTags)
                {
                    result.Append($"{{\\fsp{AssaEffectUtil.Tag(SpacingPixels)}}} {{\\fsp0}}");
                }
                else
                {
                    result.Append(c);
                }
            }

            return result.ToString();
        }
    }
}
