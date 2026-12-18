using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace Tests.Assa
{
    [TestClass]
    public class FontEmbedderTest
    {
        private static byte[] MakeBytes(int count, byte seed)
        {
            var bytes = new byte[count];
            for (var i = 0; i < count; i++)
            {
                bytes[i] = (byte)(seed + i);
            }

            return bytes;
        }

        private static string FindSystemFontFile()
        {
            foreach (var folder in AssaFontFiles.GetFontFolders(Configuration.FontsDirectory))
            {
                if (!Directory.Exists(folder))
                {
                    continue;
                }

                var files = Directory.GetFiles(folder, "*.ttf");
                if (files.Length > 0)
                {
                    return files[0];
                }
            }

            return null;
        }

        [TestMethod]
        public void GetEmbeddedFonts_RoundTripsSingleFont()
        {
            var bytes = MakeBytes(300, 7);
            var footer = "[Fonts]\r\nfontname: MyFont_0.ttf\r\n" + UUEncoding.UUEncode(bytes);

            var fonts = AssaFontEmbedder.GetEmbeddedFonts(footer);

            Assert.AreEqual(1, fonts.Count);
            Assert.AreEqual("MyFont_0.ttf", fonts[0].FileName);
            CollectionAssert.AreEqual(bytes, fonts[0].Bytes);
        }

        [TestMethod]
        public void GetEmbeddedFonts_ReadsMultipleFontsAndStopsAtNextSection()
        {
            var bytes1 = MakeBytes(99, 3);
            var bytes2 = MakeBytes(81, 90);
            var footer =
                "[Fonts]\r\n" +
                "fontname: one.ttf\r\n" + UUEncoding.UUEncode(bytes1) + "\r\n" +
                "fontname: two.otf\r\n" + UUEncoding.UUEncode(bytes2) + "\r\n" +
                "[Graphics]\r\n" +
                "filename: not-a-font.png\r\nAAAA\r\n";

            var fonts = AssaFontEmbedder.GetEmbeddedFonts(footer);

            Assert.AreEqual(2, fonts.Count);
            Assert.AreEqual("one.ttf", fonts[0].FileName);
            CollectionAssert.AreEqual(bytes1, fonts[0].Bytes);
            Assert.AreEqual("two.otf", fonts[1].FileName);
            CollectionAssert.AreEqual(bytes2, fonts[1].Bytes);
        }

        [TestMethod]
        public void GetEmbeddedFonts_EmptyOrFontlessFooter_ReturnsNothing()
        {
            Assert.AreEqual(0, AssaFontEmbedder.GetEmbeddedFonts(null).Count);
            Assert.AreEqual(0, AssaFontEmbedder.GetEmbeddedFonts(string.Empty).Count);
            Assert.AreEqual(0, AssaFontEmbedder.GetEmbeddedFonts("[Graphics]\r\nfilename: img.png\r\nAAAA\r\n").Count);
        }

        [TestMethod]
        public void EmptyFooter_CreatesFontsSection()
        {
            var bytes = MakeBytes(300, 7);

            var footer = AssaFontEmbedder.AddFontToFooter(null, "/some/folder/MyFont.ttf", bytes);

            var fonts = AssaFontEmbedder.GetEmbeddedFonts(footer);
            Assert.AreEqual(1, fonts.Count);
            Assert.AreEqual("MyFont.ttf", fonts[0].FileName);
            CollectionAssert.AreEqual(bytes, fonts[0].Bytes);
            StringAssert.Contains(footer, "[Fonts]" + Environment.NewLine);
        }

        [TestMethod]
        public void ExistingFontsSection_AppendsAndKeepsExistingFont()
        {
            var bytes1 = MakeBytes(99, 3);
            var bytes2 = MakeBytes(81, 90);
            var footer = "[Fonts]\r\nfontname: one.ttf\r\n" + UUEncoding.UUEncode(bytes1);

            footer = AssaFontEmbedder.AddFontToFooter(footer, "two.otf", bytes2);

            var fonts = AssaFontEmbedder.GetEmbeddedFonts(footer);
            Assert.AreEqual(2, fonts.Count);
            Assert.AreEqual("one.ttf", fonts[0].FileName);
            Assert.AreEqual("two.otf", fonts[1].FileName);
        }

        [TestMethod]
        public void FontsSectionFollowedByGraphics_InsertsBeforeGraphics()
        {
            var bytes1 = MakeBytes(99, 3);
            var bytes2 = MakeBytes(81, 90);
            var footer =
                "[Fonts]\r\n" +
                "fontname: one.ttf\r\n" + UUEncoding.UUEncode(bytes1) + "\r\n" +
                "\r\n" +
                "[Graphics]\r\n" +
                "filename: img.png\r\nAAAA\r\n";

            footer = AssaFontEmbedder.AddFontToFooter(footer, "two.otf", bytes2);

            var fonts = AssaFontEmbedder.GetEmbeddedFonts(footer);
            Assert.AreEqual(2, fonts.Count);
            Assert.AreEqual("one.ttf", fonts[0].FileName);
            Assert.AreEqual("two.otf", fonts[1].FileName);
            Assert.IsTrue(footer.IndexOf("two.otf", StringComparison.Ordinal) < footer.IndexOf("[Graphics]", StringComparison.Ordinal));
            StringAssert.Contains(footer, "filename: img.png");
        }

        [TestMethod]
        public void GraphicsOnlyFooter_AddsFontsSectionFirst()
        {
            var bytes = MakeBytes(300, 7);
            var footer = "[Graphics]\r\nfilename: img.png\r\nAAAA\r\n";

            footer = AssaFontEmbedder.AddFontToFooter(footer, "MyFont.ttf", bytes);

            var fonts = AssaFontEmbedder.GetEmbeddedFonts(footer);
            Assert.AreEqual(1, fonts.Count);
            Assert.AreEqual("MyFont.ttf", fonts[0].FileName);
            Assert.IsTrue(footer.IndexOf("[Fonts]", StringComparison.Ordinal) < footer.IndexOf("[Graphics]", StringComparison.Ordinal));
            StringAssert.Contains(footer, "filename: img.png");
        }

        [TestMethod]
        public void SameFileName_IsNotAttachedTwice()
        {
            var bytes = MakeBytes(300, 7);
            var footer = AssaFontEmbedder.AddFontToFooter(null, "MyFont.ttf", bytes);

            var unchanged = AssaFontEmbedder.AddFontToFooter(footer, "/other/path/MyFont.ttf", MakeBytes(60, 1));

            Assert.AreEqual(footer, unchanged);
            Assert.AreEqual(1, AssaFontEmbedder.GetEmbeddedFonts(unchanged).Count);
        }

        [TestMethod]
        public void UsedFontNames_ReadsUsedStylesAndInlineOverrides()
        {
            var header =
                "[Script Info]\r\nScriptType: v4.00+\r\n\r\n[V4+ Styles]\r\n" +
                "Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\r\n" +
                "Style: Default,Arial,20,&H00FFFFFF,&H0000FFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,2,1,2,10,10,10,1\r\n" +
                "Style: Sign,Comic Sans MS,20,&H00FFFFFF,&H0000FFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,2,1,2,10,10,10,1\r\n";
            var subtitle = new Subtitle { Header = header };
            subtitle.Paragraphs.Add(new Paragraph("Hello {\\fnVerdana}world{\\fn@Arial}!", 0, 1000) { Extra = "Default" });
            subtitle.Paragraphs.Add(new Paragraph("Unused style font", 1000, 2000) { Extra = "*Sign" });

            var names = AssaFontEmbedder.GetUsedFontNames(subtitle);

            CollectionAssert.AreEqual(new[] { "Verdana", "Arial", "Comic Sans MS" }, names);
        }

        [TestMethod]
        public void UsedTextLines_RemovesTagsSplitsLinesAndKeepsHardSpace()
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("{\\pos(1,2)}Hello{\\i1}\\Nworld\\h!", 0, 1000));
            subtitle.Paragraphs.Add(new Paragraph("Hello", 1000, 2000));
            subtitle.Paragraphs.Add(new Paragraph("{\\p1}m 0 0 l 10 10{\\p0}", 2000, 3000));

            var lines = AssaFontEmbedder.GetUsedTextLines(subtitle);

            CollectionAssert.AreEqual(new[] { "\u00a0", "Hello", "world !" }, lines);
        }

        [TestMethod]
        public void EmbeddedFontRoundTrip_AndNamesFromSystemFont()
        {
            var fontFile = FindSystemFontFile();
            if (fontFile == null)
            {
                return;
            }

            SKTypeface typeface = null;
            string familyName;
            string faceName;
            using (typeface = SKTypeface.FromFile(fontFile))
            {
                if (typeface == null)
                {
                    return;
                }

                familyName = typeface.FamilyName;
                faceName = AssaFontFiles.GetFaceName(typeface);
            }

            var bytes = File.ReadAllBytes(fontFile);
            var footer = "[Fonts]\r\nfontname: embedded_0.ttf\r\n" + UUEncoding.UUEncode(bytes) + "\r\n";

            var embedded = AssaFontEmbedder.GetEmbeddedFonts(footer);
            Assert.AreEqual(1, embedded.Count);
            CollectionAssert.AreEqual(bytes, embedded[0].Bytes.Take(bytes.Length).ToArray());

            var names = AssaFontEmbedder.GetEmbeddedFontNames(footer);
            Assert.IsTrue(names.Contains(familyName), familyName);
            Assert.IsTrue(names.Contains(faceName), faceName);

            var tempFolder = Path.Combine(Path.GetTempPath(), "se-assa-fonts-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempFolder);
                var copied = Path.Combine(tempFolder, Path.GetFileName(fontFile));
                File.Copy(fontFile, copied);
                var collected = AssaFontFiles.GetFontsFolderFonts(tempFolder);
                Assert.IsTrue(collected.Any(f => f.Name.Equals(faceName, StringComparison.OrdinalIgnoreCase) || f.Name.Equals(familyName, StringComparison.OrdinalIgnoreCase)));
                var found = AssaFontFiles.FindFontFiles(new[] { faceName, familyName }, CancellationToken.None, null, new[] { tempFolder });
                Assert.IsTrue(found[faceName].Count > 0 || found[familyName].Count > 0);
            }
            finally
            {
                try
                {
                    Directory.Delete(tempFolder, true);
                }
                catch
                {
                    // ignore cleanup errors
                }
            }
        }
    }
}
