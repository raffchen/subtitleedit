using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Logic;
using System.Drawing;

namespace Tests.Assa
{
    [TestClass]
    public class AdvancedEffectPreviewRendererTest
    {
        [TestMethod]
        public void RenderAllEffects_TileSize_DoesNotThrow()
        {
            using (var bitmap = new Bitmap(136, 76))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                foreach (var effect in AdvancedEffectCatalog.CreateAll())
                {
                    graphics.Clear(Color.Black);
                    AdvancedEffectPreviewRenderer.Render(graphics, new RectangleF(0, 0, 136, 76), effect, 1.4, "Subtitle Edit");
                }
            }
        }

        [TestMethod]
        public void GetPosterTime_ReturnsTimeInsideCycle()
        {
            foreach (AdvancedEffectCategory category in System.Enum.GetValues(typeof(AdvancedEffectCategory)))
            {
                Assert.IsTrue(category >= AdvancedEffectCategory.All);
            }

            foreach (var effect in AdvancedEffectCatalog.CreateAll())
            {
                var kind = AdvancedEffectCatalog.GetPreviewKind(effect);
                var poster = AdvancedEffectPreviewRenderer.GetPosterTime(kind);
                Assert.IsTrue(poster > 0);
                Assert.IsTrue(poster < AdvancedEffectPreviewRenderer.CycleSeconds);
            }
        }
    }
}
