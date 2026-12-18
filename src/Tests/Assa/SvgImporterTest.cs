using Nikse.SubtitleEdit.Core.Assa;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class SvgImporterTest
    {
        private static List<DrawShape> Import(string body, string viewBox = "0 0 1920 1080", int firstLayer = 0)
            => SvgImporter.Import($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{viewBox}\">{body}</svg>", 1920, 1080, firstLayer).Shapes;

        private static float SignedArea(DrawShape shape)
        {
            var polygon = shape.Flatten();
            var area = 0f;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                area += polygon[j].X * polygon[i].Y - polygon[i].X * polygon[j].Y;
            }
            return area / 2f;
        }

        [TestMethod]
        public void Svg_RectAndFullFrameViewBox()
        {
            var shape = Import("<rect x=\"10\" y=\"20\" width=\"100\" height=\"50\" fill=\"#ff0000\"/>").Single();

            Assert.AreEqual("m 10 20 l 110 20 110 70 10 70", shape.ToAssa());
            Assert.AreEqual(Color.Red.ToArgb(), shape.ForeColor.ToArgb());
            Assert.AreEqual(0, shape.Layer);
        }

        [TestMethod]
        public void Svg_OtherAspectRatioFittedAndCentered()
        {
            var shape = Import("<rect width=\"100\" height=\"100\"/>", "0 0 100 100").Single();
            var bounds = shape.GetBounds();

            Assert.AreEqual(690, bounds.Left, 1);
            Assert.AreEqual(270, bounds.Top, 1);
            Assert.AreEqual(1230, bounds.Right, 1);
            Assert.AreEqual(810, bounds.Bottom, 1);
        }

        [TestMethod]
        public void Svg_ArcPathBecomesBezierAndEvenOddHoleReversesWinding()
        {
            var arc = Import("<path d=\"M 100 200 A 100 100 0 1 1 300 200 A 100 100 0 1 1 100 200 Z\"/>").Single();
            StringAssert.Contains(arc.ToAssa(), " b ");
            Assert.IsTrue(arc.HitTest(200, 200, 0));
            Assert.IsFalse(arc.HitTest(110, 110, 0));

            var holes = Import("<path fill-rule=\"evenodd\" d=\"M0 0 H100 V100 H0 Z M25 25 H75 V75 H25 Z\"/>");
            Assert.AreEqual(2, holes.Count);
            Assert.IsTrue(SignedArea(holes[0]) * SignedArea(holes[1]) < 0);
        }

        [TestMethod]
        public void Svg_GroupTransformsAndColorsAndLayers()
        {
            var transformed = Import("<g transform=\"translate(100 50)\"><rect transform=\"scale(2)\" width=\"10\" height=\"10\"/></g>").Single();
            Assert.AreEqual("m 100 50 l 120 50 120 70 100 70", transformed.ToAssa());

            var shapes = Import(
                "<style>.a{fill:#0f0}</style>" +
                "<rect class=\"a\" width=\"10\" height=\"10\"/>" +
                "<rect x=\"20\" class=\"a\" width=\"10\" height=\"10\"/>" +
                "<rect x=\"40\" style=\"fill:rgb(0, 0, 255)\" width=\"10\" height=\"10\"/>" +
                "<rect x=\"60\" fill=\"none\" width=\"10\" height=\"10\"/>", firstLayer: 3);

            Assert.AreEqual(3, shapes.Count);
            Assert.AreEqual(Color.FromArgb(0, 255, 0).ToArgb(), shapes[0].ForeColor.ToArgb());
            Assert.AreEqual(3, shapes[0].Layer);
            Assert.AreEqual(3, shapes[1].Layer);
            Assert.AreEqual(Color.Blue.ToArgb(), shapes[2].ForeColor.ToArgb());
            Assert.AreEqual(4, shapes[2].Layer);
        }

        [TestMethod]
        public void Svg_GradientOpacityAndHexAlpha()
        {
            var shape = Import(
                "<defs><linearGradient id=\"g\"><stop offset=\"0\" stop-color=\"#ff8000\"/><stop offset=\"1\" stop-color=\"#000\"/></linearGradient></defs>" +
                "<rect width=\"10\" height=\"10\" fill=\"url(#g)\" opacity=\"0.5\"/>").Single();
            Assert.AreEqual(Color.FromArgb(128, 255, 128, 0).ToArgb(), shape.ForeColor.ToArgb());

            var alphaShapes = Import("<rect width=\"10\" height=\"10\" fill=\"#ff000080\"/><rect x=\"20\" width=\"10\" height=\"10\" fill=\"#00ff0040\"/><rect x=\"40\" width=\"10\" height=\"10\" fill=\"#f008\"/>");
            Assert.AreEqual(Color.FromArgb(128, 255, 0, 0).ToArgb(), alphaShapes[0].ForeColor.ToArgb());
            Assert.AreEqual(Color.FromArgb(64, 0, 255, 0).ToArgb(), alphaShapes[1].ForeColor.ToArgb());
            Assert.AreEqual(Color.FromArgb(136, 255, 0, 0).ToArgb(), alphaShapes[2].ForeColor.ToArgb());
        }

        [TestMethod]
        public void Svg_DefsHiddenAndUseAndGreySpelling()
        {
            var shapes = Import(
                "<defs><rect id=\"r\" width=\"10\" height=\"10\" fill=\"red\"/></defs>" +
                "<rect width=\"10\" height=\"10\" style=\"display:none\"/>" +
                "<use href=\"#r\" x=\"100\" y=\"200\"/>");
            var shape = shapes.Single();
            Assert.AreEqual("m 100 200 l 110 200 110 210 100 210", shape.ToAssa());

            var grey = Import("<rect width=\"10\" height=\"10\" fill=\"darkgrey\"/>").Single();
            Assert.AreEqual(Color.FromArgb(169, 169, 169).ToArgb(), grey.ForeColor.ToArgb());
        }

        [TestMethod]
        public void Svg_StrokeBecomesFilledOutline()
        {
            var shape = Import("<line x1=\"0\" y1=\"100\" x2=\"200\" y2=\"100\" stroke=\"white\" stroke-width=\"20\"/>").Single();
            Assert.AreEqual(Color.White.ToArgb(), shape.ForeColor.ToArgb());
            var bounds = shape.GetBounds();
            Assert.AreEqual(0, bounds.Left, 1);
            Assert.AreEqual(90, bounds.Top, 1);
            Assert.AreEqual(200, bounds.Right, 1);
            Assert.AreEqual(110, bounds.Bottom, 1);
        }
    }
}
