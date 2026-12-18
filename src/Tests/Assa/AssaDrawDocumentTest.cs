using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nikse.SubtitleEdit.Core.Assa;
using System.Drawing;

namespace Tests.Assa
{
    [TestClass]
    public class AssaDrawDocumentTest
    {
        private sealed class FixedMeasurer : IAssaTextMeasurer
        {
            public AssaTextSize Measure(string text, string fontName, bool bold)
            {
                return new AssaTextSize((text ?? string.Empty).Length * 50, 115);
            }
        }

        [TestMethod]
        public void AssaDrawTextLine_FormatAndParse_RoundTrips()
        {
            var shape = AssaDrawDocument.MakeRectangle(10, 20, 500, 200, 0, Color.FromArgb(255, 200, 30, 40));
            shape.Text = "Hello world";
            shape.FontName = "Verdana";
            shape.FontSize = 48;
            shape.FontBold = true;
            shape.TextColor = Color.FromArgb(128, 10, 20, 30);
            shape.OutlineWidth = 3;
            shape.OutlineColor = Color.FromArgb(255, 1, 2, 3);
            shape.SetTextBounds(30, 50, 430, 250, 15);
            shape.IsTextBox = true;

            var line = AssaDrawTextLine.Format(shape, new FixedMeasurer());
            Assert.IsTrue(AssaDrawTextLine.IsTextLine(line));

            AssaDrawTextLine.Parsed parsed;
            Assert.IsTrue(AssaDrawTextLine.TryParse(line, out parsed));
            Assert.AreEqual("Hello world", parsed.Text);
            Assert.AreEqual("Verdana", parsed.FontName);
            Assert.AreEqual(48, parsed.FontSize);
            Assert.AreEqual(true, parsed.Bold);
            Assert.AreEqual(true, parsed.ShrinkToFit);
            Assert.AreEqual(15, parsed.Angle, 0.01f);
            Assert.AreEqual(3, parsed.OutlineWidth, 0.01f);
            Assert.AreEqual(Color.FromArgb(255, 1, 2, 3), parsed.OutlineColor);
            Assert.AreEqual(128, parsed.Color.Value.A);
            Assert.AreEqual(30, parsed.Box.Left, 0.01f);
            Assert.AreEqual(50, parsed.Box.Top, 0.01f);
            Assert.AreEqual(430, parsed.Box.Right, 0.01f);
            Assert.AreEqual(250, parsed.Box.Bottom, 0.01f);
        }

        [TestMethod]
        public void GenerateAssaCode_ContainsEraseAndOutline()
        {
            var doc = new AssaDrawDocument();
            var shape = AssaDrawDocument.MakeRectangle(0, 0, 100, 50, 0, Color.Red);
            shape.OutlineWidth = 2;
            shape.OutlineColor = Color.Black;
            doc.Shapes.Add(shape);
            var eraser = AssaDrawDocument.MakeRectangle(10, 10, 20, 20, 0, Color.Blue);
            eraser.IsEraser = true;
            doc.Shapes.Add(eraser);

            var code = doc.GenerateAssaCode();
            StringAssert.Contains(code, "{\\iclip(");
            StringAssert.Contains(code, "\\bord2\\3c&H000000&");
            StringAssert.Contains(code, "\\p1}");
            StringAssert.Contains(code, "{\\p0}");
        }

