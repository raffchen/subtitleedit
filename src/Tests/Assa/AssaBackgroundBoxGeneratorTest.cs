using Nikse.SubtitleEdit.Core.Assa;
using System;
using System.Collections.Generic;

namespace Tests.Assa
{
    [TestClass]
    public class AssaBackgroundBoxGeneratorTest
    {
        [TestMethod]
        public void AllStyles_ProduceClosedAssaDrawings()
        {
            for (var style = 0; style < AssaBackgroundBoxGenerator.StyleCount; style++)
            {
                var drawing = AssaBackgroundBoxGenerator.GenerateBackgroundBox(style, 12, 100, 500, 100, 300);

                Assert.IsTrue(drawing.StartsWith("{\\p1}", StringComparison.Ordinal), "style " + style);
                Assert.IsTrue(drawing.EndsWith("{\\p0}", StringComparison.Ordinal), "style " + style);
                StringAssert.Contains(drawing, "m ", "style " + style);
                Assert.IsFalse(drawing.Contains("NaN"), "style " + style);
                Assert.IsFalse(drawing.Contains("Infinity"), "style " + style);
            }
        }

        [TestMethod]
        public void ShapeStyles_ContainExpectedGeometry()
        {
            Assert.AreEqual("{\\p1}m 100 100 l 500 100 500 300 100 300{\\p0}",
                AssaBackgroundBoxGenerator.GenerateBackgroundBox(0, 0, 100, 500, 100, 300));
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(1, 20, 100, 500, 100, 300), " b ");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(2, 0, 100, 500, 100, 300), " b ");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(5, 0, 100, 500, 100, 300), " b ");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(6, 0, 100, 500, 100, 300), "m 180 100 l 420 100");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(13, 0, 100, 500, 100, 300), "m 166 100");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(14, 0, 100, 500, 100, 300), "m 100 100 l 570 100");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(15, 0, 100, 500, 100, 300), " b ");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(16, 0, 100, 500, 100, 300), "m 118 100");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(17, 0, 100, 500, 100, 300), "m 20 100 l 580 100");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(21, 0, 100, 500, 100, 300), "m 120 120");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(22, 0, 100, 500, 100, 300), "600 200");
            StringAssert.Contains(AssaBackgroundBoxGenerator.GenerateBackgroundBox(23, 0, 100, 500, 100, 300), "m 100 100 l 125 100");
        }

        [TestMethod]
        public void DeterministicStyles_DoNotJitterForSameBox()
        {
            foreach (var style in new[] { 7, 9, 10, 18, 20 })
            {
                var first = AssaBackgroundBoxGenerator.GenerateBackgroundBox(style, 0, 100, 700, 150, 350);
                var second = AssaBackgroundBoxGenerator.GenerateBackgroundBox(style, 0, 100, 700, 150, 350);
                Assert.AreEqual(first, second, "style " + style);
            }
        }

        [TestMethod]
        public void SmallBoxes_DoNotProduceInvalidDrawings()
        {
            for (var style = 0; style < AssaBackgroundBoxGenerator.StyleCount; style++)
            {
                var drawing = AssaBackgroundBoxGenerator.GenerateBackgroundBox(style, 2, 10, 12, 10, 12);
                Assert.IsTrue(drawing.StartsWith("{\\p1}", StringComparison.Ordinal), "style " + style);
                Assert.IsTrue(drawing.EndsWith("{\\p0}", StringComparison.Ordinal), "style " + style);
            }
        }
    }
}
