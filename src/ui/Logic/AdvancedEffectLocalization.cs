using Nikse.SubtitleEdit.Core.Assa.Effects;
using System;
using System.Reflection;

namespace Nikse.SubtitleEdit.Logic
{
    /// <summary>
    /// Maps v5-derived advanced effect descriptor keys to the v4 WinForms language model.
    /// </summary>
    public static class AdvancedEffectLocalization
    {
        public static string GetName(IAdvancedEffectDisplay effect)
        {
            var descriptor = AdvancedEffectCatalog.GetDescriptor(effect);
            if (descriptor == null)
            {
                return effect == null ? string.Empty : effect.GetType().Name;
            }

            return GetString(descriptor.NameKey, descriptor.NameKey);
        }

        public static string GetDescription(IAdvancedEffectDisplay effect)
        {
            var descriptor = AdvancedEffectCatalog.GetDescriptor(effect);
            if (descriptor == null)
            {
                return string.Empty;
            }

            return GetString(descriptor.DescriptionKey, string.Empty);
        }

        public static string GetCategoryName(AdvancedEffectCategory category)
        {
            var language = LanguageSettings.Current.AssaAdvancedEffect;
            switch (category)
            {
                case AdvancedEffectCategory.Words:
                    return language.CategoryWords;
                case AdvancedEffectCategory.InOut:
                    return language.CategoryInOut;
                case AdvancedEffectCategory.TextFx:
                    return language.CategoryTextFx;
                case AdvancedEffectCategory.Scenes:
                    return language.CategoryScenes;
                case AdvancedEffectCategory.Titles:
                    return language.CategoryTitles;
                default:
                    return language.CategoryAll;
            }
        }

        private static string GetString(string propertyName, string fallback)
        {
            var language = LanguageSettings.Current.AssaAdvancedEffect;
            if (language == null || string.IsNullOrEmpty(propertyName))
            {
                return fallback;
            }

            var property = typeof(LanguageStructure.AssaAdvancedEffect).GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
            if (property == null)
            {
                return fallback;
            }

            var value = property.GetValue(language, null) as string;
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
    }
}
