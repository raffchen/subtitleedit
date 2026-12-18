using Nikse.SubtitleEdit.Core.Common;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// A font from SE's Fonts folder: a family/face name plus the file (and face index
    /// within a .ttc/.otc collection) it was read from.
    /// </summary>
    public sealed class CollectedFont
    {
        public string Name { get; private set; }
        public string FilePath { get; private set; }
        public int FaceIndex { get; private set; }

        public CollectedFont(string name, string filePath, int faceIndex)
        {
            Name = name;
            FilePath = filePath;
            FaceIndex = faceIndex;
        }
    }

    /// <summary>
    /// UI-agnostic font file helpers ported from v5 FontHelper/FontFaces: enumerate
    /// fonts in the collected Fonts folder, read Win32/libass face names from the
    /// OpenType name table, and locate font files by family name.
    /// </summary>
    public static class AssaFontFiles
    {
        private static readonly string[] FontFileExtensions = { ".ttf", ".otf", ".ttc", ".otc" };

        public static IEnumerable<string> EnumerateFontFiles(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                yield break;
            }

            List<string> files;
            try
            {
                files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories).ToList();
            }
            catch
            {
                yield break;
            }

            foreach (var file in files)
            {
                if (FontFileExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                {
                    yield return file;
                }
            }
        }

        public static List<CollectedFont> GetFontsFolderFonts(string fontsFolder)
        {
            var fonts = new List<CollectedFont>();
            foreach (var file in EnumerateFontFiles(fontsFolder))
            {
                for (var index = 0; index < 30; index++)
                {
                    using (var typeface = SKTypeface.FromFile(file, index))
                    {
                        if (typeface == null)
                        {
                            break;
                        }

                        foreach (var name in new[] { GetFaceName(typeface), typeface.FamilyName })
                        {
                            if (!string.IsNullOrEmpty(name) &&
                                !fonts.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                            {
                                fonts.Add(new CollectedFont(name, file, index));
                            }
                        }
                    }
                }
            }

            fonts.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
            return fonts;
        }

        public static List<string> GetFontsFolderFontNames(string fontsFolder)
        {
            return GetFontsFolderFonts(fontsFolder).Select(f => f.Name).ToList();
        }

        /// <summary>
        /// The folders font files are searched in: SE's own Fonts folder first, so a
        /// collected font counts as found even when it is not installed, then the
        /// platform font folders.
        /// </summary>
        public static List<string> GetFontFolders(string fontsFolder)
        {
            var folders = new List<string>();
            if (!string.IsNullOrEmpty(fontsFolder))
            {
                folders.Add(fontsFolder);
            }

            if (Configuration.IsRunningOnWindows)
            {
                folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts"));
                var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(localAppData))
                {
                    folders.Add(Path.Combine(localAppData, "Microsoft", "Windows", "Fonts"));
                }
            }
            else
            {
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (Configuration.IsRunningOnMac)
                {
                    folders.Add("/System/Library/Fonts");
                    folders.Add("/Library/Fonts");
                    folders.Add(Path.Combine(home, "Library", "Fonts"));
                }
                else
                {
                    folders.Add("/usr/share/fonts");
                    folders.Add("/usr/local/share/fonts");
                    folders.Add(Path.Combine(home, ".fonts"));
                    folders.Add(Path.Combine(home, ".local", "share", "fonts"));
                }
            }

            return folders;
        }

        public static Dictionary<string, List<string>> FindFontFiles(
            ICollection<string> fontNames,
            CancellationToken cancellationToken,
            Action<string, string> onFound = null,
            IEnumerable<string> folders = null)
        {
            var wanted = new HashSet<string>(fontNames, StringComparer.OrdinalIgnoreCase);
            var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            foreach (var fontFile in (folders ?? GetFontFolders(Configuration.FontsDirectory)).SelectMany(EnumerateFontFiles))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return result;
                }

                for (var index = 0; index < 30; index++)
                {
                    using (var typeface = SKTypeface.FromFile(fontFile, index))
                    {
                        if (typeface == null)
                        {
                            break;
                        }

                        foreach (var name in new[] { typeface.FamilyName, GetFaceName(typeface) })
                        {
                            if (string.IsNullOrEmpty(name) || !wanted.Contains(name))
                            {
                                continue;
                            }

                            List<string> files;
                            if (!result.TryGetValue(name, out files))
                            {
                                files = new List<string>();
                                result[name] = files;
                            }

                            if (!files.Contains(fontFile, StringComparer.OrdinalIgnoreCase))
                            {
                                files.Add(fontFile);
                                if (onFound != null)
                                {
                                    onFound(name, fontFile);
                                }
                            }
                        }
                    }
                }
            }

            foreach (var name in wanted)
            {
                if (!result.ContainsKey(name))
                {
                    result[name] = new List<string>();
                }
            }

            return result;
        }

        /// <summary>
        /// The Win32/GDI (name ID 1) face name of a typeface; falls back to the Skia family name.
        /// libass on Windows matches name ID 1, while Skia exposes the typographic family name.
        /// </summary>
        public static string GetFaceName(SKTypeface typeface)
        {
            return ReadWin32FamilyName(typeface) ?? typeface.FamilyName;
        }

        public static string ReadWin32FamilyName(SKTypeface typeface)
        {
            if (typeface == null)
            {
                return null;
            }

            byte[] data;
            try
            {
                data = typeface.GetTableData(0x6E616D65u); // 'name' table tag
            }
            catch
            {
                return null;
            }

            if (data == null || data.Length < 6)
            {
                return null;
            }

            var count = (data[2] << 8) | data[3];
            var stringOffset = (data[4] << 8) | data[5];
            string fallback = null;

            for (var i = 0; i < count; i++)
            {
                var r = 6 + i * 12;
                if (r + 12 > data.Length)
                {
                    break;
                }

                var platformId = (data[r] << 8) | data[r + 1];
                var encodingId = (data[r + 2] << 8) | data[r + 3];
                var languageId = (data[r + 4] << 8) | data[r + 5];
                var nameId = (data[r + 6] << 8) | data[r + 7];
                var length = (data[r + 8] << 8) | data[r + 9];
                var strOffset = (data[r + 10] << 8) | data[r + 11];

                if (platformId != 3 || encodingId != 1 || nameId != 1)
                {
                    continue;
                }

                var pos = stringOffset + strOffset;
                if (pos < 0 || length < 0 || pos + length > data.Length)
                {
                    continue;
                }

                var name = Encoding.BigEndianUnicode.GetString(data, pos, length);
                if (languageId == 0x0409)
                {
                    return name;
                }

                if (fallback == null)
                {
                    fallback = name;
                }
            }

            return fallback;
        }

        /// <summary>
        /// Loads the face in <paramref name="fontFile"/> whose family/face name matches
        /// <paramref name="fontName"/>; falls back to the first face.
        /// </summary>
        public static SKTypeface LoadTypefaceForName(string fontFile, string fontName)
        {
            for (var index = 0; index < 30; index++)
            {
                var candidate = SKTypeface.FromFile(fontFile, index);
                if (candidate == null)
                {
                    break;
                }

                if (string.Equals(fontName, candidate.FamilyName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(fontName, GetFaceName(candidate), StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }

                candidate.Dispose();
            }

            return SKTypeface.FromFile(fontFile, 0);
        }

        public static SKTypeface LoadTypefaceForNameFromBytes(byte[] bytes, string fontName)
        {
            using (var data = SKData.CreateCopy(bytes))
            {
                for (var index = 0; index < 30; index++)
                {
                    var candidate = SKTypeface.FromData(data, index);
                    if (candidate == null)
                    {
                        break;
                    }

                    if (string.Equals(fontName, candidate.FamilyName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(fontName, GetFaceName(candidate), StringComparison.OrdinalIgnoreCase))
                    {
                        return candidate;
                    }

                    candidate.Dispose();
                }

                return SKTypeface.FromData(data, 0);
            }
        }
    }
}
