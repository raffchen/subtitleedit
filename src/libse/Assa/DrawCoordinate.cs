using System.Drawing;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// Represents a coordinate point in an ASSA drawing shape.
    /// </summary>
    public class DrawCoordinate
    {
        public DrawShape DrawShape { get; set; }
        public DrawCoordinateType DrawType { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public Color PointColor { get; set; }

        public bool IsBeizer => DrawType == DrawCoordinateType.BezierCurve ||
                                DrawType == DrawCoordinateType.BezierCurveSupport1 ||
                                DrawType == DrawCoordinateType.BezierCurveSupport2;

        public DrawCoordinate(DrawShape drawShape, DrawCoordinateType drawType, float x, float y, Color pointColor)
        {
            DrawShape = drawShape;
            DrawType = drawType;
            X = x;
            Y = y;
            PointColor = pointColor;
        }

        public string GetText(float x, float y)
        {
            switch (DrawType)
            {
                case DrawCoordinateType.Move:
                    return $"Move to {x:0.#} {y:0.#}";
                case DrawCoordinateType.Line:
                    return $"Line to {x:0.#} {y:0.#}";
                case DrawCoordinateType.BezierCurve:
                    return $"Bezier to {x:0.#} {y:0.#}";
                case DrawCoordinateType.BezierCurveSupport1:
                    return $"  Control 1: {x:0.#} {y:0.#}";
                case DrawCoordinateType.BezierCurveSupport2:
                    return $"  Control 2: {x:0.#} {y:0.#}";
                default:
                    return $"{x:0.#} {y:0.#}";
            }
        }

        public DrawCoordinate Clone()
        {
            return new DrawCoordinate(DrawShape, DrawType, X, Y, PointColor);
        }
    }
}
