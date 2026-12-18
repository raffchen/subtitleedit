using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Xml;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// A style category from a Subtitle Edit 4 category export (".template").
    /// </summary>
    public sealed class Se4StyleCategory
    {
        public string Name { get; }
        public bool IsDefault { get; }
        public List<SsaStyle> Styles { get; }

        public Se4StyleCategory(string name, bool isDefault, List<SsaStyle> styles)
        {
            Name = name;
            IsDefault = isDefault;
            Styles = styles;
        }
    }

    /// <summary>
    /// Reads ASSA/SSA styles from .sty files, subtitle files and style-only export files.
    /// Ported from Subtitle Edit v5 (StyleFileImportHelper), adapted to v4 color and file types.
    /// </summary>
    public static class StyleFileImportHelper
    {
        public const string Se4CategoriesTemplateExtension = ".template";

        public static bool IsSe4CategoriesTemplate(string fileName)
            => fileName.EndsWith(Se4CategoriesTemplateExtension, StringComparison.OrdinalIgnoreCase);

        public static List<Se4StyleCategory> LoadSe4CategoriesTemplate(string fileName)
        {
            var list = new List<Se4StyleCategory>();
            var doc = new XmlDocument { XmlResolver = null };
            try
            {
                using (var reader = XmlReader.Create(fileName, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                {
                    doc.Load(reader);
                }
            }
            catch
            {
                return list;
            }

            var categoryNodes = doc.DocumentElement == null ? null : doc.DocumentElement.SelectNodes("//Category");
            if (categoryNodes == null)
            {
                return list;
            }

            foreach (XmlNode categoryNode in categoryNodes)
            {
                var nameNode = categoryNode.SelectSingleNode("Name");
                var name = nameNode == null ? null : nameNode.InnerText.Trim();
                var defaultNode = categoryNode.SelectSingleNode("CategoryIsDefault");
                string isDefaultText = defaultNode == null ? null : defaultNode.InnerText.Trim();
                bool isDefault;
                bool.TryParse(isDefaultText, out isDefault);

                var styles = new List<SsaStyle>();
                var styleNodes = categoryNode.SelectNodes("Style");
                if (styleNodes != null)
                {
                    foreach (XmlNode styleNode in styleNodes)
                    {
                        styles.Add(ReadSe4Style(styleNode));
                    }
                }

                list.Add(new Se4StyleCategory(string.IsNullOrEmpty(name) ? "Untitled" : name, isDefault, styles));
            }

            return list;
        }

        private static SsaStyle ReadSe4Style(XmlNode styleNode)
        {
            var style = new SsaStyle();

            var name = GetText(styleNode, "Name");
            if (!string.IsNullOrWhiteSpace(name))
            {
                style.Name = name.Trim();
            }

            var fontName = GetText(styleNode, "FontName");
            if (!string.IsNullOrWhiteSpace(fontName))
            {
                style.FontName = fontName.Trim();
            }

            style.FontSize = GetDecimal(styleNode, style.FontSize, "FontSize");
            style.Primary = GetColor(styleNode, style.Primary, "PrimaryColor", "Primary");
            style.Secondary = GetColor(styleNode, style.Secondary, "SecondaryColor", "Secondary");
            style.Outline = GetColor(styleNode, style.Outline, "OutlineColor", "Outline");
            style.Background = GetColor(styleNode, style.Background, "BackgroundColor", "Background");
            style.ShadowWidth = GetDecimal(styleNode, style.ShadowWidth, "ShadowWidth");
            style.OutlineWidth = GetDecimal(styleNode, style.OutlineWidth, "OutlineWidth");
            style.MarginLeft = (int)GetDecimal(styleNode, style.MarginLeft, "MarginLeft");
            style.MarginRight = (int)GetDecimal(styleNode, style.MarginRight, "MarginRight");
            style.MarginVertical = (int)GetDecimal(styleNode, style.MarginVertical, "MarginVertical");

            var alignment = GetText(styleNode, "Alignment");
            alignment = alignment == null ? null : alignment.Trim();
            int parsedAlignment;
            if (!string.IsNullOrEmpty(alignment) && int.TryParse(alignment, NumberStyles.None, CultureInfo.InvariantCulture, out parsedAlignment) && parsedAlignment >= 1 && parsedAlignment <= 9)
            {
                style.Alignment = alignment;
            }

            var borderStyle = GetText(styleNode, "BorderStyle");
            borderStyle = borderStyle == null ? null : borderStyle.Trim();
            if (!string.IsNullOrEmpty(borderStyle))
            {
                style.BorderStyle = borderStyle;
            }

            return style;
        }

        private static string GetText(XmlNode node, params string[] names)
        {
            foreach (var name in names)
            {
                var subNode = node.SelectSingleNode(name);
                if (subNode != null)
                {
                    return subNode.InnerText;
                }
            }

            return null;
        }

        private static decimal GetDecimal(XmlNode node, decimal defaultValue, params string[] names)
        {
            var text = GetText(node, names);
            text = text == null ? null : text.Trim().Replace(',', '.');
            decimal parsed;
            return !string.IsNullOrEmpty(text) && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                ? parsed
                : defaultValue;
        }

        private static Color GetColor(XmlNode node, Color defaultValue, params string[] names)
        {
            var text = GetText(node, names);
            text = text == null ? null : text.Trim();
            if (string.IsNullOrEmpty(text))
            {
                return defaultValue;
            }

            try
            {
                return ColorTranslator.FromHtml(text);
            }
            catch
            {
                return defaultValue;
            }
        }

        /// <summary>
        /// Reads ASSA/SSA styles from a file picked for style import: Aegisub .sty, subtitle
        /// files, and style-only files without dialogue lines.
        /// </summary>
        public static List<SsaStyle> LoadStyles(string fileName, SubtitleFormat format)
        {
            if (fileName.EndsWith(".sty", StringComparison.OrdinalIgnoreCase))
            {
                var content = ReadAllText(fileName);
                if (content == null)
                {
                    return new List<SsaStyle>();
                }

                var styHeader = "[V4+ Styles]" + Environment.NewLine +
                                SsaStyle.DefaultAssStyleFormat + Environment.NewLine +
                                content;
                return AdvancedSubStationAlpha.GetSsaStylesFromHeader(styHeader);
            }

            var subtitle = Subtitle.Parse(fileName, format);
            if (subtitle != null && !string.IsNullOrEmpty(subtitle.Header))
            {
                return AdvancedSubStationAlpha.GetSsaStylesFromHeader(subtitle.Header);
            }

            return GetStylesFromStyleOnlyFile(ReadAllText(fileName));
        }

        public static List<SsaStyle> LoadStylesForSsa(string fileName)
        {
            var isAss = fileName.EndsWith(".ass", StringComparison.OrdinalIgnoreCase);
            var styles = LoadStyles(fileName, isAss ? (SubtitleFormat)new AdvancedSubStationAlpha() : new SubStationAlpha());
            if (styles.Count == 0 && !fileName.EndsWith(".sty", StringComparison.OrdinalIgnoreCase))
            {
                styles = LoadStyles(fileName, isAss ? (SubtitleFormat)new SubStationAlpha() : new AdvancedSubStationAlpha());
            }

            return styles;
        }

        private static List<SsaStyle> GetStylesFromStyleOnlyFile(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return new List<SsaStyle>();
            }

            var eventsIndex = text.IndexOf("[Events]", StringComparison.OrdinalIgnoreCase);
            var header = eventsIndex >= 0 ? text.Substring(0, eventsIndex) : text;

            if (header.IndexOf("[V4+ Styles]", StringComparison.OrdinalIgnoreCase) < 0 &&
                header.IndexOf("[V4 Styles]", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return new List<SsaStyle>();
            }

            return AdvancedSubStationAlpha.GetSsaStylesFromHeader(header);
        }

        private static string ReadAllText(string fileName)
        {
            try
            {
                return File.ReadAllText(fileName);
            }
            catch
            {
                return null;
            }
        }
    }
}
