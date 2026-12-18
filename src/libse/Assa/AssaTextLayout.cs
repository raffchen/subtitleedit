using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Core.Assa
{
    public sealed class AssaTextSize
    {
        public float Width { get; }
        public float Height { get; }

        public AssaTextSize(float width, float height)
        {
            Width = width;
            Height = height;
        }
    }

    /// <summary>
    /// Measures text at the requested font. The WinForms layer supplies a GDI+/Skia/HarfBuzz
    /// implementation; the shared layout algorithm only needs sizes at the measuring font size.
    /// </summary>
    public interface IAssaTextMeasurer
    {
        AssaTextSize Measure(string text, string fontName, bool bold);
    }

    /// <summary>
    /// Wraps (and with shrink-to-fit, sizes) text for a text area, matching libass line-height
    /// behavior. Ported from Subtitle Edit v5; the SkiaSharp TextMeasurer is injected via
    /// <see cref="IAssaTextMeasurer"/> to keep libse UI-independent.
    /// </summary>
    public static class AssaTextLayout
    {
        public const float MinFontSize = 6;
        private const float MeasureSize = 100;

        public sealed class Result
        {
            public List<string> Lines { get; }
            public float FontSize { get; }
            public float EmSize { get; }

            public Result(List<string> lines, float fontSize, float emSize)
            {
                Lines = lines;
                FontSize = fontSize;
                EmSize = emSize;
            }
        }

        public static Result Layout(string text, string fontName, float fontSize, bool bold, float width, float height, bool shrinkToFit, IAssaTextMeasurer measurer)
        {
            if (measurer == null)
            {
                throw new ArgumentNullException(nameof(measurer));
            }

            var cache = new MeasureCache(measurer, fontName, bold);
            var size = Math.Max(MinFontSize, (float)Math.Round(fontSize));
            var heightAt100 = cache.MeasureHeight();
            while (true)
            {
                var scale = size / heightAt100;
                var lines = Wrap(text, cache, width / scale, out var widest);
                var fits = lines.Count * size <= height + 0.5f && widest * scale <= width + 0.5f;
                if (!shrinkToFit || fits || size <= MinFontSize)
                {
                    return new Result(lines, size, MeasureSize * scale);
                }

                size = Math.Max(MinFontSize, size - (size > 40 ? 2 : 1));
            }
        }

        private static List<string> Wrap(string text, MeasureCache cache, float maxWidth, out float widest)
        {
            var lines = new List<string>();
            widest = 0;
            var spaceWidth = cache.MeasureWord(" ");
            var normalized = (text ?? string.Empty).Replace("\r\n", "\n");
            foreach (var paragraph in normalized.Split(new[] { '\n' }))
            {
                var words = paragraph.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 0)
                {
                    lines.Add(string.Empty);
                    continue;
                }

                var line = words[0];
                var lineWidth = cache.MeasureWord(words[0]);
                for (var i = 1; i < words.Length; i++)
                {
                    var wordWidth = cache.MeasureWord(words[i]);
                    if (lineWidth + spaceWidth + wordWidth > maxWidth)
                    {
                        lines.Add(line);
                        widest = Math.Max(widest, lineWidth);
                        line = words[i];
                        lineWidth = wordWidth;
                    }
                    else
                    {
                        line += " " + words[i];
                        lineWidth += spaceWidth + wordWidth;
                    }
                }

                lines.Add(line);
                widest = Math.Max(widest, lineWidth);
            }

            return lines;
        }

        private sealed class MeasureCache
        {
            private readonly IAssaTextMeasurer _measurer;
            private readonly string _fontName;
            private readonly bool _bold;
            private readonly Dictionary<string, float> _widths = new Dictionary<string, float>();
            private float? _height;

            public MeasureCache(IAssaTextMeasurer measurer, string fontName, bool bold)
            {
                _measurer = measurer;
                _fontName = fontName;
                _bold = bold;
            }

            public float MeasureWord(string word)
            {
                float width;
                if (!_widths.TryGetValue(word, out width))
                {
                    width = _measurer.Measure(word, _fontName, _bold).Width;
                    _widths[word] = width;
                }

                return width;
            }

            public float MeasureHeight()
            {
                if (!_height.HasValue)
                {
                    var height = _measurer.Measure("Xg", _fontName, _bold).Height;
                    _height = height < 1 ? MeasureSize * 1.15f : height;
                }

                return _height.Value;
            }
        }
    }
}
