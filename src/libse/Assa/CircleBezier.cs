using System.Drawing;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// Helper class to create circular shapes using Bezier curves.
    /// </summary>
    public static class CircleBezier
    {
        private const float Kappa = 0.5522847498f;

        public static DrawShape MakeCircle(float centerX, float centerY, float radius, int layer, Color foreColor)
        {
            var shape = new DrawShape
            {
                ForeColor = foreColor,
                Layer = layer
            };

            var offset = radius * Kappa;
            var topX = centerX;
            var topY = centerY - radius;

            shape.AddPoint(DrawCoordinateType.BezierCurve, topX, topY, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport1, centerX + offset, centerY - radius, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport2, centerX + radius, centerY - offset, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurve, centerX + radius, centerY, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport1, centerX + radius, centerY + offset, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport2, centerX + offset, centerY + radius, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurve, centerX, centerY + radius, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport1, centerX - offset, centerY + radius, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport2, centerX - radius, centerY + offset, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurve, centerX - radius, centerY, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport1, centerX - radius, centerY - offset, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport2, centerX - offset, centerY - radius, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurve, topX, topY, DrawSettings.PointColor);

            return shape;
        }
    }
}
