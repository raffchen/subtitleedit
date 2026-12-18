using Nikse.SubtitleEdit.Core.Assa;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace Nikse.SubtitleEdit.Logic
{
    /// <summary>
    /// GDI+ text measurement at ASSA Draw's fixed 100px measuring size, for AssaTextLayout.
    /// </summary>
    public sealed class GdiAssaTextMeasurer : IAssaTextMeasurer
    {
        private readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();
        private readonly Bitmap _bitmap = new Bitmap(1, 1);
        private readonly Graphics _graphics;
        private readonly StringFormat _format = (StringFormat)StringFormat.GenericTypographic.Clone();

        public GdiAssaTextMeasurer()
        {
            _graphics = Graphics.FromImage(_bitmap);
            _graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            _format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip;
        }

        public AssaTextSize Measure(string text, string fontName, bool bold)
        {
            var font = GetFont(fontName, bold);
            text = text ?? string.Empty;
            if (text.Length == 0)
            {
                return new AssaTextSize(0, font.GetHeight(_graphics));
            }

            var size = _graphics.MeasureString(text, font, new SizeF(100000, 100000), _format);
            return new AssaTextSize(size.Width, Math.Max(size.Height, font.GetHeight(_graphics)));
        }

        private Font GetFont(string fontName, bool bold)
        {
            if (string.IsNullOrWhiteSpace(fontName))
            {
                fontName = "Arial";
            }

            var key = fontName + (bold ? "|b" : "|r");
            Font font;
            if (!_fonts.TryGetValue(key, out font))
            {
                try
                {
                    font = new Font(fontName, 100f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                }
                catch
                {
                    font = new Font(FontFamily.GenericSansSerif, 100f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                }

                _fonts[key] = font;
            }

            return font;
        }
    }
}
