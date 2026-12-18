using Nikse.SubtitleEdit.Core.Assa;
using System;
using System.Globalization;

namespace Tests.Assa
{
    [TestClass]
    public class DrawAnimationTest
    {
        [TestMethod]
        public void Flip_TurnsHalfWayEachCycle_ThenPauses()
        {
            var animation = new DrawAnimation { Loop = DrawLoopEffect.Flip, LoopMs = 1000 };
            var bounds = (100f, 100f, 200f, 200f);

            Assert.AreEqual("\\t(0,350,0.5,\\frz-180)\\t(1000,1350,0.5,\\frz-360)",
                animation.GetEffectTags(2000, 0, bounds, 1920, 1080));
            Assert.AreEqual(180, animation.GetState(700, 2000, bounds, 1920, 1080).Rotation, 0.01);
            Assert.AreEqual(360, animation.GetState(1500, 2000, bounds, 1920, 1080).Rotation, 0.01);
        }

        [TestMethod]
        public void Blink_IsOffInTheSecondHalfOfEachCycle()
        {
            var animation = new DrawAnimation { Loop = DrawLoopEffect.Blink, LoopMs = 1000 };
            var bounds = (100f, 100f, 200f, 200f);

            Assert.AreEqual(1, animation.GetState(250, 3000, bounds, 1920, 1080).Scale);
            Assert.AreEqual(0, animation.GetState(750, 3000, bounds, 1920, 1080).Scale);
            Assert.AreEqual(1, animation.GetState(1250, 3000, bounds, 1920, 1080).Scale);
        }

        [TestMethod]
        public void State_MatchesTheTags_AtTheEdges()
        {
            var animation = new DrawAnimation { In = DrawAnimationEffect.Zoom, Out = DrawAnimationEffect.Spin };
            var bounds = (100f, 100f, 200f, 200f);

            Assert.AreEqual(0, animation.GetState(0, 2000, bounds, 1920, 1080).Scale);
            Assert.AreEqual(DrawAnimationState.Rest, animation.GetState(1000, 2000, bounds, 1920, 1080));
            var end = animation.GetState(2000, 2000, bounds, 1920, 1080);
            Assert.AreEqual(0, end.Scale);
            Assert.AreEqual(360, end.Rotation, 0.01);

            var durations = animation.GetDurations(300);
            Assert.AreEqual(150, durations.InMs);
            Assert.AreEqual(150, durations.OutMs);
        }

        [TestMethod]
        public void SpinLoop_IsOneTransformPerCycle_AndOutContinuesFromIt()
        {
            var animation = new DrawAnimation
            {
                In = DrawAnimationEffect.Fade,
                Out = DrawAnimationEffect.Spin,
                Loop = DrawLoopEffect.Spin,
                LoopMs = 1000,
            };
            var bounds = (100f, 100f, 200f, 200f);

            var tags = animation.GetEffectTags(3000, 0, bounds, 1920, 1080);

            StringAssert.Contains(tags, "\\t(400,1500,\\frz-360)\\t(1500,2600,\\frz-720)\\t(2600,3000,2,\\frz-1080\\fscx0\\fscy0)");
        }

        [TestMethod]
        public void Marker_RoundTripsAnimationAndAnchor()
        {
            var animation = new DrawAnimation
            {
                In = DrawAnimationEffect.Pop,
                InMs = 350,
                Out = DrawAnimationEffect.Fade,
                OutMs = 500,
                Loop = DrawLoopEffect.Swing,
                LoopMs = 900,
            };

            var marker = animation.FormatMarker(250, 150);

            Assert.AreEqual("{assadraw-anim c=250,150 in=Pop,350 out=Fade,500 loop=Swing,900}", marker);
            Assert.IsTrue(DrawAnimation.TryParseMarker(marker, out var parsed, out var anchorX, out var anchorY));
            Assert.AreEqual(animation, parsed);
            Assert.AreEqual(250f, anchorX);
            Assert.AreEqual(150f, anchorY);
        }

