using Nikse.SubtitleEdit.Core.Assa;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Tests.Assa
{
    [TestClass]
    public class ProgressBarStylesTest
    {
        private readonly struct Bounds
        {
            public double Left { get; }
            public double Right { get; }
            public double Top { get; }
            public double Bottom { get; }
            public double Width => Right - Left;

            public Bounds(double left, double right, double top, double bottom)
            {
                Left = left;
                Right = right;
                Top = top;
                Bottom = bottom;
            }
        }

        [TestMethod]
        public void EveryStyle_FitsTheBarBox_AndSpansTheWidth()
        {
            Assert.AreEqual(18, ProgressBarStyles.StyleCount);
            for (var style = 0; style < ProgressBarStyles.StyleCount; style++)
            {
                var drawing = ProgressBarStyles.Drawing(style, 1920, 40);
                Assert.IsFalse(string.IsNullOrWhiteSpace(drawing), "style " + style);

                var bounds = GetDrawingBounds(drawing);
                Assert.IsTrue(bounds.Left >= -0.5 && bounds.Right <= 1920.5 && bounds.Top >= -0.5 && bounds.Bottom <= 40.5,
                    "style " + style + ": " + bounds.Left + "," + bounds.Top + " - " + bounds.Right + "," + bounds.Bottom);
                Assert.IsTrue(bounds.Width > 1800, "style " + style + " width " + bounds.Width);
            }
        }

        [TestMethod]
        public void Drawing_ClampsTinyDimensions()
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(ProgressBarStyles.Drawing(0, 0, 0)));
            Assert.IsTrue(GetDrawingBounds(ProgressBarStyles.Drawing(0, 0, 0)).Width >= 10);
        }

        [TestMethod]
        public void GetEndCapInset_MatchesShapeEnds()
        {
            CollectionAssert.AreEqual(new[] { (0.0, 0.0), (40.0, 40.0), (40.0 / 3.0, 40.0 / 3.0), (0.0, 20.0), (24.0, 24.0) },
                new[]
                {
                    ProgressBarStyles.GetEndCapInset(ProgressBarStyles.Square, 40),
                    ProgressBarStyles.GetEndCapInset(ProgressBarStyles.Rounded, 40),
                    ProgressBarStyles.GetEndCapInset(2, 40),
                    ProgressBarStyles.GetEndCapInset(3, 40),
                    ProgressBarStyles.GetEndCapInset(4, 40),
                });
            CollectionAssert.AreEqual(new[] { (40.0, 40.0), (40.0, 40.0), (20.0, 20.0) },
                new[]
                {
                    ProgressBarStyles.GetEndCapInset(6, 40),
                    ProgressBarStyles.GetEndCapInset(7, 40),
                    ProgressBarStyles.GetEndCapInset(8, 40),
                });
            Assert.AreEqual((20.0, 20.0), ProgressBarStyles.GetEndCapInset(9, 40));
        }

        private static Bounds GetDrawingBounds(string drawing)
        {
            var tokens = new List<string>();
            foreach (Match match in Regex.Matches(drawing, @"[mlb]|-?\d+(?:\.\d+)?"))
            {
                tokens.Add(match.Value);
            }

            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            double curX = 0, curY = 0;
            string command = null;
            var i = 0;
            while (i < tokens.Count)
            {
                if (tokens[i].Length == 1 && char.IsLetter(tokens[i][0]))
                {
                    command = tokens[i];
                }
                else if (command == "m" || command == "l")
                {
                    var x = Parse(tokens[i]);
                    var y = Parse(tokens[i + 1]);
                    i += 2;
                    Include(x, y, ref curX, ref curY, ref minX, ref minY, ref maxX, ref maxY);
                    continue;
                }
                else if (command == "b")
                {
                    var startX = curX;
                    var startY = curY;
                    var x1 = Parse(tokens[i]);
                    var y1 = Parse(tokens[i + 1]);
                    var x2 = Parse(tokens[i + 2]);
                    var y2 = Parse(tokens[i + 3]);
                    var x3 = Parse(tokens[i + 4]);
                    var y3 = Parse(tokens[i + 5]);
                    i += 6;
                    for (var step = 0; step <= 32; step++)
                    {
                        var t = step / 32.0;
                        var u = 1 - t;
                        var x = u * u * u * startX + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3;
                        var y = u * u * u * startY + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3;
                        Include(x, y, ref curX, ref curY, ref minX, ref minY, ref maxX, ref maxY);
                    }
                    curX = x3;
                    curY = y3;
                    Include(x3, y3, ref curX, ref curY, ref minX, ref minY, ref maxX, ref maxY);
                    continue;
                }

                i++;
            }

            Assert.IsTrue(maxX > double.MinValue, "drawing had no coordinates: " + drawing);
            return new Bounds(minX, maxX, minY, maxY);
        }

        private static void Include(double x, double y, ref double curX, ref double curY, ref double minX, ref double minY, ref double maxX, ref double maxY)
        {
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
            curX = x;
            curY = y;
        }

        private static double Parse(string value) => double.Parse(value, CultureInfo.InvariantCulture);
    }
}
