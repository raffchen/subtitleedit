using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class ParticleAdvancedEffectTest
    {
        private static List<Paragraph> Lines(params Paragraph[] lines) => lines.ToList();
        private static Paragraph Line(string text, double startMs = 0, double durationMs = 2000) => new Paragraph(text, startMs, startMs + durationMs);

        [TestMethod]
        public void OldMovie_VignetteInnerContour_IsReverseWound()
        {
            var result = new AdvancedEffectOldMovie().ApplyEffect(string.Empty, Lines(Line("Hello")), 1280, 720, null);

            var vignette = result.First(l => l.Text.Contains("\\be90"));
            StringAssert.Contains(vignette.Text, "m 180 180 l 180 540");
        }

        [TestMethod]
        public void Wave_InlineLineBreak_IsPreserved()
        {
            var result = new AdvancedEffectWave().ApplyEffect(string.Empty, Lines(Line(@"ab\Ncd")), 1280, 720, null);

            Assert.AreEqual(4, result.Count);
            Assert.IsTrue(result.All(line => line.Text.Contains(@"\N")));
        }

        [TestMethod]
        public void WaveBlue_AnimatesEachVisibleCharacter()
        {
            var result = new AdvancedEffectWaveBlue().ApplyEffect(string.Empty, Lines(Line("ab")), 1280, 720, null);

            Assert.AreEqual(2, result.Count);
            StringAssert.Contains(result[0].Text, @"\1c&HFF8800&", StringComparison.Ordinal);
            StringAssert.Contains(result[0].Text, @"\fscy", StringComparison.Ordinal);
        }

        [TestMethod]
        public void RainbowPulse_PutsEachCharacterOnDistinctLayer()
        {
            var result = new AdvancedEffectRainbowPulse().ApplyEffect(string.Empty, Lines(Line("ab", durationMs: 500)), 1280, 720, null);

            Assert.AreEqual(2, result.Count);
            Assert.AreEqual(0, result[0].Layer);
            Assert.AreEqual(1, result[1].Layer);
            StringAssert.Contains(result[0].Text, @"\t(0,200,\1c");
        }

        [TestMethod]
        public void RainbowPulse_EmptyLinePassesThroughAsClone()
        {
            var lines = Lines(Line(string.Empty));
            var result = new AdvancedEffectRainbowPulse().ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.AreEqual(1, result.Count);
            Assert.AreNotEqual(lines[0].Id, result[0].Id);
        }

        [TestMethod]
        public void Hearts_NearZeroStart_HasNoNegativeTimestamps()
        {
            var result = new AdvancedEffectHearts { HeartCount = 20 }.ApplyEffect(string.Empty, Lines(Line("Hello", startMs: 300, durationMs: 4000)), 1280, 720, null);

            Assert.IsTrue(result.Count > 1);
            Assert.IsTrue(result.All(line => line.StartTime.TotalMilliseconds >= 0));
            Assert.AreEqual("Hello", result.Last().Text);
        }

        [TestMethod]
        public void Confetti_BurstsPiecesAndPassesLineThrough()
        {
            var lines = Lines(Line("Hi"));
            var result = new AdvancedEffectConfetti { PieceCount = 10 }.ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.AreEqual(11, result.Count);
            Assert.AreEqual("Hi", result.Last().Text);
            Assert.AreNotEqual(lines[0].Id, result.Last().Id);
            Assert.IsTrue(result.Take(10).All(piece => piece.Text.StartsWith("{") && piece.StartTime.TotalMilliseconds >= 0));
        }

        [TestMethod]
        public void Glitch_GeneratesFramesAndOverlaysWithinLineTiming()
        {
            var source = Line("Hello", startMs: 1000, durationMs: 2000);
            var result = new AdvancedEffectGlitch().ApplyEffect(string.Empty, Lines(source), 1280, 720, null);

            Assert.IsTrue(result.Count > 10);
            Assert.IsTrue(result.All(line => line.StartTime.TotalMilliseconds >= 1000 && line.EndTime.TotalMilliseconds <= 3000));
            Assert.IsTrue(result.All(line => line.EndTime.TotalMilliseconds > line.StartTime.TotalMilliseconds));
        }

        [TestMethod]
        public void Matrix_GeneratesRainAndSubtitleCharacters()
        {
            var lines = Lines(Line("Hi", startMs: 5000, durationMs: 2000));
            var result = new AdvancedEffectMatrix { ColumnCount = 10 }.ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.IsTrue(result.Count > 5);
            Assert.IsTrue(result.All(line => line.StartTime.TotalMilliseconds >= 0 && line.EndTime.TotalMilliseconds > line.StartTime.TotalMilliseconds));
            Assert.IsTrue(result.Any(line => line.Text.EndsWith("H") && line.Text.Contains("\\pos(")));
        }
    }
}
