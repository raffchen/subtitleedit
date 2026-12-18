using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// A shape saved to the ASSA Draw shape library.
    /// </summary>
    public class AssaDrawShapeDefinition
    {
        public string Name { get; set; } = string.Empty;
        public List<AssaDrawShapePart> Parts { get; set; } = new List<AssaDrawShapePart>();
    }

    /// <summary>
    /// One color/layer part of a saved library shape: ASSA drawing commands (may hold several "m" shapes).
    /// </summary>
    public class AssaDrawShapePart
    {
        public string Drawing { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;
        public bool IsEraser { get; set; }
    }

    /// <summary>
    /// Persists ASSA Draw's user shape library as a small XML file in the data directory.
    /// Ported from v5 Se.Settings.Assa.DrawShapeLibrary, adapted to v4 storage.
    /// </summary>
    public static class AssaDrawShapeStore
    {
        public const string FileName = "AssaDrawShapes.xml";

        public static string GetDefaultFileName()
        {
            return Path.Combine(Configuration.DataDirectory, FileName);
        }

        public static List<AssaDrawShapeDefinition> Load(string fileName = null)
        {
            var path = string.IsNullOrEmpty(fileName) ? GetDefaultFileName() : fileName;
            if (!File.Exists(path))
            {
                return new List<AssaDrawShapeDefinition>();
            }

            try
            {
                using (var stream = File.OpenRead(path))
                {
                    var serializer = new XmlSerializer(typeof(List<AssaDrawShapeDefinition>));
                    var loaded = serializer.Deserialize(stream) as List<AssaDrawShapeDefinition>;
                    return loaded ?? new List<AssaDrawShapeDefinition>();
                }
            }
            catch
            {
                return new List<AssaDrawShapeDefinition>();
            }
        }

        public static void Save(string fileName, IEnumerable<AssaDrawShapeDefinition> shapes)
        {
            var path = string.IsNullOrEmpty(fileName) ? GetDefaultFileName() : fileName;
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var list = shapes == null ? new List<AssaDrawShapeDefinition>() : shapes.ToList();
            var serializer = new XmlSerializer(typeof(List<AssaDrawShapeDefinition>));
            var tempPath = path + ".tmp";
            using (var stream = File.Create(tempPath))
            {
                serializer.Serialize(stream, list);
            }

            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(tempPath, path);
        }

        public static AssaDrawShapeDefinition Add(string name, IEnumerable<DrawShape> shapes, string fileName = null)
        {
            var parts = new List<AssaDrawShapePart>();
            var withPoints = shapes == null ? new List<DrawShape>() : shapes.Where(s => s.Points.Count > 0).ToList();
            foreach (var group in withPoints.GroupBy(s => new { s.Layer, s.IsEraser }).OrderBy(g => g.Key.Layer).ThenBy(g => g.Key.IsEraser))
            {
                var list = group.ToList();
                parts.Add(new AssaDrawShapePart
                {
                    Drawing = string.Join(" ", list.Select(s => s.ToAssa()).ToArray()),
                    Color = FormatColor(list[0].ForeColor),
                    IsEraser = group.Key.IsEraser,
                });
            }

            var saved = new AssaDrawShapeDefinition
            {
                Name = string.IsNullOrWhiteSpace(name) ? "Shape" : name.Trim(),
                Parts = parts,
            };
            var path = string.IsNullOrEmpty(fileName) ? GetDefaultFileName() : fileName;
            var all = Load(path);
            all.Add(saved);
            Save(path, all);
            return saved;
        }

        public static bool Remove(AssaDrawShapeDefinition saved, string fileName = null)
        {
            if (saved == null)
            {
                return false;
            }

            var path = string.IsNullOrEmpty(fileName) ? GetDefaultFileName() : fileName;
            var all = Load(path);
            var removed = all.Remove(saved);
            if (!removed)
            {
                // Definitions re-read from disk are different instances; match by name and parts.
                removed = all.RemoveAll(s => s.Name == saved.Name && PartsEqual(s.Parts, saved.Parts)) > 0;
            }

            if (removed)
            {
                Save(path, all);
            }

            return removed;
        }

        private static bool PartsEqual(List<AssaDrawShapePart> a, List<AssaDrawShapePart> b)
        {
            if (a == null || b == null)
            {
                return a == b;
            }

            if (a.Count != b.Count)
            {
                return false;
            }

            for (var i = 0; i < a.Count; i++)
            {
                if (a[i].Drawing != b[i].Drawing || a[i].Color != b[i].Color || a[i].IsEraser != b[i].IsEraser)
                {
                    return false;
                }
            }

            return true;
        }

        public static string FormatColor(Color color)
        {
            return color.ToArgb().ToString("X8", CultureInfo.InvariantCulture);
        }

        public static Color ParseColor(string text)
        {
            uint value;
            if (!string.IsNullOrEmpty(text) && text.Length == 8 &&
                uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
            {
                return Color.FromArgb(unchecked((int)value));
            }

            return Color.White;
        }
    }
}
