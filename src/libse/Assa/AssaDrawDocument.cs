using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// Editable ASSA Draw document: shapes on layers, ASSA output/import, .assadraw files and SVG import.
    /// Ported from Subtitle Edit v5 AssaDrawViewModel orchestration without the Avalonia/UI parts.
    /// </summary>
    public class AssaDrawDocument
    {
        public const string GroupEffectPrefix = "SeGroups:";

        private static readonly Regex RegexIclip = new Regex(@"\\iclip\(([^)]*)\)", RegexOptions.Compiled);
        private static readonly Regex RegexStart = new Regex(@"\{[^}]*\\p1", RegexOptions.Compiled);

        private readonly List<ImportedText> _importedTexts = new List<ImportedText>();

        public List<DrawShape> Shapes { get; } = new List<DrawShape>();
        public int CanvasWidth { get; set; } = 1920;
        public int CanvasHeight { get; set; } = 1080;
        public int LineDurationMs { get; set; } = 2000;
        public string Header { get; set; }
        public string Footer { get; set; }

        private sealed class ImportedText
        {
            public int Layer { get; set; }
            public AssaDrawTextLine.Parsed Parsed { get; set; }
            public bool Hidden { get; set; }
            public int GroupId { get; set; }
            public DrawAnimation Animation { get; set; }
        }

        public static DrawShape MakeRectangle(float x, float y, float width, float height, int layer, Color color)
        {
            var shape = new DrawShape { ForeColor = color, Layer = layer };
            shape.AddPoint(DrawCoordinateType.Line, x, y, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.Line, x + width, y, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.Line, x + width, y + height, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.Line, x, y + height, DrawSettings.PointColor);
            return shape;
        }

        public DrawAnimation GetLayerAnimation(int layer)
        {
            foreach (var shape in Shapes)
            {
                if (shape.Layer == layer && shape.Animation != null && !shape.Animation.IsNone)
                {
                    return shape.Animation;
                }
            }

            return null;
        }

        /// <summary>
        /// What an animation scales and turns around, and what it slides out of the frame: the shape's
        /// group, or else its layer.
        /// </summary>
        public (float X, float Y, (float Left, float Top, float Right, float Bottom) Bounds) GetAnimationAnchor(DrawShape shape)
        {
            List<DrawShape> members;
            if (shape.GroupId != 0)
            {
                members = Shapes.Where(s => s.GroupId == shape.GroupId && !s.IsEraser).ToList();
            }
            else
            {
                members = Shapes.Where(s => s.Layer == shape.Layer && !s.IsEraser).ToList();
            }

            var bounds = DrawShape.GetBounds(members);
            return ((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2, bounds);
        }

        public int NextGroupId()
        {
            var max = 0;
            foreach (var shape in Shapes)
            {
                if (shape.GroupId > max)
                {
                    max = shape.GroupId;
                }
            }

            return max + 1;
        }

        public string GenerateAssaCode()
        {
            if (Shapes.Count == 0)
            {
                return string.Empty;
            }

            var sbDraw = new StringBuilder();
            foreach (var shape in Shapes.Where(s => !s.IsEraser && !s.Hidden && !s.IsTextBox))
            {
                sbDraw.Append(shape.ToAssa());
                sbDraw.Append(' ');
            }

            var sbErase = new StringBuilder();
            foreach (var shape in Shapes.Where(s => s.IsEraser && !s.Hidden && !s.IsTextBox))
            {
                sbErase.Append(shape.ToAssa());
                sbErase.Append(' ');
            }

            var drawCode = sbDraw.ToString().Trim();
            var eraseCode = sbErase.ToString().Trim();

            if (string.IsNullOrEmpty(drawCode) && string.IsNullOrEmpty(eraseCode))
            {
                return string.Empty;
            }

            var result = new StringBuilder();
            if (!string.IsNullOrEmpty(eraseCode))
            {
                result.Append("{\\iclip(").Append(eraseCode).Append(")}");
            }

            if (!string.IsNullOrEmpty(drawCode))
            {
                result.Append('{');
                var outlineShape = Shapes.FirstOrDefault(s => !s.IsEraser && !s.Hidden && !s.IsTextBox);
                if (outlineShape != null && outlineShape.OutlineWidth > 0)
                {
                    AssaDrawTextLine.AppendOutline(result, outlineShape.OutlineWidth, outlineShape.OutlineColor);
                }

                result.Append("\\p1}").Append(drawCode).Append("{\\p0}");
            }

            return result.ToString();
        }

        /// <summary>
        /// The drawing as ASSA lines. hiddenAsComments/withGroups are used for .assadraw saving.
        /// </summary>
        public Subtitle GenerateSubtitle(IAssaTextMeasurer measurer, bool includeAll = false, bool hiddenAsComments = false, bool withGroups = false, bool withAnimation = true)
        {
            var subtitle = new Subtitle
            {
                Header = string.IsNullOrEmpty(Header) ? AdvancedSubStationAlpha.DefaultHeader : Header,
                Footer = Footer ?? string.Empty,
            };

            int width;
            int height;
            if (!TryGetPlayRes(subtitle.Header, out width, out height))
            {
                subtitle.Header = AdvancedSubStationAlpha.SetResolution(subtitle.Header, CanvasWidth, CanvasHeight);
            }

            var colorToStyleName = new Dictionary<Color, string>();
            var layers = new List<LayerRun>();
            foreach (var group in Shapes.Where(s => !s.Hidden || includeAll || hiddenAsComments).GroupBy(s => s.Layer).OrderBy(g => g.Key))
            {
                var groupShapes = group.ToList();
                if (!hiddenAsComments)
                {
                    layers.Add(new LayerRun(group.Key, groupShapes, false));
                    continue;
                }

                // Runs of visible and hidden shapes, so the shape order survives a save and load
                List<DrawShape> run = null;
                foreach (var shape in groupShapes)
                {
                    if (run == null || shape.Hidden != layers[layers.Count - 1].IsComment)
                    {
                        run = new List<DrawShape>();
                        layers.Add(new LayerRun(group.Key, run, shape.Hidden));
                    }

                    run.Add(shape);
                }
            }

            foreach (var layerRun in layers)
            {
                var firstShape = GetLayerStyleShape(layerRun.Shapes);
                if (firstShape != null && !colorToStyleName.ContainsKey(firstShape.ForeColor))
                {
                    var color = firstShape.ForeColor;
                    var colorName = GetColorName(color);
                    var styleName = "AssaDraw" + colorName;
                    colorToStyleName[color] = styleName;

                    var style = new SsaStyle
                    {
                        Name = styleName,
                        Alignment = "7", // top/left
                        MarginVertical = 0,
                        MarginLeft = 0,
                        MarginRight = 0,
                        ShadowWidth = 0,
                        OutlineWidth = 0,
                        Primary = color,
                    };
                    subtitle.Header = AdvancedSubStationAlpha.AddSsaStyle(style, subtitle.Header);
                }
            }

            var hasText = layers.Any(l => l.Shapes.Any(s => s.HasText));
            if (hasText)
            {
                subtitle.Header = AdvancedSubStationAlpha.AddSsaStyle(new SsaStyle
                {
                    Name = AssaDrawTextLine.StyleName,
                    Alignment = "5",
                    MarginVertical = 0,
                    MarginLeft = 0,
                    MarginRight = 0,
                    ShadowWidth = 0,
                    OutlineWidth = 0,
                    BorderStyle = "1",
                }, subtitle.Header);
            }

            var sbDraw = new StringBuilder();
            var sbErase = new StringBuilder();
            var finalText = new StringBuilder();
            foreach (var layerRun in layers)
            {
                sbDraw.Clear();
                sbErase.Clear();
                var layerKey = layerRun.Key;
                var layer = layerRun.Shapes;
                var isComment = layerRun.IsComment;
                var firstShape = GetLayerStyleShape(layer);

                var animation = withAnimation && firstShape != null ? GetLayerAnimation(layerKey) : null;
                var anchor = animation != null ? GetAnimationAnchor(firstShape) : default((float X, float Y, (float Left, float Top, float Right, float Bottom) Bounds));

                foreach (var shape in layer.Where(p => !p.IsEraser && !p.IsTextBox))
                {
                    sbDraw.Append(animation != null ? shape.ToAssa(anchor.X, anchor.Y) : shape.ToAssa());
                    sbDraw.Append("  ");
                }

                foreach (var shape in layer.Where(p => p.IsEraser && !p.IsTextBox))
                {
                    sbErase.Append(shape.ToAssa());
                    sbErase.Append("  ");
                }

                var drawText = sbDraw.ToString().Trim();
                var eraseText = sbErase.ToString().Trim();

                if (!string.IsNullOrEmpty(drawText) || !string.IsNullOrEmpty(eraseText))
                {
                    finalText.Clear();

                    if (!string.IsNullOrEmpty(eraseText))
                    {
                        finalText.Append("{\\iclip(").Append(eraseText).Append(")}");
                    }

                    if (!string.IsNullOrEmpty(drawText))
                    {
                        finalText.Append('{');
                        if (firstShape != null && !firstShape.IsEraser && firstShape.OutlineWidth > 0)
                        {
                            AssaDrawTextLine.AppendOutline(finalText, firstShape.OutlineWidth, firstShape.OutlineColor);
                        }

                        finalText.Append("\\p1}").Append(drawText).Append("{\\p0}");
                    }

                    if (finalText.Length > 0 && animation != null)
                    {
                        var origin = string.Empty;
                        if (animation.OriginKind != DrawAnimationOrigin.Anchor)
                        {
                            var org = animation.GetOrigin(anchor.X, anchor.Y, anchor.Bounds, CanvasWidth, CanvasHeight);
                            if (org.HasValue)
                            {
                                origin = "\\org(" + FormatCoordinate(org.Value.X) + "," + FormatCoordinate(org.Value.Y) + ")";
                            }
                        }

                        finalText.Insert(0, "{\\an7" +
                            animation.GetPositionTag(anchor.X, anchor.Y, LineDurationMs, anchor.Bounds, CanvasWidth, CanvasHeight) +
                            origin + animation.GetEffectTags(LineDurationMs, 0, anchor.Bounds, CanvasWidth, CanvasHeight) + "}" +
                            animation.FormatMarker(anchor.X, anchor.Y));
                    }

                    if (finalText.Length > 0)
                    {
                        var styleName = string.Empty;
                        if (firstShape != null)
                        {
                            string resolvedStyle;
                            styleName = colorToStyleName.TryGetValue(firstShape.ForeColor, out resolvedStyle) ? resolvedStyle : "Default";
                        }

                        var paragraph = new Paragraph(finalText.ToString(), 0, 10000)
                        {
                            Layer = layerKey,
                            IsComment = isComment,
                            Extra = styleName,
                            Effect = withGroups ? GetGroupEffect(layer) : null,
                        };
                        subtitle.Paragraphs.Add(paragraph);
                    }
                }

                foreach (var shape in layer.Where(s => s.HasText && s.Points.Count > 0))
                {
                    var textAnimation = withAnimation ? GetLayerAnimation(layerKey) : null;
                    var textLine = AssaDrawTextLine.Format(shape, measurer);
                    if (textAnimation != null)
                    {
                        textLine = AddTextAnimation(textLine, shape, textAnimation);
                    }

                    subtitle.Paragraphs.Add(new Paragraph(textLine, 0, 10000)
                    {
                        Layer = layerKey,
                        IsComment = isComment,
                        Extra = AssaDrawTextLine.StyleName,
                        Effect = withGroups && shape.IsTextBox && shape.GroupId != 0 ? GroupEffectPrefix + shape.GroupId.ToString(CultureInfo.InvariantCulture) : null,
                    });
                }
            }

            return subtitle;
        }

        public string GenerateAssaDrawText(IAssaTextMeasurer measurer)
        {
            var subtitle = GenerateSubtitle(measurer, hiddenAsComments: true, withGroups: true);
            return new AdvancedSubStationAlpha().ToText(subtitle, string.Empty);
        }

        private string AddTextAnimation(string textLine, DrawShape shape, DrawAnimation animation)
        {
            var anchor = GetAnimationAnchor(shape);
            var bounds = shape.GetTextBounds();
            var left = bounds.Left;
            var top = bounds.Top;
            var right = bounds.Right;
            var bottom = bounds.Bottom;

            var baseFrz = (float)Math.Round(-shape.GetTextFrame().Angle, 2);
            var origin = animation.GetOrigin(anchor.X, anchor.Y, anchor.Bounds, CanvasWidth, CanvasHeight);
            var originX = origin.HasValue ? origin.Value.X : anchor.X;
            var originY = origin.HasValue ? origin.Value.Y : anchor.Y;

            var position = animation.GetPositionTag((left + right) / 2, (top + bottom) / 2, LineDurationMs, anchor.Bounds, CanvasWidth, CanvasHeight,
                (x, y) => DrawAnimation.MapAroundOrigin(x, y, originX, originY, baseFrz));
            var posStart = textLine.IndexOf("\\pos(", StringComparison.Ordinal);
            if (posStart >= 0)
            {
                var posEnd = textLine.IndexOf(')', posStart);
                if (posEnd > posStart)
                {
                    textLine = textLine.Substring(0, posStart) + position + textLine.Substring(posEnd + 1);
                }
            }

            var blockEnd = textLine.IndexOf('}');
            var effects = "{\\org(" + FormatCoordinate(originX) + "," + FormatCoordinate(originY) + ")" +
                animation.GetEffectTags(LineDurationMs, baseFrz, anchor.Bounds, CanvasWidth, CanvasHeight) + "}";
            if (blockEnd >= 0)
            {
                return textLine.Substring(0, blockEnd + 1) + animation.FormatMarker(anchor.X, anchor.Y) + effects + textLine.Substring(blockEnd + 1);
            }

            return textLine;
        }

        private static string FormatCoordinate(double value)
        {
            return Math.Abs(value) < 0.005 ? "0" : value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string GetGroupEffect(List<DrawShape> layer)
        {
            var drawShapes = layer.Where(s => !s.IsEraser && !s.IsTextBox).ToList();
            var eraseShapes = layer.Where(s => s.IsEraser && !s.IsTextBox).ToList();
            if (drawShapes.Concat(eraseShapes).All(s => s.GroupId == 0))
            {
                return null;
            }

            var effect = GroupEffectPrefix + string.Join(" ", drawShapes.Select(s => s.GroupId.ToString(CultureInfo.InvariantCulture)).ToArray());
            if (eraseShapes.Count > 0)
            {
                effect += "|" + string.Join(" ", eraseShapes.Select(s => s.GroupId.ToString(CultureInfo.InvariantCulture)).ToArray());
            }

            return effect;
        }

        private static void ParseGroupEffect(string effect, out List<int> draw, out List<int> erase)
        {
            draw = new List<int>();
            erase = new List<int>();
            if (string.IsNullOrEmpty(effect) || !effect.StartsWith(GroupEffectPrefix, StringComparison.Ordinal))
            {
                return;
            }

            var parts = effect.Substring(GroupEffectPrefix.Length).Split('|');
            draw = ParseIds(parts[0]);
            erase = parts.Length > 1 ? ParseIds(parts[1]) : new List<int>();
        }

        private static List<int> ParseIds(string text)
        {
            var result = new List<int>();
            foreach (var token in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int id;
                if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out id) && id > 0)
                {
                    result.Add(id);
                }
                else
                {
                    result.Add(0);
                }
            }

            return result;
        }

        private static DrawShape GetLayerStyleShape(IEnumerable<DrawShape> layer)
        {
            DrawShape firstEraser = null;
            foreach (var shape in layer)
            {
                if (shape.IsTextBox)
                {
                    continue;
                }

                if (!shape.IsEraser)
                {
                    return shape;
                }

                if (firstEraser == null)
                {
                    firstEraser = shape;
                }
            }

            return firstEraser;
        }

        private static string GetColorName(Color color)
        {
            var name = GetRgbName(color);
            return color.A < 255 ? name + "A" + color.A.ToString("X2", CultureInfo.InvariantCulture) : name;
        }

        private static string GetRgbName(Color color)
        {
            if (color.R == 255 && color.G == 255 && color.B == 255)
            {
                return "White";
            }

            if (color.R == 0 && color.G == 0 && color.B == 0)
            {
                return "Black";
            }

            if (color.R == 255 && color.G == 0 && color.B == 0)
            {
                return "Red";
            }

            if (color.R == 0 && color.G == 255 && color.B == 0)
            {
                return "Green";
            }

            if (color.R == 0 && color.G == 0 && color.B == 255)
            {
                return "Blue";
            }

            if (color.R == 255 && color.G == 255 && color.B == 0)
            {
                return "Yellow";
            }

            if (color.R == 255 && color.G == 0 && color.B == 255)
            {
                return "Magenta";
            }

            if (color.R == 0 && color.G == 255 && color.B == 255)
            {
                return "Cyan";
            }

            if (color.R == 255 && color.G == 165 && color.B == 0)
            {
                return "Orange";
            }

            return color.R.ToString("X2", CultureInfo.InvariantCulture) +
                   color.G.ToString("X2", CultureInfo.InvariantCulture) +
                   color.B.ToString("X2", CultureInfo.InvariantCulture);
        }

        public static bool TryGetPlayRes(string header, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (string.IsNullOrEmpty(header))
            {
                return false;
            }

            var playResX = AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResX", "[Script Info]", header);
            var playResY = AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResY", "[Script Info]", header);
            return int.TryParse(playResX, NumberStyles.Integer, CultureInfo.InvariantCulture, out width) && width >= 125 && width <= 4096 &&
                   int.TryParse(playResY, NumberStyles.Integer, CultureInfo.InvariantCulture, out height) && height >= 125 && height <= 4096;
        }

        public bool ImportSvgText(string svgText)
        {
            var firstLayer = Shapes.Count == 0 ? 0 : Shapes.Max(s => s.Layer) + 1;
            var result = SvgImporter.Import(svgText, CanvasWidth, CanvasHeight, firstLayer);
            if (result.Shapes.Count == 0)
            {
                return false;
            }

            var groupId = result.Shapes.Count > 1 ? NextGroupId() : 0;
            foreach (var shape in result.Shapes)
            {
                shape.GroupId = groupId;
                Shapes.Add(shape);
            }

            return true;
        }

        public void LoadFromText(string text, string fileName, IAssaTextMeasurer measurer)
        {
            Shapes.Clear();
            _importedTexts.Clear();

            var subtitle = new Subtitle();
            var format = new AdvancedSubStationAlpha();
            format.LoadSubtitle(subtitle, (text ?? string.Empty).SplitToLines(), fileName ?? string.Empty);
            Header = subtitle.Header;
            Footer = subtitle.Footer;

            int width;
            int height;
            if (TryGetPlayRes(subtitle.Header, out width, out height))
            {
                CanvasWidth = width;
                CanvasHeight = height;
            }

            var styles = AdvancedSubStationAlpha.GetSsaStylesFromHeader(subtitle.Header);
            foreach (var paragraph in subtitle.Paragraphs)
            {
                var color = Color.White;
                if (!string.IsNullOrEmpty(paragraph.Extra))
                {
                    var style = styles.FirstOrDefault(s => s.Name.Equals(paragraph.Extra, StringComparison.OrdinalIgnoreCase));
                    if (style != null)
                    {
                        color = style.Primary;
                    }
                }

                ImportLine(paragraph.Text, paragraph.Layer, color, paragraph.IsComment, paragraph.Effect);
            }

            AttachTextLines();
        }

        private void ImportLine(string text, int layer, Color color, bool hidden, string effect)
        {
            List<int> drawGroups;
            List<int> eraseGroups;
            ParseGroupEffect(effect, out drawGroups, out eraseGroups);

            DrawAnimation animation = null;
            float anchorX;
            float anchorY;
            DrawAnimation parsedAnimation;
            var anchored = false;
            if (DrawAnimation.TryParseMarker(text, out parsedAnimation, out anchorX, out anchorY))
            {
                animation = parsedAnimation.IsNone ? null : parsedAnimation;
                anchored = DrawAnimation.IsAnchoredDrawingLine(text);
                text = DrawAnimation.RemoveFromLine(text);
            }

            AssaDrawTextLine.Parsed parsedText;
            if (AssaDrawTextLine.TryParse(text, out parsedText))
            {
                _importedTexts.Add(new ImportedText
                {
                    Layer = layer,
                    Parsed = parsedText,
                    Hidden = hidden,
                    GroupId = drawGroups.Count > 0 ? drawGroups[0] : 0,
                    Animation = animation,
                });
                return;
            }

            var firstNewShape = Shapes.Count;
            ImportDrawingLine(text, layer, color);
            var drawIndex = 0;
            var eraseIndex = 0;
            for (var i = firstNewShape; i < Shapes.Count; i++)
            {
                var shape = Shapes[i];
                shape.Hidden = hidden;
                var groups = shape.IsEraser ? eraseGroups : drawGroups;
                var index = shape.IsEraser ? eraseIndex++ : drawIndex++;
                shape.GroupId = index < groups.Count ? groups[index] : 0;
                shape.Animation = animation == null ? null : animation.Clone();
                if (anchored && !shape.IsEraser)
                {
                    shape.Offset(anchorX, anchorY);
                }
            }
        }

        private void ImportDrawingLine(string text, int layer, Color color)
        {
            var iclipMatch = RegexIclip.Match(text);
            if (iclipMatch.Success)
            {
                Shapes.AddRange(DrawShape.ParseAssa(iclipMatch.Groups[1].Value, layer, color, true));
            }

            if (RegexStart.IsMatch(text))
            {
                var drawingOnly = Regex.Replace(text, @"\{[^}]+\}", string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(drawingOnly))
                {
                    var shapes = DrawShape.ParseAssa(drawingOnly, layer, color, false);
                    float outlineWidth;
                    Color outlineColor;
                    AssaDrawTextLine.ParseOutline(text, out outlineWidth, out outlineColor);
                    foreach (var shape in shapes)
                    {
                        shape.OutlineWidth = outlineWidth;
                        shape.OutlineColor = outlineColor;
                    }

                    Shapes.AddRange(shapes);
                }
            }
        }

        private void AttachTextLines()
        {
            foreach (var imported in _importedTexts)
            {
                var box = imported.Parsed.Box;
                var left = box.Left;
                var top = box.Top;
                var right = box.Right;
                var bottom = box.Bottom;
                var centerX = (left + right) / 2;
                var centerY = (top + bottom) / 2;
                var layer = imported.Layer;
                var hidden = imported.Hidden;
                var host = Shapes
                    .Where(s => s.Layer == layer && s.Hidden == hidden && !s.IsEraser && !s.IsTextBox && !s.HasText && s.Points.Count > 2 && s.HitTest(centerX, centerY, 0))
                    .OrderBy(s =>
                    {
                        var b = s.GetBounds();
                        return (b.Right - b.Left) * (b.Bottom - b.Top);
                    })
                    .FirstOrDefault();
                if (host == null)
                {
                    host = MakeRectangle(left, top, right - left, bottom - top, layer, imported.Parsed.Color ?? Color.White);
                    host.IsTextBox = true;
                    host.Rotate(imported.Parsed.Angle);
                    host.OutlineWidth = imported.Parsed.OutlineWidth;
                    host.OutlineColor = imported.Parsed.OutlineColor;
                    host.Hidden = hidden;
                    host.GroupId = imported.GroupId;
                    Shapes.Add(host);
                }

                if (host.Animation == null)
                {
                    host.Animation = imported.Animation == null ? null : imported.Animation.Clone();
                }

                host.Text = imported.Parsed.Text;
                host.FontName = imported.Parsed.FontName;
                host.FontSize = imported.Parsed.FontSize;
                host.FontBold = imported.Parsed.Bold;
                host.ShrinkToFit = imported.Parsed.ShrinkToFit;
                host.TextColor = imported.Parsed.Color ?? Color.White;
                host.SetTextBounds(left, top, right, bottom, imported.Parsed.Angle);
            }

            _importedTexts.Clear();
        }

        private sealed class LayerRun
        {
            public int Key { get; }
            public List<DrawShape> Shapes { get; }
            public bool IsComment { get; }

            public LayerRun(int key, List<DrawShape> shapes, bool isComment)
            {
                Key = key;
                Shapes = shapes;
                IsComment = isComment;
            }
        }
    }
}
