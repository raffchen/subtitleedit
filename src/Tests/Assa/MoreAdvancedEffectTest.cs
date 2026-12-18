using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class MoreAdvancedEffectTest
    {
        private static Paragraph Line(string text, double startMs = 0, double durationMs = 2000)
        {
            return new Paragraph(text, startMs, startMs + durationMs);
        }

        private static List<Paragraph> Lines(params Paragraph[] lines) => lines.ToList();

        [TestMethod]
        public void BounceIn_LongLine_NeverStartsAfterLineEnd()
        {
            var text = string.Join(" ", Enumerable.Repeat("word", 25));
            var result = new AdvancedEffectBounceIn().ApplyEffect(string.Empty, Lines(Line(text, durationMs: 1000)), 1280, 720, null);

            Assert.IsTrue(result.Count > 0);
            Assert.IsTrue(result.All(line => line.StartTime.TotalMilliseconds < line.EndTime.TotalMilliseconds));
        }

        [TestMethod]
        public void TvClose_CreatesOverlayBarsAndPassThrough()
        {
            var result = new AdvancedEffectTvClose().ApplyEffect(string.Empty, Lines(Line("Hi", durationMs: 2000)), 1920, 1080, null);

            Assert.AreEqual(4, result.Count);
            Assert.AreEqual(5, result[0].Layer);
            Assert.AreEqual(10, result[1].Layer);
            StringAssert.Contains(result[0].Text, @"\clip(0,0,1920,1080)");
            StringAssert.Contains(result[0].Text, @"\t(0,1000,\clip(0,540,1920,540))");
            StringAssert.Contains(result[1].Text, @"\move(0,-1080,0,-540,0,1000)");
            Assert.AreEqual("Hi", result[3].Text);
        }

        [TestMethod]
        public void NeonBurst_GlowAndCore_GetDistinctLayers()
        {
            var result = new AdvancedEffectNeonBurst().ApplyEffect(string.Empty, Lines(Line("Hello")), 1280, 720, null);

            Assert.AreEqual(2, result.Count);
            Assert.AreNotEqual(result[0].Layer, result[1].Layer);
            StringAssert.Contains(result[0].Text, @"\bord5\blur8");
            StringAssert.Contains(result[1].Text, @"\bord2\blur0.5");
        }

        [TestMethod]
        public void WordFlip3D_TwoWords_ProducesSequentialFlipEvents()
        {
            var result = new AdvancedEffectWordFlip3D().ApplyEffect(string.Empty, Lines(Line("aa bb")), 1280, 720, null);

            Assert.AreEqual(2, result.Count);
            StringAssert.Contains(result[0].Text, @"\frx90");
            StringAssert.Contains(result[1].Text, @"\alpha&H00&\frx0\fscy100}");
            Assert.AreEqual(0, result[0].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(result[0].EndTime.TotalMilliseconds, result[1].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(2000, result[1].EndTime.TotalMilliseconds, 0.001);
        }

        [TestMethod]
        public void WordFlip3D_SourceMove_ContinuesAcrossWords()
        {
            var result = new AdvancedEffectWordFlip3D().ApplyEffect(string.Empty, Lines(Line(@"{\move(0,0,100,100)}a b")), 1280, 720, null);

            Assert.AreEqual(2, result.Count);
            StringAssert.Contains(result[0].Text, @"\move(0,0,50,50,0,1000)");
            StringAssert.Contains(result[1].Text, @"\move(50,50,100,100,0,1000)");
        }

        [TestMethod]
        public void ScrambleReveal_EndsOnOriginalTextWithSequentialEvents()
        {
            var result = new AdvancedEffectScrambleReveal().ApplyEffect(string.Empty, Lines(Line("abc", durationMs: 1500)), 1280, 720, null);

            Assert.AreEqual('a', result[0].Text[0]);
            Assert.AreEqual("abc", result[2].Text);
            Assert.AreEqual(3, result.Count);
            Assert.AreEqual(0, result[0].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(1500, result[2].EndTime.TotalMilliseconds, 0.001);
        }

        [TestMethod]
        public void RollingCaptions_PushesPreviousLineUp_WhenNextFollowsClosely()
        {
            var lines = Lines(
                Line("One", 0, 2000),
                Line("Two", 2500, 1500),
                Line("Three", 10000, 2000));

            var result = new AdvancedEffectRollingCaptions().ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, lines, 1920, 1080, null);

            Assert.AreEqual(4, result.Count);
            var one = result.Where(l => l.Text.EndsWith("One")).OrderBy(l => l.StartTime.TotalMilliseconds).ToList();
            Assert.AreEqual(2, one.Count);
            Assert.AreEqual(2500, one[0].EndTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(2500, one[1].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(4000, one[1].EndTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(1, result.Count(l => l.Text.EndsWith("Three")));
        }

        [TestMethod]
        public void AudioTextPulse_FractionalBorder_IsCultureInvariant()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");
                var result = new AdvancedEffectAudioTextPulse().ApplyEffect(string.Empty, Lines(Line("Hello", durationMs: 100)), 1280, 720, null);

                Assert.IsTrue(result.Count > 0);
                Assert.IsTrue(result.All(line => line.Text.Contains(@"\bord1.5")));
                Assert.IsFalse(result.Any(line => line.Text.Contains("1,5")));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }
    }
}
