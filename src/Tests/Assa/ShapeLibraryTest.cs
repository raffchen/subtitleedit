using Nikse.SubtitleEdit.Core.Assa;
using System.Drawing;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class ShapeLibraryTest
    {
        [TestMethod]
        public void ShapeLibrary_BuiltInsAreClosedAndHaveExpectedCategories()
        {
            Assert.IsTrue(ShapeLibrary.BuiltIn.Count >= 25);
            foreach (var item in ShapeLibrary.BuiltIn)
            {
                Assert.IsTrue(item.Template.Count > 0, item.Name);
                Assert.IsTrue(item.Template.All(s => s.Points.Count >= 3), item.Name);
                var bounds = item.Bounds;
                Assert.IsTrue(bounds.Right - bounds.Left > 100 && bounds.Bottom - bounds.Top > 100, item.Name);
            }

            Assert.AreEqual(2, ShapeLibrary.BuiltIn.First(i => i.Name == "DrawShapeRing").Template.Count);
            Assert.AreEqual(4, ShapeLibrary.BuiltIn.First(i => i.Name == "DrawShapeSmiley").Template.Count);
            Assert.AreEqual(4, ShapeLibrary.BuiltIn.First(i => i.Name == "DrawShapeSadSmiley").Template.Count);
            Assert.IsTrue(ShapeLibrary.BuiltIn.Count(i => i.Category == "DrawCategorySpeechBubbles") >= 6);
            Assert.IsTrue(ShapeLibrary.BuiltIn.Any(i => i.Animation != null && i.AnimatedColor.HasValue));
        }

        [TestMethod]
        public void ShapeLibrary_CreateShapesFillsRectangleOnNewLayerAndSetsTextArea()
        {
            var item = ShapeLibrary.BuiltIn.First(i => i.Name == "DrawShapeSpeechBubble");

            var shapes = item.CreateShapes(100, 200, 400, 300, Color.Orange, 1);

            var inserted = shapes.Single();
            var bounds = inserted.GetBounds();
            Assert.AreEqual(100, bounds.Left, 1);
            Assert.AreEqual(200, bounds.Top, 1);
            Assert.AreEqual(500, bounds.Right, 1);
            Assert.AreEqual(500, bounds.Bottom, 1);
            Assert.AreEqual(1, inserted.Layer);
            Assert.AreEqual(Color.Orange.ToArgb(), inserted.ForeColor.ToArgb());
            Assert.IsTrue(inserted.TextFrame.HasValue);
        }

        [TestMethod]
        public void ShapeLibrary_ClipArtKeepsOwnColorsAndAnimation()
        {
            var redHeart = ShapeLibrary.BuiltIn.First(i => i.Name == "DrawClipArtRedHeart");
            var shapes = redHeart.CreateShapes(0, 0, 100, 100, Color.Blue, 2);

            Assert.IsTrue(shapes.Count > 0);
            Assert.IsTrue(redHeart.HasOwnColors);
            Assert.IsTrue(shapes.Any(s => s.ForeColor.ToArgb() == Color.FromArgb(0xE5, 0x39, 0x35).ToArgb()));

            var spinner = ShapeLibrary.BuiltIn.First(i => i.Name == "DrawClipArtLoadingSpinner");
            Assert.AreEqual(DrawLoopEffect.Spin, spinner.Animation.Loop);
        }
    }
}
