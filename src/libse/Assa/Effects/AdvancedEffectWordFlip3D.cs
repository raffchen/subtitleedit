using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    /// <summary>
    /// Word flip 3D: each word folds in around the horizontal axis (\frx 90 -> 0) with a small
    /// elastic pop as it is spoken - one sequential event per word, with hidden placeholders.
    /// Ported from Subtitle Edit v5, adapted to v4 Paragraph.
    /// </summary>
    public class AdvancedEffectWordFlip3D : IAdvancedEffectDisplay
    {
        public bool UsesAudio => false;

        private static readonly Regex TokenRegex = new Regex(@"\S+|\s+", RegexOptions.Compiled);

        public List<Paragraph> ApplyEffect(string header, List<Paragraph> subtitles, int width, int height, WavePeakData wavePeaks)
        {
            var result = new List<Paragraph>();
            var sb = new StringBuilder();

            foreach (var sub in subtitles)
            {
                var cleanText = Utilities.RemoveSsaTags(sub.Text);
                var totalMs = sub.Duration.TotalMilliseconds;
                if (string.IsNullOrWhiteSpace(cleanText) || totalMs <= 0)
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                cleanText = cleanText.Replace("\r\n", "\n").Replace("\r", "\n");
                var tokens = new List<string>();
                foreach (Match match in TokenRegex.Matches(cleanText))
                {
                    tokens.Add(match.Value);
                }
                var wordCount = tokens.Count(t => !string.IsNullOrWhiteSpace(t));
                if (wordCount == 0)
                {
                    result.Add(AssaEffectUtil.PassThrough(sub));
                    continue;
                }

                var msPerWord = totalMs / wordCount;
                string posTags = AssaEffectUtil.ExtractPositionalTags(sub.Text);

                int flipMs = (int)Math.Min(320, msPerWord);
                int foldEndMs = (int)(flipMs * 0.45);
                int overshootEndMs = (int)(flipMs * 0.75);
                string flipTags =
                    "{\\alpha&H00&\\frx90\\fscy80" +
                    $"\\t(0,{foldEndMs},\\frx0\\fscy106)" +
                    $"\\t({foldEndMs},{overshootEndMs},\\fscy98)" +
                    $"\\t({overshootEndMs},{flipMs},\\fscy100)}}";

                const string shownTags = "{\\alpha&H00&\\frx0\\fscy100}";
                const string hiddenTags = "{\\alpha&HFF&\\frx0\\fscy100}";

                for (int w = 0; w < wordCount; w++)
                {
                    var line = new Paragraph(sub, generateNewId: true);
                    line.StartTime = new TimeCode(sub.StartTime.TotalMilliseconds + w * msPerWord);
                    line.EndTime = w == wordCount - 1
                        ? new TimeCode(sub.EndTime.TotalMilliseconds)
                        : new TimeCode(sub.StartTime.TotalMilliseconds + (w + 1) * msPerWord);

                    sb.Clear();
                    if (!string.IsNullOrEmpty(posTags))
                    {
                        sb.Append(AssaEffectUtil.AdjustMoveForSegment(
                            posTags, w * msPerWord, line.EndTime.TotalMilliseconds - line.StartTime.TotalMilliseconds, totalMs));
                    }

                    string currentTags = null;
                    int wordIndex = 0;
                    foreach (var token in tokens)
                    {
                        if (string.IsNullOrWhiteSpace(token))
                        {
                            if (token.IndexOf('\n') >= 0)
                            {
                                sb.Append(token.Replace("\n", "\\N"));
                                currentTags = null;
                            }
                            else
                            {
                                sb.Append(token);
                            }
                            continue;
                        }

                        var tags = wordIndex < w ? shownTags : wordIndex == w ? flipTags : hiddenTags;
                        if (tags != currentTags)
                        {
                            sb.Append(tags);
                            currentTags = tags;
                        }
                        sb.Append(token);
                        wordIndex++;
                    }

                    line.Text = sb.ToString();
                    result.Add(line);
                }
            }

            return result;
        }
    }
}
