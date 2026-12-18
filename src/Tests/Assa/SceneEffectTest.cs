using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using System.Collections.Generic;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class SceneEffectTest
    {
        private static List<Paragraph> Lines(params Paragraph[] lines) => lines.ToList();
        private static Paragraph Line(string text, double startMs = 0, double durationMs = 2000) => new Paragraph(text, startMs, startMs + durationMs);

        [TestMethod]
        public void EndCreditsScroll_RollsEachLineUpwardWithOffset()
        {
            var result = new AdvancedEffectEndCreditsScroll().ApplyEffect(string.Empty, Lines(Line("One\\NTwo")), 1000, 500, null);

            Assert.AreEqual(2, result.Count);
            StringAssert.Contains(result[0].Text, "\\move(500,520,500,-150,0,12000)}One");
            StringAssert.Contains(result[1].Text, "\\move(500,580,500,-90,0,12000)}Two");
            Assert.AreEqual(0, result[0].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(12000, result[0].EndTime.TotalMilliseconds, 0.001);
        }

        [TestMethod]
        public void StarWarsScroll_UsesPerspectiveAndYellowTags()
        {
            var result = new AdvancedEffectStarWarsScroll().ApplyEffect(string.Empty, Lines(Line("A long time ago", startMs: 1000, durationMs: 1000)), 1000, 500, null);

            Assert.AreEqual(1, result.Count);
            StringAssert.Contains(result[0].Text, @"\an5\b1\bord2\blur0.6\1c&H00D7FF&");
            StringAssert.Contains(result[0].Text, @"\t(0,25000,\fscx35\fscy20)");
            Assert.AreEqual(0, result[0].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(27000, result[0].EndTime.TotalMilliseconds, 0.001);
        }

        [TestMethod]
        public void Starfield_GeneratesConfiguredStarsAndPassThrough()
        {
            var lines = Lines(Line("Hi"));
            var result = new AdvancedEffectStarfield { StarCount = 5 }.ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.AreEqual(6, result.Count);
            Assert.IsTrue(result.Take(5).All(s => s.Text.Contains("\\p1") && s.Text.Contains("\\move(")));
            Assert.AreEqual("Hi", result[5].Text);
            Assert.AreNotEqual(lines[0].Id, result[5].Id);
        }

        [TestMethod]
        public void Rain_LongSpan_IsCappedAndTerminates()
        {
            var lines = Lines(Line("a", 0, 2000), Line("b", 3598000, 2000));
            var result = new AdvancedEffectRain().ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.IsTrue(result.Count <= AssaEffectUtil.MaxGeneratedEvents + lines.Count);
            Assert.AreEqual("b", result.Last().Text);
        }

        [TestMethod]
        public void Snow_GeneratesFlakesAndPassThrough()
        {
            var lines = Lines(Line("Hi", durationMs: 30000));
            var result = new AdvancedEffectSnow { FlakeCount = 5 }.ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.IsTrue(result.Count > 6);
            Assert.IsTrue(result.Take(result.Count - 1).All(s => s.Text.EndsWith("•")));
            Assert.AreEqual("Hi", result.Last().Text);
            Assert.AreNotEqual(lines[0].Id, result.Last().Id);
        }

        [TestMethod]
        public void Fireflies_GeneratesGlowingDotsAndPassThrough()
        {
            var lines = Lines(Line("Hi", durationMs: 30000));
            var result = new AdvancedEffectFireflies { FireflyCount = 5 }.ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.IsTrue(result.Count > 6);
            Assert.IsTrue(result.Take(result.Count - 1).All(s => s.Text.Contains("\\3c&H00FFFF&") && s.Text.EndsWith("•")));
            Assert.AreEqual("Hi", result.Last().Text);
            Assert.AreNotEqual(lines[0].Id, result.Last().Id);
        }
    }
}
