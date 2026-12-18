using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Rainbow pulse: each character cycles through rainbow colors over time on its own layer.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectRainbowPulse : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        private static readonly Regex TagOrTextRegex = new Regex(@"(\{.*?\})|([^{]+)", RegexOptions.Compiled);

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            string[] rainbowColors = { "&H0000FF&", "&H00FFFF&", "&H00FF00&", "&HFFFF00&", "&HFF0000&", "&HFF00FF&" };

            foreach (var sub in subtitles)
            {
                var matches = TagOrTextRegex.Matches(sub.Text);
                var fullParts = new List<(string Content, bool IsTag)>();
                foreach (Match m in matches)
                {
                    fullParts.Add((m.Value, m.Value.StartsWith("{")));
                }

                var visibleChars = new List<(char Character, int PartIndex, int CharIndex)>();
                for (int p = 0; p < fullParts.Count; p++)
                {
                    if (!fullParts[p].IsTag)
                    {
                        for (int c = 0; c < fullParts[p].Content.Length; c++)
                        {
                            visibleChars.Add((fullParts[p].Content[c], p, c));
                        }
                    }
                }

                double totalMs = sub.Duration.TotalMilliseconds;
                int stepMs = 200;

                int generated = 0;
                var colorCycle = new StringBuilder();
                for (int i = 0; i < visibleChars.Count; i++)
                {
                    var target = visibleChars[i];
                    if (char.IsWhiteSpace(target.Character))
                    {
                        continue;
                    }

                    var charLine = new Paragraph(sub, generateNewId: true);
                    charLine.Layer = sub.Layer + generated;

                    int startColorIndex = i % rainbowColors.Length;
                    colorCycle.Clear();
                    for (int currentTime = 0, step = 1; currentTime < totalMs; currentTime += stepMs, step++)
                    {
                        int nextIndex = (startColorIndex + step) % rainbowColors.Length;
                        colorCycle.Append($@"\t({currentTime},{currentTime + stepMs},\1c{rainbowColors[nextIndex]})");
                    }

                    var finalString = new StringBuilder();
                    for (int p = 0; p < fullParts.Count; p++)
                    {
                        if (fullParts[p].IsTag)
                        {
                            finalString.Append(fullParts[p].Content);
                        }
                        else if (p == target.PartIndex)
                        {
                            string partText = fullParts[p].Content;
                            string left = partText.Substring(0, target.CharIndex);
                            string right = partText.Substring(target.CharIndex + 1);
                            finalString.Append(@"{\alpha&HFF&}").Append(left)
                                       .Append(@"{\alpha&H00&\1c").Append(rainbowColors[startColorIndex]).Append(colorCycle).Append('}')
                                       .Append(target.Character)
                                       .Append(@"{\alpha&HFF&}").Append(right);
                        }
                        else
                        {
                            finalString.Append(@"{\alpha&HFF&}").Append(fullParts[p].Content);
                        }
                    }

                    charLine.Text = finalString.ToString();
                    result.Add(charLine);
                    generated++;
                }

                if (generated == 0)
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                }
            }
            return result;
        }
    }
}