        [TestMethod]
        public void Marker_WithoutLoop_OmitsLoopPart()
        {
            var animation = new DrawAnimation { In = DrawAnimationEffect.Zoom, OutMs = 250 };
            var marker = animation.FormatMarker(12.5f, 7.25f);

            Assert.AreEqual("{assadraw-anim c=12.5,7.25 in=Zoom,400 out=None,250}", marker);
            Assert.IsTrue(DrawAnimation.TryParseMarker(marker, out var parsed, out _, out _));
            Assert.AreEqual(animation, parsed);
            Assert.AreEqual(DrawLoopEffect.None, parsed.Loop);
        }

        [TestMethod]
        public void RemoveFromLine_StripsDrawingAndTextAnimationBlocks()
        {
            var drawing = "{\\an7\\pos(250,150)\\fad(0,500)\\fscx0\\fscy0\\t(0,280,0.5,\\fscx110\\fscy110)\\t(280,400,\\fscx100\\fscy100)}{assadraw-anim c=250,150 in=Pop,400 out=Fade,500}{\\p1}m 0 0 l 10 0 10 10{\\p0}";
            var text = "{\\an7\\pos(350,150)\\fad(0,400)}{assadraw-anim c=250,150 in=Pop,400 out=Fade,500}{\\frz-30}Hi";

            Assert.IsTrue(DrawAnimation.IsAnchoredDrawingLine(drawing));
            Assert.AreEqual("{\\p1}m 0 0 l 10 0 10 10{\\p0}", DrawAnimation.RemoveFromLine(drawing));
            Assert.AreEqual("{\\frz-30}Hi", DrawAnimation.RemoveFromLine(text));
        }

        [TestMethod]
        public void SlideOut_UsesMoveAtEndOfLine()
        {
            var animation = new DrawAnimation { Out = DrawAnimationEffect.Right, OutMs = 600 };
            var bounds = (600f, 600f, 700f, 700f);

            Assert.AreEqual("\\move(650,650,1974,650,2400,3000)",
                animation.GetPositionTag(650, 650, 3000, bounds, 1920, 1080));
        }

        [TestMethod]
        public void MapAroundOrigin_UndoesLibassRotation()
        {
            // A text line with its own \frz -30 in a group spinning around (250,150) must be
            // positioned where the turn brings its center back to (350,150).
            var (x, y) = DrawAnimation.MapAroundOrigin(350, 150, 250, 150, -30);

            // Apply the same clockwise-on-screen turn libass uses for the own \frz.
            var radians = -30 * Math.PI / 180;
            var vx = x - 250;
            var vy = y - 150;
            Assert.AreEqual(350, 250 + vx * Math.Cos(radians) + vy * Math.Sin(radians), 0.0001);
            Assert.AreEqual(150, 150 - vx * Math.Sin(radians) + vy * Math.Cos(radians), 0.0001);
        }

        [TestMethod]
        public void GetSlideOffset_LeavesFrameOnSlideSide()
        {
            var bounds = (600f, 600f, 700f, 700f);

            Assert.AreEqual((-704f, 0f), DrawAnimation.GetSlideOffset(DrawAnimationEffect.Left, bounds, 1920, 1080));
            Assert.AreEqual((1324f, 0f), DrawAnimation.GetSlideOffset(DrawAnimationEffect.Right, bounds, 1920, 1080));
            Assert.AreEqual((0f, -704f), DrawAnimation.GetSlideOffset(DrawAnimationEffect.Top, bounds, 1920, 1080));
            Assert.AreEqual((0f, 484f), DrawAnimation.GetSlideOffset(DrawAnimationEffect.Bottom, bounds, 1920, 1080));
        }

        [TestMethod]
        public void EffectTags_AreCultureInvariant()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");
                var animation = new DrawAnimation { In = DrawAnimationEffect.Zoom, InMs = 400 };
                var bounds = (100f, 100f, 200f, 200f);

                var tags = animation.GetEffectTags(2000, 0, bounds, 1920, 1080);

                Assert.AreEqual("\\fscx0\\fscy0\\t(0,400,0.5,\\fscx100\\fscy100)", tags);
                StringAssert.DoesNotMatch(tags, new System.Text.RegularExpressions.Regex("0,5"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }
    }
}
