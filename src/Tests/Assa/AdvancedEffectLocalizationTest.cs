using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Logic;

namespace Tests.Assa
{
    [TestClass]
    public class AdvancedEffectLocalizationTest
    {
        [TestMethod]
        public void AllCatalogEffects_HaveLocalizedNameAndDescription()
        {
            foreach (var descriptor in AdvancedEffectCatalog.All)
            {
                var effect = descriptor.CreateEffect();
                var name = AdvancedEffectLocalization.GetName(effect);
                var description = AdvancedEffectLocalization.GetDescription(effect);

                Assert.IsFalse(string.IsNullOrWhiteSpace(name), descriptor.NameKey);
                Assert.AreNotEqual(descriptor.NameKey, name, descriptor.NameKey + " fell back to its key");
                Assert.IsFalse(string.IsNullOrWhiteSpace(description), descriptor.DescriptionKey);
                Assert.AreNotEqual(descriptor.DescriptionKey, description, descriptor.DescriptionKey + " fell back to its key");
            }
        }

        [TestMethod]
        public void AllCategories_HaveLocalizedNames()
        {
            foreach (AdvancedEffectCategory category in System.Enum.GetValues(typeof(AdvancedEffectCategory)))
            {
                var name = AdvancedEffectLocalization.GetCategoryName(category);
                Assert.IsFalse(string.IsNullOrWhiteSpace(name), category.ToString());
            }
        }
    }
}
