using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms.Assa;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Tests.Assa
{
    [TestClass]
    public class AdvancedEffectFormTest
    {
        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                yield return control;
                foreach (var descendant in Descendants(control))
                {
                    yield return descendant;
                }
            }
        }

        [TestMethod]
        public void Form_ConstructsFiltersChangesSettingsAndApplies()
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var subtitle = new Subtitle { Header = AdvancedSubStationAlpha.DefaultHeader };
                    subtitle.Paragraphs.Add(new Paragraph("one two", 0, 2000));
                    subtitle.Paragraphs.Add(new Paragraph("three four", 2000, 4000));
                    subtitle.Paragraphs.Add(new Paragraph("five six", 4000, 6000));

                    using (var form = new AssaApplyAdvancedEffect(subtitle, new[] { 1 }, null, null, null))
                    {
                        var panel = (FlowLayoutPanel)form.Controls.Find("panelEffects", true)[0];
                        var search = (TextBox)form.Controls.Find("textBoxSearch", true)[0];
                        var category = (ComboBox)form.Controls.Find("comboBoxCategory", true)[0];
                        var nameLabel = (Label)form.Controls.Find("labelEffectName", true)[0];
                        var settingsPanel = (Panel)form.Controls.Find("panelSettings", true)[0];
                        var selectedRadio = (RadioButton)form.Controls.Find("radioButtonSelectedLines", true)[0];
                        var allRadio = (RadioButton)form.Controls.Find("radioButtonAllLines", true)[0];

                        Assert.AreEqual(40, panel.Controls.Count);
                        Assert.IsTrue(category.Items.Count >= 6);
                        Assert.IsTrue(panel.Controls.Cast<Control>().All(c => c is AdvancedEffectTile));

                        search.Text = "Snow";
                        Assert.IsTrue(panel.Controls.Count >= 1);
                        var snowTile = panel.Controls.Cast<AdvancedEffectTile>().First(t => t.Effect is AdvancedEffectSnow);
                        snowTile.Activate();
                        StringAssert.Contains(nameLabel.Text.ToLowerInvariant(), "snow");
                        Assert.IsTrue(Descendants(settingsPanel).Any(c => c is NumericUpDown));
                        var numeric = Descendants(settingsPanel).OfType<NumericUpDown>().First();
                        numeric.Value = 321;

                        var currentField = typeof(AssaApplyAdvancedEffect).GetField("_currentEffect", BindingFlags.Instance | BindingFlags.NonPublic);
                        var snow = (AdvancedEffectSnow)currentField.GetValue(form);
                        Assert.AreEqual(321, snow.FlakeCount);

                        // Switching away and back must keep the per-effect settings instance.
                        search.Text = "Typewriter";
                        Assert.IsTrue(panel.Controls.Count >= 1);
                        search.Text = "Snow";
                        snowTile = panel.Controls.Cast<AdvancedEffectTile>().First(t => t.Effect is AdvancedEffectSnow);
                        snowTile.Activate();
                        var snowNumeric = Descendants(settingsPanel).OfType<NumericUpDown>().First();
                        Assert.AreEqual(321m, snowNumeric.Value);
                        Assert.AreEqual(321, ((AdvancedEffectSnow)currentField.GetValue(form)).FlakeCount);

                        search.Text = "Typewriter";
                        var typewriterTile = panel.Controls.Cast<AdvancedEffectTile>().FirstOrDefault(t => t.Effect is AdvancedEffectTypewriter);
                        Assert.IsNotNull(typewriterTile);
                        typewriterTile.Activate();
                        selectedRadio.Checked = true;
                        Assert.IsFalse(allRadio.Checked);

                        var okClick = typeof(AssaApplyAdvancedEffect).GetMethod("buttonOK_Click", BindingFlags.Instance | BindingFlags.NonPublic);
                        okClick.Invoke(form, new object[] { null, EventArgs.Empty });
                        Assert.IsNotNull(form.UpdatedSubtitle);
                        Assert.AreEqual(12, form.UpdatedSubtitle.Paragraphs.Count);
                        Assert.IsTrue(form.UpdatedSubtitle.Paragraphs.Any(p => p.Text == "three four"));
                        Assert.IsTrue(form.UpdatedSubtitle.Paragraphs.Any(p => p.Text == "one two"));
                        Assert.IsTrue(form.UpdatedSubtitle.Paragraphs.Any(p => p.Text == "five six"));
                    }

                    using (var audioForm = new AssaApplyAdvancedEffect(subtitle, new int[0], null, null, new WavePeakData(100, new List<WavePeak> { new WavePeak() })))
                    {
                        var panel = (FlowLayoutPanel)audioForm.Controls.Find("panelEffects", true)[0];
                        Assert.AreEqual(41, panel.Controls.Count);
                    }
                }
                catch (Exception exception)
                {
                    error = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null)
            {
                throw new Exception("Form smoke failed", error);
            }
        }
    }
}
