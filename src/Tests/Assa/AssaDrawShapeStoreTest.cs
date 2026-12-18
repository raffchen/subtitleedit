using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nikse.SubtitleEdit.Core.Assa;
using System.Drawing;
using System.IO;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class AssaDrawShapeStoreTest
    {
        [TestMethod]
        public void SaveLoadCreateAndRemove_UserShape()
        {
            var file = Path.Combine(Path.GetTempPath(), "assadraw_shapes_" + System.Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                var rect = AssaDrawDocument.MakeRectangle(100, 100, 200, 100, 0, Color.FromArgb(255, 200, 40, 20));
                var eraser = AssaDrawDocument.MakeRectangle(150, 120, 40, 30, 0, Color.Blue);
                eraser.IsEraser = true;
                var secondColor = AssaDrawDocument.MakeRectangle(320, 100, 100, 100, 1, Color.FromArgb(255, 20, 80, 200));

                var saved = ShapeLibrary.Save("My badge", new[] { rect, eraser, secondColor }, file);
                Assert.AreEqual("My badge", saved.Name);
                Assert.AreEqual(3, saved.Parts.Count);
                Assert.IsFalse(saved.Parts[0].IsEraser);
                Assert.IsTrue(saved.Parts[1].IsEraser);
                Assert.IsFalse(saved.Parts[2].IsEraser);

                var items = ShapeLibrary.GetUserShapes(file);
                Assert.AreEqual(1, items.Count);
                Assert.AreEqual("My badge", items[0].Name);
                Assert.AreEqual("DrawCategoryMyShapes", items[0].Category);
                Assert.IsNotNull(items[0].UserShape);
                Assert.IsTrue(items[0].HasOwnColors);

                var placed = items[0].CreateShapes(10, 20, 400, 200, Color.Green, 3);
                Assert.AreEqual(3, placed.Count);
                Assert.AreEqual(3, placed[0].Layer);
                Assert.IsFalse(placed[0].IsEraser);
                Assert.IsTrue(placed[1].IsEraser);
                Assert.AreEqual(3, placed[1].Layer);
                Assert.AreEqual(Color.FromArgb(255, 200, 40, 20).ToArgb(), placed[0].ForeColor.ToArgb());
                Assert.AreEqual(4, placed[2].Layer);
                Assert.AreEqual(Color.FromArgb(255, 20, 80, 200).ToArgb(), placed[2].ForeColor.ToArgb());

                Assert.IsTrue(ShapeLibrary.Remove(items[0].UserShape, file));
                Assert.AreEqual(0, ShapeLibrary.GetUserShapes(file).Count);
            }
            finally
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }

        [TestMethod]
        public void ParseColor_RoundTripsArgb()
        {
            var color = Color.FromArgb(128, 10, 20, 30);
            var text = AssaDrawShapeStore.FormatColor(color);
            Assert.AreEqual(color.ToArgb(), AssaDrawShapeStore.ParseColor(text).ToArgb());
            Assert.AreEqual(Color.White.ToArgb(), AssaDrawShapeStore.ParseColor("bad").ToArgb());
        }
    }
}