        [TestMethod]
        public void GenerateSubtitleAndLoad_RoundTripsShapesGroupsAndText()
        {
            var doc = new AssaDrawDocument { CanvasWidth = 1280, CanvasHeight = 720 };
            var rect = AssaDrawDocument.MakeRectangle(100, 150, 300, 160, 2, Color.FromArgb(255, 20, 120, 220));
            rect.GroupId = 7;
            doc.Shapes.Add(rect);
            var bubbleText = AssaDrawDocument.MakeRectangle(120, 170, 260, 120, 2, Color.FromArgb(255, 20, 120, 220));
            bubbleText.Text = "Hi there";
            bubbleText.TextColor = Color.White;
            bubbleText.FontBold = true;
            bubbleText.GroupId = 7;
            bubbleText.SetTextBounds(140, 190, 360, 270);
            doc.Shapes.Add(bubbleText);

            var fileText = doc.GenerateAssaDrawText(new FixedMeasurer());
            StringAssert.Contains(fileText, "PlayResX: 1280");
            StringAssert.Contains(fileText, "AssaDraw1478DC");

            var loaded = new AssaDrawDocument();
            loaded.LoadFromText(fileText, "sample.assadraw", new FixedMeasurer());
            Assert.AreEqual(1280, loaded.CanvasWidth);
            Assert.AreEqual(720, loaded.CanvasHeight);
            Assert.AreEqual(2, loaded.Shapes.Count);
            Assert.AreEqual(2, loaded.Shapes[0].Layer);
            Assert.AreEqual(7, loaded.Shapes[0].GroupId);
            Assert.AreEqual(Color.FromArgb(255, 20, 120, 220), loaded.Shapes[0].ForeColor);
            Assert.AreEqual("Hi there", loaded.Shapes[1].Text);
            Assert.AreEqual(true, loaded.Shapes[1].FontBold);
            Assert.AreEqual(Color.White.ToArgb(), loaded.Shapes[1].TextColor.ToArgb());
            Assert.AreEqual(7, loaded.Shapes[1].GroupId);
        }

        [TestMethod]
        public void GenerateSubtitle_HiddenShapesAsComments_RoundTripHidden()
        {
            var doc = new AssaDrawDocument();
            var visible = AssaDrawDocument.MakeRectangle(0, 0, 50, 50, 0, Color.Green);
            doc.Shapes.Add(visible);
            var hidden = AssaDrawDocument.MakeRectangle(100, 100, 50, 50, 0, Color.Green);
            hidden.Hidden = true;
            doc.Shapes.Add(hidden);

            var text = doc.GenerateAssaDrawText(new FixedMeasurer());
            StringAssert.Contains(text, "Comment:");
            var loaded = new AssaDrawDocument();
            loaded.LoadFromText(text, "hidden.assadraw", new FixedMeasurer());
            Assert.AreEqual(2, loaded.Shapes.Count);
            Assert.AreEqual(false, loaded.Shapes[0].Hidden);
            Assert.AreEqual(true, loaded.Shapes[1].Hidden);
        }

        [TestMethod]
        public void GenerateSubtitle_AnimatedLayer_RoundTripsAnimation()
        {
            var doc = new AssaDrawDocument { CanvasWidth = 1920, CanvasHeight = 1080, LineDurationMs = 3000 };
            var shape = AssaDrawDocument.MakeRectangle(200, 200, 100, 100, 1, Color.Yellow);
            var animation = new DrawAnimation { In = DrawAnimationEffect.Fade, Out = DrawAnimationEffect.Fade, InMs = 500, OutMs = 500 };
            shape.Animation = animation;
            doc.Shapes.Add(shape);

            var text = doc.GenerateAssaDrawText(new FixedMeasurer());
            StringAssert.Contains(text, "assadraw-anim");
            var loaded = new AssaDrawDocument();
            loaded.LoadFromText(text, "anim.assadraw", new FixedMeasurer());
            Assert.AreEqual(1, loaded.Shapes.Count);
            Assert.IsNotNull(loaded.Shapes[0].Animation);
            Assert.AreEqual(DrawAnimationEffect.Fade, loaded.Shapes[0].Animation.In);
            Assert.AreEqual(DrawAnimationEffect.Fade, loaded.Shapes[0].Animation.Out);
        }

        [TestMethod]
        public void ImportSvgText_AddsShapesWithGroupId()
        {
            var doc = new AssaDrawDocument { CanvasWidth = 1000, CanvasHeight = 1000 };
            var svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'><path d='M10 10 L40 10 L40 40 L10 40 Z' fill='#ff0000'/><path d='M60 60 L90 60 L90 90 L60 90 Z' fill='#ff0000'/></svg>";
            Assert.IsTrue(doc.ImportSvgText(svg));
            Assert.IsTrue(doc.Shapes.Count > 0);
            Assert.AreEqual(1, doc.Shapes[0].GroupId);
            Assert.AreEqual(Color.Red.ToArgb(), doc.Shapes[0].ForeColor.ToArgb());
        }
    }
}
