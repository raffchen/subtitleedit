using Nikse.SubtitleEdit.Core.Assa;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class DrawModelTest
    {
        private static DrawShape MakeShape(params (DrawCoordinateType type, float x, float y)[] points)
        {
            var shape = new DrawShape();
            foreach (var point in points)
            {
                shape.AddPoint(point.type, point.x, point.y, Color.White);
            }
            return shape;
        }

        [TestMethod]
        public void ToAssa_LineBezierAndMixedShapes()
        {
            var line = MakeShape((DrawCoordinateType.Line, 0, 0), (DrawCoordinateType.Line, 100, 0), (DrawCoordinateType.Line, 100, 100));
            Assert.AreEqual("m 0 0 l 100 0 100 100", line.ToAssa());

            var bezier = MakeShape(
                (DrawCoordinateType.BezierCurve, 0, 0),
                (DrawCoordinateType.BezierCurveSupport1, 10, 20),
                (DrawCoordinateType.BezierCurveSupport2, 30, 40),
                (DrawCoordinateType.BezierCurve, 50, 60));
            Assert.AreEqual("m 0 0 b 10 20 30 40 50 60", bezier.ToAssa());

            var mixed = MakeShape(
                (DrawCoordinateType.Line, 0, 0),
                (DrawCoordinateType.Line, 100, 0),
                (DrawCoordinateType.BezierCurveSupport1, 100, 50),
                (DrawCoordinateType.BezierCurveSupport2, 50, 100),
                (DrawCoordinateType.BezierCurve, 0, 100),
                (DrawCoordinateType.Line, 0, 0));
            Assert.AreEqual("m 0 0 l 100 0 b 100 50 50 100 0 100 l 0 0", mixed.ToAssa());
        }

        [TestMethod]
        public void ParseAssa_RoundTripsAndTracksColorsAndLayers()
        {
            var shapes = DrawShape.ParseAssa(@"{\p1\an7}m 0 0 l 100 0 100 100 0 100{\p0}", 3, Color.Red, false);

            Assert.AreEqual(1, shapes.Count);
            var shape = shapes[0];
            Assert.AreEqual(3, shape.Layer);
            Assert.AreEqual(Color.Red.ToArgb(), shape.ForeColor.ToArgb());
            Assert.AreEqual("m 0 0 l 100 0 100 100 0 100", shape.ToAssa());
        }

        [TestMethod]
        public void HitTest_InsideOutlineAndBezierCircle()
        {
            var square = DrawShape.ParseAssa(@"{\p1}m 100 100 l 200 100 200 200 100 200{\p0}", 0, Color.White, false)[0];
            Assert.IsTrue(square.HitTest(150, 150, 2));
            Assert.IsTrue(square.HitTest(201, 150, 2));
            Assert.IsFalse(square.HitTest(250, 150, 2));

            var circle = CircleBezier.MakeCircle(500, 500, 100, 0, Color.White);
            Assert.IsTrue(circle.HitTest(500, 500, 1));
            Assert.IsTrue(circle.HitTest(570, 500, 1));
            Assert.IsFalse(circle.HitTest(590, 590, 1));
        }

        [TestMethod]
        public void FlipHorizontal_MirrorsAndKeepsWinding()
        {
            var shape = DrawShape.ParseAssa(@"{\p1}m 100 100 l 300 100 100 200{\p0}", 0, Color.White, false)[0];

            shape.FlipHorizontal();

            Assert.AreEqual("m 300 200 l 100 100 300 100", shape.ToAssa());
        }

        [TestMethod]
        public void RemovePoint_HandlesBezierControlAndStartPoints()
        {
            var shape = DrawShape.ParseAssa(@"{\p1}m 0 0 l 100 0 b 120 20 120 80 100 100{\p0}", 0, Color.White, false)[0];
            Assert.AreEqual(5, shape.Points.Count);
            Assert.IsTrue(shape.RemovePoint(shape.Points[4]));
            Assert.AreEqual("m 0 0 l 100 0", shape.ToAssa());

            var curve = DrawShape.ParseAssa(@"{\p1}m 0 0 b 20 20 80 20 100 0{\p0}", 0, Color.White, false)[0];
            Assert.IsFalse(curve.RemovePoint(curve.Points[1]));
            Assert.AreEqual(4, curve.Points.Count);

            var first = new DrawShape();
            first.AddPoint(DrawCoordinateType.BezierCurve, 0, 0, Color.Red);
            first.AddPoint(DrawCoordinateType.BezierCurveSupport1, 10, 10, Color.Green);
            first.AddPoint(DrawCoordinateType.BezierCurveSupport2, 20, 10, Color.Green);
            first.AddPoint(DrawCoordinateType.BezierCurve, 30, 0, Color.Red);
            first.AddPoint(DrawCoordinateType.Line, 30, 30, Color.Red);
            Assert.IsTrue(first.RemovePoint(first.Points[0]));
            Assert.AreEqual("m 30 0 l 30 30", first.ToAssa());
        }

        [TestMethod]
        public void ConvertSegmentsAndWholeShape_RoundTrips()
        {
            var shape = DrawShape.ParseAssa(@"{\p1}m 0 0 l 300 0 300 300 0 300{\p0}", 0, Color.White, false)[0];
            Assert.AreEqual(0, shape.ConvertAllCurvesToLines());

            Assert.AreEqual(3, shape.ConvertAllLinesToCurves());
            Assert.AreEqual("m 0 0 b 100 0 200 0 300 0 300 100 300 200 300 300 200 300 100 300 0 300", shape.ToAssa());
            Assert.AreEqual(3, shape.ConvertAllCurvesToLines());
            Assert.AreEqual("m 0 0 l 300 0 300 300 0 300", shape.ToAssa());
        }

        [TestMethod]
        public void OffsetRotateAndTextFrameTransform()
        {
            var shape = MakeShape((DrawCoordinateType.Line, 0, 0), (DrawCoordinateType.Line, 100, 0), (DrawCoordinateType.Line, 100, 100));
            shape.SetTextBounds(10, 20, 50, 60);

            shape.Offset(5, 7);
            Assert.AreEqual("m 5 7 l 105 7 105 107", shape.ToAssa());
            var frame = shape.GetTextFrame();
            Assert.AreEqual(35, frame.CenterX, 0.001);
            Assert.AreEqual(47, frame.CenterY, 0.001);

            shape.Rotate(90, 0, 0);
            Assert.AreEqual("m -7 5 l -7 105 -107 105", shape.ToAssa());
        }

        [TestMethod]
        public void AssaDrawingGeometry_ParsesAndFlattens()
        {
            var geometry = AssaDrawingGeometry.FromDrawing(@"{\p1}m 0 0 l 100 0 100 50 0 50{\p0}");

            Assert.AreEqual(1, geometry.Shapes.Count);
            Assert.AreEqual(0, geometry.Bounds.Left, 0.001);
            Assert.AreEqual(100, geometry.Bounds.Right, 0.001);
            Assert.AreEqual(50, geometry.Bounds.Bottom, 0.001);
            Assert.AreEqual(1, geometry.GetFlattenedFigures().Count);
            Assert.IsTrue(geometry.GetFlattenedFigures()[0].Count >= 4);
        }

        private sealed class FakeMeasurer : IAssaTextMeasurer
        {
            public AssaTextSize Measure(string text, string fontName, bool bold)
            {
                if (text == "Xg")
                {
                    return new AssaTextSize(0, 100);
                }
                return new AssaTextSize(text.Length * 10f, 100);
            }
        }

        [TestMethod]
        public void TextLayout_WrapsAtMeasuringWidth()
        {
            var result = AssaTextLayout.Layout("hello world", "Arial", 100, false, 80, 300, false, new FakeMeasurer());

            CollectionAssert.AreEqual(new[] { "hello", "world" }, result.Lines);
            Assert.AreEqual(100, result.FontSize, 0.001);
            Assert.AreEqual(100, result.EmSize, 0.001);
        }

        [TestMethod]
        public void TextLayout_ShrinksToFitHeight()
        {
            var result = AssaTextLayout.Layout("abcd", "Arial", 100, false, 100, 50, true, new FakeMeasurer());

            CollectionAssert.AreEqual(new[] { "abcd" }, result.Lines);
            Assert.AreEqual(50, result.FontSize, 0.001);
            Assert.AreEqual(50, result.EmSize, 0.001);
        }

        [TestMethod]
        public void TextLayout_KeepsUserLineBreaksAndEmptyLines()
        {
            var result = AssaTextLayout.Layout("a\n\nb", "Arial", 50, true, 1000, 1000, false, new FakeMeasurer());

            CollectionAssert.AreEqual(new[] { "a", string.Empty, "b" }, result.Lines);
        }
    }
}
