using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Wave effect: each visible character bounces by animating \fscy over time.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectWave : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        private static readonly Regex TagOrTextRegex = new Regex(@"(\{.*?\})|([^{]+)", RegexOptions.Compiled);

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();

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
                        var content = fullParts[p].Content;
                        for (int c = 0; c < content.Length; c++)
                        {
                            if (content[c] == '\\' && c + 1 < content.Length &&
                                (content[c + 1] == 'N' || content[c + 1] == 'n' || content[c + 1] == 'h'))
                            {
                                c++;
                                continue;
                            }
                            visibleChars.Add((content[c], p, c));
                        }
                    }
                }

                double totalMs = sub.Duration.TotalMilliseconds;
                int waveSpeed = 200;
                double waveFrequency = 0.4;

                int generated = 0;
                var waveTransforms = new StringBuilder();
                for (int i = 0; i < visibleChars.Count; i++)
                {
                    var target = visibleChars[i];
                    if (char.IsWhiteSpace(target.Character))
                    {
                        continue;
                    }

                    var charLine = new Paragraph(sub, generateNewId: true);
                    waveTransforms.Clear();
                    for (int time = 0; time < totalMs; time += waveSpeed)
                    {
                        double angle = (time / 200.0) - (i * waveFrequency);
                        double heightFactor = System.Math.Sin(angle);
                        int currentScale = 100 + (int)((heightFactor + 1) * 30);
                        waveTransforms.Append($@"\t({time},{time + waveSpeed},\fscy{currentScale})");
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
                            finalString.Append(@"{\alpha&HFF&}").Append(partText.Substring(0, target.CharIndex))
                                       .Append(@"{\alpha&H00&").Append(waveTransforms).Append('}').Append(target.Character)
                                       .Append(@"{\alpha&HFF&}").Append(partText.Substring(target.CharIndex + 1));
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
