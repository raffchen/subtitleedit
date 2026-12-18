using System;
using System.Collections.Generic;
using System.Linq;

namespace Nikse.SubtitleEdit.Core.Assa.Effects
{
    public enum AdvancedEffectCategory
    {
        All,
        Words,
        InOut,
        TextFx,
        Scenes,
        Titles,
    }

    /// <summary>
    /// How the gallery tile and the no-video preview animate an effect.
    /// </summary>
    public enum EffectPreviewKind
    {
        None,
        ScreenFadeIn,
        ScreenFadeOut,
        FadeInOut,
        SlideInLeft,
        SlideInRight,
        BounceIn,
        ZoomIn,
        ZoomOut,
        TvClose,
        Typewriter,
        TypewriterHighlight,
        WordByWord,
        Karaoke,
        WordPop,
        HighlightBox,
        SingleWordPop,
        BoldCaptions,
        SmoothFill,
        BlurInWords,
        RollingCaptions,
        ScrambleReveal,
        WordFlip3D,
        WordSpacing,
        RainbowPulse,
        Wave,
        WaveBlue,
        Glitch,
        NeonBurst,
        AudioPulse,
        Snow,
        Rain,
        Starfield,
        Fireflies,
        Confetti,
        Hearts,
        Matrix,
        OldMovie,
        CinematicTitle,
        LowerThird,
        StarWarsScroll,
        CreditsScroll,
    }

    /// <summary>
    /// UI-agnostic metadata for one advanced effect. NameKey/DescriptionKey correspond to the
    /// v5 language keys; the WinForms layer maps them to v4 localization resources or fallbacks.
    /// </summary>
    public sealed class AdvancedEffectDescriptor
    {
        public Type EffectType { get; }
        public AdvancedEffectCategory Category { get; }
        public EffectPreviewKind PreviewKind { get; }
        public string NameKey { get; }
        public string DescriptionKey { get; }

        public AdvancedEffectDescriptor(Type effectType, AdvancedEffectCategory category, EffectPreviewKind previewKind, string nameKey)
        {
            EffectType = effectType;
            Category = category;
            PreviewKind = previewKind;
            NameKey = nameKey;
            DescriptionKey = nameKey + "Description";
        }

        public IAdvancedEffectDisplay CreateEffect()
        {
            return (IAdvancedEffectDisplay)Activator.CreateInstance(EffectType);
        }
    }

