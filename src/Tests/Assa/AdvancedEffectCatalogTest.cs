using Nikse.SubtitleEdit.Core.Assa.Effects;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class AdvancedEffectCatalogTest
    {
        [TestMethod]
        public void Catalog_CoversEveryEffect_WithUniqueKeysAndMetadata()
        {
            Assert.AreEqual(41, AdvancedEffectCatalog.All.Count);
            Assert.AreEqual(41, AdvancedEffectCatalog.All.Select(d => d.EffectType).Distinct().Count());
            Assert.AreEqual(41, AdvancedEffectCatalog.All.Select(d => d.NameKey).Distinct().Count());
            Assert.AreEqual(41, AdvancedEffectCatalog.All.Select(d => d.PreviewKind).Distinct().Count());
            Assert.IsTrue(AdvancedEffectCatalog.All.All(d => !string.IsNullOrEmpty(d.NameKey) && d.DescriptionKey == d.NameKey + "Description"));
        }

        [TestMethod]
        public void Factory_CreatesEveryCatalogEffect()
        {
            var effects = AdvancedEffectCatalog.CreateAll();

            Assert.AreEqual(AdvancedEffectCatalog.All.Count, effects.Count);
            Assert.IsTrue(effects.All(e => e != null));
            Assert.IsTrue(effects.All(e => AdvancedEffectCatalog.GetDescriptor(e) != null));
            Assert.AreEqual(1, effects.Count(e => e.UsesAudio));
            Assert.IsTrue(effects.Single(e => e.UsesAudio) is AdvancedEffectAudioTextPulse);
        }

        [TestMethod]
        public void Catalog_MapsKnownCategoriesAndPreviewKinds()
        {
            Assert.AreEqual(AdvancedEffectCategory.Words, AdvancedEffectCatalog.GetCategory(new AdvancedEffectKaraoke()));
            Assert.AreEqual(AdvancedEffectCategory.InOut, AdvancedEffectCatalog.GetCategory(new AdvancedEffectSlideInLeft()));
            Assert.AreEqual(AdvancedEffectCategory.Titles, AdvancedEffectCatalog.GetCategory(new AdvancedEffectLowerThird()));
            Assert.AreEqual(AdvancedEffectCategory.Scenes, AdvancedEffectCatalog.GetCategory(new AdvancedEffectMatrix()));
            Assert.AreEqual(AdvancedEffectCategory.TextFx, AdvancedEffectCatalog.GetCategory(new AdvancedEffectGlitch()));

            Assert.AreEqual(EffectPreviewKind.AudioPulse, AdvancedEffectCatalog.GetPreviewKind(new AdvancedEffectAudioTextPulse()));
            Assert.AreEqual(EffectPreviewKind.CreditsScroll, AdvancedEffectCatalog.GetPreviewKind(new AdvancedEffectEndCreditsScroll()));
            Assert.AreEqual(EffectPreviewKind.WordFlip3D, AdvancedEffectCatalog.GetPreviewKind(new AdvancedEffectWordFlip3D()));
        }
    }
}
