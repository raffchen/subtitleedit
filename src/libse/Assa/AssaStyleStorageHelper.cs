using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// Applies the styles-storage default to subtitles about to use an ASSA/SSA format.
    /// Ported from Subtitle Edit v5 (AssaStyleStorageHelper), adapted to the v4 unified
    /// AssaStyleStorageCategories storage in Configuration.Settings.
    /// </summary>
    public static class AssaStyleStorageHelper
    {
        private static List<AssaStorageCategory> GetStorage()
        {
            return Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories;
        }

        private static bool HasSsaOrAssaStyles(string header)
        {
            return !string.IsNullOrEmpty(header) &&
                   (header.IndexOf("[V4+ Styles]", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    header.IndexOf("[V4 Styles]", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static AssaStorageCategory GetDefaultStorageCategory(SubtitleFormat format)
        {
            return GetStorage().FirstOrDefault(c => c.IsDefault);
        }

        public static SsaStyle GetDefaultStorageStyle(SubtitleFormat format)
        {
            var defaultCategory = GetDefaultStorageCategory(format);
            if (defaultCategory != null && defaultCategory.Styles != null && defaultCategory.Styles.Count > 0)
            {
                return defaultCategory.Styles[0];
            }

            return null;
        }

        /// <summary>
        /// Returns the storage styles that make up the default template, mirroring SE 4's
        /// default style storage category: the whole category containing the default style
        /// (or the built-in empty-name category when no style is marked default).
        /// </summary>
        public static List<SsaStyle> GetDefaultStorageStyles(SubtitleFormat format)
        {
            var defaultCategory = GetDefaultStorageCategory(format);
            if (defaultCategory == null || defaultCategory.Styles == null)
            {
                return new List<SsaStyle>();
            }

            var list = defaultCategory.Styles.Where(s => s != null).ToList();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return list.Where(s => !string.IsNullOrEmpty(s.Name) && seenNames.Add(s.Name)).ToList();
        }

        public static string GetStyleNameForNewParagraph(Subtitle subtitle, SubtitleFormat format, string neighborStyle = null)
        {
            if (HasSsaOrAssaStyles(subtitle.Header))
            {
                var existingStyles = AdvancedSubStationAlpha.GetStylesFromHeader(subtitle.Header);
                if (existingStyles.Count > 0)
                {
                    return ResolveExistingFileStyle(existingStyles, format, neighborStyle);
                }
            }

            var storageStyles = GetDefaultStorageStyles(format);
            if (storageStyles.Count > 0)
            {
                subtitle.Header = MakeHeaderFromStorageStyles(subtitle.Header, storageStyles, format);
                return storageStyles[0].Name;
            }

            if (string.IsNullOrEmpty(subtitle.Header))
            {
                subtitle.Header = format is SubStationAlpha
                    ? SubStationAlpha.DefaultHeader
                    : AdvancedSubStationAlpha.DefaultHeader;
            }

            return AdvancedSubStationAlpha.GetStylesFromHeader(subtitle.Header).FirstOrDefault() ?? "Default";
        }

        private static string ResolveExistingFileStyle(List<string> existingStyles, SubtitleFormat format, string neighborStyle)
        {
            return FindStyle(existingStyles, neighborStyle) ??
                   FindStyle(existingStyles, GetDefaultStorageStyle(format) == null ? null : GetDefaultStorageStyle(format).Name) ??
                   FindStyle(existingStyles, "Default") ??
                   existingStyles[0];
        }

        private static string FindStyle(List<string> existingStyles, string name)
        {
            return string.IsNullOrEmpty(name)
                ? null
                : existingStyles.FirstOrDefault(s => s.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        public static bool ApplyDefaultStorageStyleForFormatConversion(Subtitle subtitle, SubtitleFormat format)
        {
            if (subtitle == null || !(format is AdvancedSubStationAlpha || format is SubStationAlpha))
            {
                return false;
            }

            if (HasSsaOrAssaStyles(subtitle.Header))
            {
                return false;
            }

            return ApplyDefaultStorageStyle(subtitle, format);
        }

        public static bool ApplyDefaultStorageStyle(Subtitle subtitle, SubtitleFormat format)
        {
            var storageStyles = GetDefaultStorageStyles(format);
            if (storageStyles.Count == 0)
            {
                return false;
            }

            subtitle.Header = MakeHeaderFromStorageStyles(subtitle.Header, storageStyles, format);
            foreach (var p in subtitle.Paragraphs)
            {
                p.Extra = storageStyles[0].Name;
            }

            return true;
        }

        private static string MakeHeaderFromStorageStyles(string existingHeader, List<SsaStyle> storageStyles, SubtitleFormat format)
        {
            var styles = storageStyles.Select(s => new SsaStyle(s)).ToList();
            var baseHeader = existingHeader;
            if (string.IsNullOrEmpty(baseHeader) || baseHeader.IndexOf("[V4+ Styles]", StringComparison.OrdinalIgnoreCase) < 0)
            {
                baseHeader = AdvancedSubStationAlpha.DefaultHeader;
            }

            var assaHeader = AdvancedSubStationAlpha.GetHeaderAndStylesFromAdvancedSubStationAlpha(baseHeader, styles);
            return format is SubStationAlpha
                ? SubStationAlpha.GetHeaderAndStylesFromAdvancedSubStationAlpha(assaHeader, string.Empty)
                : assaHeader;
        }
    }
}