    public static class AdvancedEffectCatalog
    {
        private static readonly AdvancedEffectDescriptor[] Descriptors =
        {
            new AdvancedEffectDescriptor(typeof(AdvancedEffectAudioTextPulse), AdvancedEffectCategory.TextFx, EffectPreviewKind.AudioPulse, nameof(AdvancedEffectAudioTextPulse)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectBlurInWords), AdvancedEffectCategory.Words, EffectPreviewKind.BlurInWords, nameof(AdvancedEffectBlurInWords)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectBoldCaptions), AdvancedEffectCategory.Words, EffectPreviewKind.BoldCaptions, nameof(AdvancedEffectBoldCaptions)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectBounceIn), AdvancedEffectCategory.InOut, EffectPreviewKind.BounceIn, nameof(AdvancedEffectBounceIn)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectCinematicTitle), AdvancedEffectCategory.Titles, EffectPreviewKind.CinematicTitle, nameof(AdvancedEffectCinematicTitle)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectConfetti), AdvancedEffectCategory.Scenes, EffectPreviewKind.Confetti, nameof(AdvancedEffectConfetti)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectEndCreditsScroll), AdvancedEffectCategory.Titles, EffectPreviewKind.CreditsScroll, nameof(AdvancedEffectEndCreditsScroll)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectFadeIn), AdvancedEffectCategory.InOut, EffectPreviewKind.ScreenFadeIn, nameof(AdvancedEffectFadeIn)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectFadeInOut), AdvancedEffectCategory.InOut, EffectPreviewKind.FadeInOut, nameof(AdvancedEffectFadeInOut)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectFadeOut), AdvancedEffectCategory.InOut, EffectPreviewKind.ScreenFadeOut, nameof(AdvancedEffectFadeOut)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectFancyKaraoke), AdvancedEffectCategory.Words, EffectPreviewKind.WordPop, nameof(AdvancedEffectFancyKaraoke)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectFireflies), AdvancedEffectCategory.Scenes, EffectPreviewKind.Fireflies, nameof(AdvancedEffectFireflies)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectGlitch), AdvancedEffectCategory.TextFx, EffectPreviewKind.Glitch, nameof(AdvancedEffectGlitch)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectHearts), AdvancedEffectCategory.Scenes, EffectPreviewKind.Hearts, nameof(AdvancedEffectHearts)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectHighlightBox), AdvancedEffectCategory.Words, EffectPreviewKind.HighlightBox, nameof(AdvancedEffectHighlightBox)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectKaraoke), AdvancedEffectCategory.Words, EffectPreviewKind.Karaoke, nameof(AdvancedEffectKaraoke)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectLowerThird), AdvancedEffectCategory.Titles, EffectPreviewKind.LowerThird, nameof(AdvancedEffectLowerThird)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectMatrix), AdvancedEffectCategory.Scenes, EffectPreviewKind.Matrix, nameof(AdvancedEffectMatrix)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectNeonBurst), AdvancedEffectCategory.TextFx, EffectPreviewKind.NeonBurst, nameof(AdvancedEffectNeonBurst)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectOldMovie), AdvancedEffectCategory.Scenes, EffectPreviewKind.OldMovie, nameof(AdvancedEffectOldMovie)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectRain), AdvancedEffectCategory.Scenes, EffectPreviewKind.Rain, nameof(AdvancedEffectRain)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectRainbowPulse), AdvancedEffectCategory.TextFx, EffectPreviewKind.RainbowPulse, nameof(AdvancedEffectRainbowPulse)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectRollingCaptions), AdvancedEffectCategory.InOut, EffectPreviewKind.RollingCaptions, nameof(AdvancedEffectRollingCaptions)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectScrambleReveal), AdvancedEffectCategory.Words, EffectPreviewKind.ScrambleReveal, nameof(AdvancedEffectScrambleReveal)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectSingleWordPop), AdvancedEffectCategory.Words, EffectPreviewKind.SingleWordPop, nameof(AdvancedEffectSingleWordPop)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectSmoothFill), AdvancedEffectCategory.Words, EffectPreviewKind.SmoothFill, nameof(AdvancedEffectSmoothFill)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectSlideInLeft), AdvancedEffectCategory.InOut, EffectPreviewKind.SlideInLeft, nameof(AdvancedEffectSlideInLeft)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectSlideInRight), AdvancedEffectCategory.InOut, EffectPreviewKind.SlideInRight, nameof(AdvancedEffectSlideInRight)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectSlowZoomIn), AdvancedEffectCategory.InOut, EffectPreviewKind.ZoomIn, nameof(AdvancedEffectSlowZoomIn)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectSlowZoomOut), AdvancedEffectCategory.InOut, EffectPreviewKind.ZoomOut, nameof(AdvancedEffectSlowZoomOut)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectSnow), AdvancedEffectCategory.Scenes, EffectPreviewKind.Snow, nameof(AdvancedEffectSnow)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectStarWarsScroll), AdvancedEffectCategory.Titles, EffectPreviewKind.StarWarsScroll, nameof(AdvancedEffectStarWarsScroll)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectStarfield), AdvancedEffectCategory.Scenes, EffectPreviewKind.Starfield, nameof(AdvancedEffectStarfield)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectTvClose), AdvancedEffectCategory.InOut, EffectPreviewKind.TvClose, nameof(AdvancedEffectTvClose)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectTypewriter), AdvancedEffectCategory.Words, EffectPreviewKind.Typewriter, nameof(AdvancedEffectTypewriter)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectTypewriterWithHighlight), AdvancedEffectCategory.Words, EffectPreviewKind.TypewriterHighlight, nameof(AdvancedEffectTypewriterWithHighlight)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectWave), AdvancedEffectCategory.TextFx, EffectPreviewKind.Wave, nameof(AdvancedEffectWave)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectWaveBlue), AdvancedEffectCategory.TextFx, EffectPreviewKind.WaveBlue, nameof(AdvancedEffectWaveBlue)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectWordByWord), AdvancedEffectCategory.Words, EffectPreviewKind.WordByWord, nameof(AdvancedEffectWordByWord)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectWordFlip3D), AdvancedEffectCategory.Words, EffectPreviewKind.WordFlip3D, nameof(AdvancedEffectWordFlip3D)),
            new AdvancedEffectDescriptor(typeof(AdvancedEffectWordSpacing), AdvancedEffectCategory.Words, EffectPreviewKind.WordSpacing, nameof(AdvancedEffectWordSpacing)),
        };

        public static IReadOnlyList<AdvancedEffectDescriptor> All => Descriptors;

        public static List<IAdvancedEffectDisplay> CreateAll()
        {
            return Descriptors.Select(d => d.CreateEffect()).ToList();
        }

        public static AdvancedEffectDescriptor GetDescriptor(Type effectType)
        {
            return Descriptors.FirstOrDefault(d => d.EffectType == effectType);
        }

        public static AdvancedEffectDescriptor GetDescriptor(IAdvancedEffectDisplay effect)
        {
            return effect == null ? null : GetDescriptor(effect.GetType());
        }

        public static AdvancedEffectCategory GetCategory(IAdvancedEffectDisplay effect)
        {
            var descriptor = GetDescriptor(effect);
            return descriptor == null ? AdvancedEffectCategory.TextFx : descriptor.Category;
        }

        public static EffectPreviewKind GetPreviewKind(IAdvancedEffectDisplay effect)
        {
            var descriptor = GetDescriptor(effect);
            return descriptor == null ? EffectPreviewKind.None : descriptor.PreviewKind;
        }
    }
}
