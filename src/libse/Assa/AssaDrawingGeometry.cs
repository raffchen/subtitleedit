using System.Collections.Generic;
using System.Drawing;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// UI-agnostic parsed ASSA drawing: shapes and flattened figures in drawing coordinates.
    /// Replaces v5's Avalonia StreamGeometry helper; WinForms/Skia renderers can consume the
    /// flattened points directly.
    /// </summary>
    public sealed class AssaDrawingGeometry
    {
        public List<DrawShape> Shapes { get; }
        public (float Left, float Top, float Right, float Bottom) Bounds { get; }

        private AssaDrawingGeometry(List<DrawShape> shapes, (float Left, float Top, float Right, float Bottom) bounds)
        {
            Shapes = shapes;
            Bounds = bounds;
        }

        public static AssaDrawingGeometry FromDrawing(string drawing)
        {
            var shapes = DrawShape.ParseAssa(drawing, 0, Color.White, false);
            var bounds = DrawShape.GetBounds(shapes);
            return new AssaDrawingGeometry(shapes, bounds);
        }

        public List<List<(float X, float Y)>> GetFlattenedFigures()
        {
            var result = new List<List<(float X, float Y)>>();
            foreach (var shape in Shapes)
            {
                result.Add(shape.Flatten());
            }

            return result;
        }
    }
}
