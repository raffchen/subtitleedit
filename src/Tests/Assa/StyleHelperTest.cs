using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class StyleHelperTest
    {
        private const string Se4Template = """
<?xml version="1.0"?>
<Settings>
  <AssaStorageCategories>
    <Category>
      <Name>Default</Name>
      <CategoryIsDefault>True</CategoryIsDefault>
      <Style>
        <Name>Default</Name>
        <FontName>Tahoma</FontName>
        <FontSize>20,5</FontSize>
        <PrimaryColor>White</PrimaryColor>
        <SecondaryColor>#FFFF00</SecondaryColor>
        <OutlineColor>#102030</OutlineColor>
        <BackgroundColor>Black</BackgroundColor>
        <ShadowWidth>1,5</ShadowWidth>
        <OutlineWidth>3</OutlineWidth>
        <Alignment>8</Alignment>
        <MarginLeft>11</MarginLeft>
        <MarginRight>12</MarginRight>
        <MarginVertical>13</MarginVertical>
        <BorderStyle>3</BorderStyle>
      </Style>
    </Category>
    <Category>
      <Name>Anime</Name>
      <CategoryIsDefault>False</CategoryIsDefault>
      <Style>
        <Name>Default</Name>
        <FontName>Arial</FontName>
        <FontSize>30</FontSize>
        <PrimaryColor>#FF0000</PrimaryColor>
      </Style>
      <Style>
        <Name>Signs</Name>
        <FontName>Verdana</FontName>
        <FontSize>24</FontSize>
      </Style>
    </Category>
  </AssaStorageCategories>
</Settings>
""";

        private readonly List<string> _tempFiles = new List<string>();

        [TestCleanup]
        public void Cleanup()
        {
            foreach (var fileName in _tempFiles)
            {
                try { File.Delete(fileName); } catch { }
            }
        }

        private string WriteTempFile(string extension, string content)
        {
            var fileName = Path.Combine(Path.GetTempPath(), "se-style-test-" + Guid.NewGuid().ToString("N") + extension);
            File.WriteAllText(fileName, content);
            _tempFiles.Add(fileName);
            return fileName;
        }

        [TestMethod]
        public void LoadSe4CategoriesTemplate_ReadsCategoriesStylesAndColors()
        {
            var fileName = WriteTempFile(".template", Se4Template);

            Assert.IsTrue(StyleFileImportHelper.IsSe4CategoriesTemplate(fileName));
            var categories = StyleFileImportHelper.LoadSe4CategoriesTemplate(fileName);

            CollectionAssert.AreEqual(new[] { "Default", "Anime" }, categories.Select(c => c.Name).ToArray());
            Assert.IsTrue(categories[0].IsDefault);
            Assert.IsFalse(categories[1].IsDefault);

            var style = categories[0].Styles.Single();
            Assert.AreEqual("Default", style.Name);
            Assert.AreEqual("Tahoma", style.FontName);
            Assert.AreEqual(20.5m, style.FontSize);
            Assert.AreEqual(Color.FromArgb(255, 255, 255).ToArgb(), style.Primary.ToArgb());
            Assert.AreEqual(Color.FromArgb(255, 255, 0).ToArgb(), style.Secondary.ToArgb());
            Assert.AreEqual(Color.FromArgb(0x10, 0x20, 0x30).ToArgb(), style.Outline.ToArgb());
            Assert.AreEqual(Color.Black.ToArgb(), style.Background.ToArgb());
            Assert.AreEqual(1.5m, style.ShadowWidth);
            Assert.AreEqual(3m, style.OutlineWidth);
            Assert.AreEqual("8", style.Alignment);
            Assert.AreEqual(11, style.MarginLeft);
            Assert.AreEqual(12, style.MarginRight);
            Assert.AreEqual(13, style.MarginVertical);
            Assert.AreEqual("3", style.BorderStyle);

            CollectionAssert.AreEqual(new[] { "Default", "Signs" }, categories[1].Styles.Select(p => p.Name).ToArray());
            Assert.AreEqual(Color.FromArgb(255, 0, 0).ToArgb(), categories[1].Styles[0].Primary.ToArgb());
            Assert.AreEqual("2", categories[1].Styles[1].Alignment);
        }

        [TestMethod]
        public void LoadSe4CategoriesTemplate_InvalidFile_ReturnsEmpty()
        {
            var fileName = WriteTempFile(".template", "not xml");
            Assert.AreEqual(0, StyleFileImportHelper.LoadSe4CategoriesTemplate(fileName).Count);
        }

        private static List<SsaStyle> MakeStyles()
        {
            return new List<SsaStyle>
            {
                new SsaStyle { Name = "Default", FontName = "Arial", FontSize = 20 },
                new SsaStyle { Name = "Narrator", FontName = "Verdana", FontSize = 24, Italic = true },
            };
        }

        private static string ExportAssStyles(List<SsaStyle> styles)
        {
            var subtitle = new Subtitle
            {
                Header = AdvancedSubStationAlpha.GetHeaderAndStylesFromAdvancedSubStationAlpha(AdvancedSubStationAlpha.DefaultHeader, styles)
            };
            return subtitle.ToText(new AdvancedSubStationAlpha());
        }

        [TestMethod]
        public void LoadStyles_ImportsExportedAssSsaAndStyleOnlyFiles()
        {
            var assFile = WriteTempFile(".ass", ExportAssStyles(MakeStyles()));
            var styles = StyleFileImportHelper.LoadStyles(assFile, new AdvancedSubStationAlpha());
            CollectionAssert.AreEqual(new[] { "Default", "Narrator" }, styles.Select(p => p.Name).ToArray());
            Assert.AreEqual("Verdana", styles[1].FontName);
            Assert.AreEqual(24m, styles[1].FontSize);
            Assert.IsTrue(styles[1].Italic);

            var styFile = WriteTempFile(".sty",
                "Style: FromSty,Tahoma,30,&H00FFFFFF,&H0000FFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,1,1,2,10,10,10,1" + Environment.NewLine);
            var styStyles = StyleFileImportHelper.LoadStyles(styFile, new AdvancedSubStationAlpha());
            Assert.AreEqual("FromSty", styStyles.Single().Name);

            var missing = Path.Combine(Path.GetTempPath(), "se-style-test-missing.ass");
            Assert.AreEqual(0, StyleFileImportHelper.LoadStyles(missing, new AdvancedSubStationAlpha()).Count);
        }

        [TestMethod]
        public void LoadStylesForSsa_ImportsAssSsaAndStyFiles()
        {
            var assFile = WriteTempFile(".ass", ExportAssStyles(MakeStyles()));
            var styFile = WriteTempFile(".sty",
                "Style: FromSty,Tahoma,30,&H00FFFFFF,&H0000FFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,1,1,2,10,10,10,1" + Environment.NewLine);

            Assert.AreEqual(2, StyleFileImportHelper.LoadStylesForSsa(assFile).Count);
            Assert.AreEqual("FromSty", StyleFileImportHelper.LoadStylesForSsa(styFile).Single().Name);
        }

        private static AssaStorageCategory MakeCategory(string name, bool isDefault, params string[] styleNames)
        {
            return new AssaStorageCategory
            {
                Name = name,
                IsDefault = isDefault,
                Styles = styleNames.Select(n => new SsaStyle { Name = n, FontName = "Segoe UI", FontSize = 90 }).ToList(),
            };
        }

        [TestMethod]
        public void StyleStorage_AppliesWholeDefaultCategoryAndRepointsParagraphs()
        {
            var original = Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories;
            try
            {
                Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories = new List<AssaStorageCategory>
                {
                    MakeCategory("Movie", true, "Speech", "Sign"),
                    MakeCategory("TV", false, "Unrelated"),
                };
                var subtitle = new Subtitle();
                subtitle.Paragraphs.Add(new Paragraph("Hello", 0, 1000));

                Assert.IsTrue(AssaStyleStorageHelper.ApplyDefaultStorageStyleForFormatConversion(subtitle, new AdvancedSubStationAlpha()));

                CollectionAssert.AreEqual(new[] { "Speech", "Sign" }, AdvancedSubStationAlpha.GetStylesFromHeader(subtitle.Header));
                Assert.IsTrue(subtitle.Header.Contains("Segoe UI"));
                Assert.IsTrue(subtitle.Paragraphs.All(p => p.Extra == "Speech"));
            }
            finally
            {
                Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories = original;
            }
        }

        [TestMethod]
        public void StyleStorage_SkipsNonAssTargetsAndExistingHeaders()
        {
            var original = Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories;
            try
            {
                Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories = new List<AssaStorageCategory>
                {
                    MakeCategory("Default", true, "Default"),
                };

                var subtitle = new Subtitle();
                Assert.IsFalse(AssaStyleStorageHelper.ApplyDefaultStorageStyleForFormatConversion(subtitle, new SubRip()));
                Assert.IsTrue(string.IsNullOrEmpty(subtitle.Header));

                subtitle.Header = AdvancedSubStationAlpha.DefaultHeader;
                var existing = subtitle.Header;
                Assert.IsFalse(AssaStyleStorageHelper.ApplyDefaultStorageStyleForFormatConversion(subtitle, new AdvancedSubStationAlpha()));
                Assert.AreEqual(existing, subtitle.Header);
            }
            finally
            {
                Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories = original;
            }
        }

        [TestMethod]
        public void StyleStorage_NewParagraphPrefersNeighborThenDefaultThenDefaultNamed()
        {
            var original = Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories;
            try
            {
                Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories = new List<AssaStorageCategory>
                {
                    MakeCategory("Default", true, "Speech"),
                };
                var styles = new[] { "Top", "Speech", "Default" }.Select(n => new SsaStyle { Name = n }).ToList();
                var subtitle = new Subtitle
                {
                    Header = AdvancedSubStationAlpha.GetHeaderAndStylesFromAdvancedSubStationAlpha(AdvancedSubStationAlpha.DefaultHeader, styles)
                };

                Assert.AreEqual("Default", AssaStyleStorageHelper.GetStyleNameForNewParagraph(subtitle, new AdvancedSubStationAlpha(), "default"));
                Assert.AreEqual("Speech", AssaStyleStorageHelper.GetStyleNameForNewParagraph(subtitle, new AdvancedSubStationAlpha(), "missing"));
                CollectionAssert.AreEqual(new[] { "Speech" }, AssaStyleStorageHelper.GetDefaultStorageStyles(new AdvancedSubStationAlpha()).Select(s => s.Name).ToArray());
            }
            finally
            {
                Configuration.Settings.SubtitleSettings.AssaStyleStorageCategories = original;
            }
        }
    }
}
