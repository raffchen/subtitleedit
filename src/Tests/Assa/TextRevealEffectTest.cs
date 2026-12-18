using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class TextRevealEffectTest
    {
        private static List<Paragraph> Lines(string text = "Hi there", double startMs = 0, double durationMs = 2000)
        {
            return new List<Paragraph> { new Paragraph(text, startMs, startMs + durationMs) };
        }

        [TestMethod]
        public void Typewriter_EmitsOneEventPerCharacterWithSequentialTiming()
        {
            var result = new AdvancedEffectTypewriter().ApplyEffect(string.Empty, Lines("abc", durationMs: 1500), 1280, 720, null);

            Assert.AreEqual(3, result.Count);
            Assert.AreEqual("a", result[0].Text);
            Assert.AreEqual("ab", result[1].Text);
            Assert.AreEqual("abc", result[2].Text);
            Assert.AreEqual(0, result[0].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(500, result[1].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(1500, result[2].EndTime.TotalMilliseconds, 0.001);
        }

        [TestMethod]
        public void Typewriter_EmptyLinePassesThroughAsClone()
        {
            var lines = Lines(string.Empty);
            var result = new AdvancedEffectTypewriter().ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.AreEqual(1, result.Count);
            Assert.AreNotEqual(lines[0].Id, result[0].Id);
        }

        [TestMethod]
        public void TypewriterWithHighlight_ResetsDefaultStyleBeforePreviousText()
        {
            var result = new AdvancedEffectTypewriterWithHighlight().ApplyEffect(string.Empty, Lines("ab", durationMs: 1000), 1280, 720, null);

            Assert.AreEqual(2, result.Count);
            Assert.AreEqual("{\\r}{\\bord3\\blur8\\3c&HFFFFFF&\\1c&HFFFFFF&}a", result[0].Text);
            Assert.AreEqual("{\\r}a{\\bord3\\blur8\\3c&HFFFFFF&\\1c&HFFFFFF&}b", result[1].Text);
        }

        [TestMethod]
        public void WordByWord_RevealsProgressiveWords()
        {
            var result = new AdvancedEffectWordByWord().ApplyEffect(string.Empty, Lines("one two three", durationMs: 3000), 1280, 720, null);

            Assert.AreEqual(3, result.Count);
            Assert.AreEqual("one", result[0].Text);
            Assert.AreEqual("one two", result[1].Text);
            Assert.AreEqual("one two three", result[2].Text);
            Assert.AreEqual(1000, result[1].StartTime.TotalMilliseconds, 0.001);
        }

        [TestMethod]
        public void WordByWord_SingleWordPassesThroughAsClone()
        {
            var lines = Lines("single");
            var result = new AdvancedEffectWordByWord().ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.AreEqual(1, result.Count);
            Assert.AreNotEqual(lines[0].Id, result[0].Id);
        }

        [TestMethod]
        public void Karaoke_HighlightsProgressiveCharacters()
        {
            var result = new AdvancedEffectKaraoke().ApplyEffect(string.Empty, Lines("abc", durationMs: 1500), 1280, 720, null);

            Assert.AreEqual(3, result.Count);
            Assert.AreEqual(@"{\1c&HFFFFFF&}a{\1c&H808080&}bc", result[0].Text);
            Assert.AreEqual(@"{\1c&HFFFFFF&}ab{\1c&H808080&}c", result[1].Text);
            Assert.AreEqual(@"{\1c&HFFFFFF&}abc", result[2].Text);
        }

        [TestMethod]
        public void Karaoke_RightToLeftHighlightsFromEnd()
        {
            var result = new AdvancedEffectKaraoke { RightToLeft = true }.ApplyEffect(string.Empty, Lines("abc", durationMs: 1500), 1280, 720, null);

            Assert.AreEqual(@"{\1c&H808080&}ab{\1c&HFFFFFF&}c", result[0].Text);
            Assert.AreEqual(@"{\1c&H808080&}a{\1c&HFFFFFF&}bc", result[1].Text);
        }

        [TestMethod]
        public void Karaoke_EmptyLinePassesThroughAsClone()
        {
            var lines = Lines(string.Empty);
            var result = new AdvancedEffectKaraoke().ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.AreEqual(1, result.Count);
            Assert.AreNotEqual(lines[0].Id, result[0].Id);
        }
    }
}
