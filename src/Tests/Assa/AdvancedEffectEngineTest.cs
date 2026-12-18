using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System.Collections.Generic;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class AdvancedEffectEngineTest
    {
        private static Subtitle MakeSubtitle(params string[] texts)
        {
            var subtitle = new Subtitle();
            for (var i = 0; i < texts.Length; i++)
            {
                subtitle.Paragraphs.Add(new Paragraph(texts[i], i * 2000, i * 2000 + 1500));
            }

            return subtitle;
        }

        [TestMethod]
        public void Apply_All_TransformsEveryLineAndLeavesInputUntouched()
        {
            var subtitle = MakeSubtitle("one two", "three four");
            var originalTexts = subtitle.Paragraphs.Select(p => p.Text).ToList();
            var result = AdvancedEffectEngine.Apply(
                subtitle,
                new AdvancedEffectWordByWord(),
                new int[0],
                new AdvancedEffectApplySettings { ApplyMode = AdvancedEffectApplyMode.All, Width = 1280, Height = 720 });

            Assert.AreEqual(4, result.Paragraphs.Count);
            CollectionAssert.AreEqual(new[] { "one", "one two", "three", "three four" }, result.Paragraphs.Select(p => p.Text).ToList());
            CollectionAssert.AreEqual(originalTexts, subtitle.Paragraphs.Select(p => p.Text).ToList());
        }

        [TestMethod]
        public void Apply_SelectedLines_OnlyChangesSelectedIndices()
        {
            var subtitle = MakeSubtitle("one", "two", "three");
            var result = AdvancedEffectEngine.Apply(
                subtitle,
                new AdvancedEffectTypewriter(),
                new[] { 1 },
                new AdvancedEffectApplySettings { ApplyMode = AdvancedEffectApplyMode.SelectedLines });

            Assert.AreEqual(5, result.Paragraphs.Count);
            Assert.AreEqual("one", result.Paragraphs[0].Text);
            Assert.AreEqual("three", result.Paragraphs[4].Text);
            CollectionAssert.AreEqual(new[] { "t", "tw", "two" }, result.Paragraphs.Skip(1).Take(3).Select(p => p.Text).ToList());
            Assert.AreNotEqual(subtitle.Paragraphs[1].Id, result.Paragraphs[1].Id);
        }

        [TestMethod]
        public void Apply_SelectedLinesAndForward_StartsAtFirstSelectedLine()
        {
            var subtitle = MakeSubtitle("one", "two", "three");
            var result = AdvancedEffectEngine.Apply(
                subtitle,
                new AdvancedEffectFadeIn(),
                new[] { 2, 1 },
                new AdvancedEffectApplySettings { ApplyMode = AdvancedEffectApplyMode.SelectedLinesAndForward, Width = 1280, Height = 720 });

            // line 0 unaffected; lines 1 and 2 each produce a fade overlay + text event
            Assert.AreEqual(5, result.Paragraphs.Count);
            Assert.AreEqual("one", result.Paragraphs[0].Text);
            Assert.AreEqual(2, result.Paragraphs.Count(p => p.Text.Contains("\\p1")));
        }

        [TestMethod]
        public void Apply_SelectedLinesAndForward_EmptySelectionAffectsAll()
        {
            var subtitle = MakeSubtitle("one", "two");
            var result = AdvancedEffectEngine.Apply(
                subtitle,
                new AdvancedEffectFadeIn(),
                new int[0],
                new AdvancedEffectApplySettings { ApplyMode = AdvancedEffectApplyMode.SelectedLinesAndForward, Width = 1280, Height = 720 });

            Assert.AreEqual(4, result.Paragraphs.Count);
            Assert.AreEqual(2, result.Paragraphs.Count(p => p.Text.Contains("\\p1")));
        }

        [TestMethod]
        public void Apply_DefaultHeader_UsesAssaDefaultAndUpdatesHeaderForStyleEffect()
        {
            var subtitle = MakeSubtitle("Hi there everyone");
            subtitle.Header = string.Empty;
            var result = AdvancedEffectEngine.Apply(
                subtitle,
                new AdvancedEffectHighlightBox(),
                new[] { 0 },
                new AdvancedEffectApplySettings { ApplyMode = AdvancedEffectApplyMode.SelectedLines, Width = 1920, Height = 1080 });

            Assert.IsFalse(string.IsNullOrEmpty(result.Header));
            var style = AdvancedSubStationAlpha.GetSsaStyle(AdvancedEffectHighlightBox.GetBoxStyleName("Default"), result.Header);
            Assert.IsTrue(style.LoadedFromHeader);
            Assert.AreEqual(6, result.Paragraphs.Count);
        }

        [TestMethod]
        public void Apply_PreservesFooterAndStableOrder()
        {
            var subtitle = MakeSubtitle("second", "first");
            subtitle.Paragraphs[0].StartTime = new TimeCode(5000);
            subtitle.Paragraphs[0].EndTime = new TimeCode(6000);
            subtitle.Paragraphs[1].StartTime = new TimeCode(1000);
            subtitle.Paragraphs[1].EndTime = new TimeCode(2000);
            subtitle.Footer = "footer";
            var result = AdvancedEffectEngine.Apply(
                subtitle,
                new AdvancedEffectNeonBurst(),
                new[] { 0 },
                new AdvancedEffectApplySettings { ApplyMode = AdvancedEffectApplyMode.SelectedLines, Width = 1280, Height = 720 });

            Assert.AreEqual("footer", result.Footer);
            Assert.AreEqual(1000, result.Paragraphs[0].StartTime.TotalMilliseconds, 0.001);
            Assert.IsTrue(result.Paragraphs.All(p => p.StartTime.TotalMilliseconds <= result.Paragraphs[result.Paragraphs.Count - 1].StartTime.TotalMilliseconds));
        }

        [TestMethod]
        public void Apply_IgnoresOutOfRangeSelectionIndices()
        {
            var subtitle = MakeSubtitle("one", "two");
            var result = AdvancedEffectEngine.Apply(
                subtitle,
                new AdvancedEffectFadeIn(),
                new[] { -1, 99 },
                new AdvancedEffectApplySettings { ApplyMode = AdvancedEffectApplyMode.SelectedLines, Width = 1280, Height = 720 });

            Assert.AreEqual(2, result.Paragraphs.Count);
            Assert.IsTrue(result.Paragraphs.Any(p => p.Text == "one"));
            Assert.IsTrue(result.Paragraphs.Any(p => p.Text == "two"));
        }

        [TestMethod]
        public void ConfigureEffects_RightToLeftText_UpdatesKaraokeEffects()
        {
            var subtitle = MakeSubtitle("صد سال تنهایی");
            var effects = AdvancedEffectCatalog.CreateAll();
            AdvancedEffectEngine.ConfigureEffects(effects, subtitle);

            Assert.IsTrue(effects.OfType<AdvancedEffectKaraoke>().Single().RightToLeft);
            Assert.IsTrue(effects.OfType<AdvancedEffectFancyKaraoke>().Single().RightToLeft);
            Assert.IsTrue(effects.OfType<AdvancedEffectSmoothFill>().Single().RightToLeft);
        }

        [TestMethod]
        public void ConfigureEffects_AutoSequencesFancyKaraokeOnlyWithoutPreMarkedActiveWords()
        {
            var plain = MakeSubtitle("hello world");
            var plainEffects = AdvancedEffectCatalog.CreateAll();
            AdvancedEffectEngine.ConfigureEffects(plainEffects, plain);
            Assert.IsTrue(plainEffects.OfType<AdvancedEffectFancyKaraoke>().Single().AutoDetectActiveWord);

            var marked = MakeSubtitle(@"{\u1}hello{\u0} world");
            var markedEffects = AdvancedEffectCatalog.CreateAll();
            AdvancedEffectEngine.ConfigureEffects(markedEffects, marked);
            Assert.IsFalse(markedEffects.OfType<AdvancedEffectFancyKaraoke>().Single().AutoDetectActiveWord);
        }

        [TestMethod]
        public void GetAvailableEffects_HidesAudioEffectsWithoutWaveform()
        {
            var effects = AdvancedEffectCatalog.CreateAll();
            var withAudio = AdvancedEffectEngine.GetAvailableEffects(effects, new WavePeakData(100, new List<WavePeak> { new WavePeak() }));
            var withoutAudio = AdvancedEffectEngine.GetAvailableEffects(effects, null);

            Assert.IsTrue(withAudio.Any(e => e.UsesAudio));
            Assert.IsFalse(withoutAudio.Any(e => e.UsesAudio));
            Assert.AreEqual(effects.Count - 1, withoutAudio.Count);
        }
    }
}
