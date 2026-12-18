using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ChooseFontName : Form
    {
        public string FontName { get; set; }
        private readonly List<string> _fontNames;
        private readonly List<string> _collectedFontNames;
        private readonly List<CollectedFont> _collectedFonts;
        private PrivateFontCollection _previewFontCollection;

        public ChooseFontName()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            Text = LanguageSettings.Current.Main.Menu.ContextMenu.FontName;
            labelShortcutsSearch.Text = LanguageSettings.Current.General.Search;
            buttonSearchClear.Text = LanguageSettings.Current.DvdSubRip.Clear;
            textBoxSearch.Left = labelShortcutsSearch.Left + labelShortcutsSearch.Width + 5;
            buttonSearchClear.Left = textBoxSearch.Left + textBoxSearch.Width + 5;
            groupBoxPreview.Text = LanguageSettings.Current.General.Preview;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            tabPageInstalled.Text = LanguageSettings.Current.AssaAttachments.InstalledFonts;
            tabPageCollected.Text = LanguageSettings.Current.AssaAttachments.CollectedFonts;
            UiUtil.FixLargeFonts(this, buttonOK);

            buttonOK.Enabled = false;
            _fontNames = new List<string>();
            listBox1.Items.Clear();
            foreach (var fontFamily in FontHelper.GetRegularOrBoldCapableFontFamilies())
            {
                if (!string.IsNullOrEmpty(fontFamily.Name))
                {
                    listBox1.Items.Add(fontFamily.Name);
                    _fontNames.Add(fontFamily.Name);
                }
            }

            _collectedFonts = AssaFontFiles.GetFontsFolderFonts(Configuration.FontsDirectory);
            _collectedFontNames = _collectedFonts.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            listBoxCollected.Items.Clear();
            foreach (var fontName in _collectedFontNames)
            {
                listBoxCollected.Items.Add(fontName);
            }

            if (listBoxCollected.Items.Count == 0)
            {
                tabPageCollected.Text = LanguageSettings.Current.AssaAttachments.CollectedFonts + " (0)";
            }

            labelPreview1.Text = string.Empty;
            labelPreview2.Text = string.Empty;
            labelPreview3.Text = string.Empty;
        }

        private void listView1_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateSelectedFont();
        }

        private void listBoxCollected_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateSelectedFont();
        }

        private void tabControlFonts_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (tabControlFonts.SelectedTab == tabPageInstalled)
            {
                listBoxCollected.ClearSelected();
            }
            else if (tabControlFonts.SelectedTab == tabPageCollected)
            {
                listBox1.ClearSelected();
            }

            UpdateSelectedFont();
        }

        private void UpdateSelectedFont()
        {
            if (tabControlFonts.SelectedTab == tabPageCollected)
            {
                if (listBoxCollected.SelectedItem == null)
                {
                    buttonOK.Enabled = false;
                    return;
                }

                FontName = listBoxCollected.SelectedItem.ToString();
                var collected = _collectedFonts.FirstOrDefault(f => f.Name.Equals(FontName, StringComparison.OrdinalIgnoreCase));
                buttonOK.Enabled = true;
                RenderPreview(FontName, collected?.FilePath);
                return;
            }

            if (listBox1.SelectedItems.Count == 0)
            {
                buttonOK.Enabled = false;
                return;
            }

            buttonOK.Enabled = true;
            FontName = listBox1.Items[listBox1.SelectedIndex].ToString();
            RenderPreview(FontName, null);
        }

        private void RenderPreview(string fontName, string fontFile)
        {
            labelPreview1.Text = fontName;
            labelPreview2.Text = fontName;
            labelPreview3.Text = fontName;

            _previewFontCollection?.Dispose();
            _previewFontCollection = null;
            FontFamily family = null;

            if (!string.IsNullOrEmpty(fontFile))
            {
                try
                {
                    var collection = new PrivateFontCollection();
                    collection.AddFontFile(fontFile);
                    family = collection.Families.FirstOrDefault(f => f.Name.Equals(fontName, StringComparison.OrdinalIgnoreCase))
                             ?? collection.Families.FirstOrDefault();
                    if (family != null)
                    {
                        _previewFontCollection = collection;
                    }
                    else
                    {
                        collection.Dispose();
                    }
                }
                catch
                {
                    family = null;
                }
            }
            else
            {
                try
                {
                    family = new FontFamily(fontName);
                }
                catch
                {
                    family = null;
                }
            }

            if (family == null)
            {
                return;
            }

            try
            {
                labelPreview1.Font = new Font(family, labelPreview1.Font.Size);
                labelPreview2.Font = new Font(family, labelPreview2.Font.Size);
                labelPreview3.Font = new Font(family, labelPreview3.Font.Size);
            }
            catch
            {
                try
                {
                    labelPreview1.Font = new Font(family, labelPreview1.Font.Size, FontStyle.Bold);
                    labelPreview2.Font = new Font(family, labelPreview2.Font.Size, FontStyle.Bold);
                    labelPreview3.Font = new Font(family, labelPreview3.Font.Size, FontStyle.Bold);
                }
                catch
                {
                    try
                    {
                        labelPreview1.Font = new Font(family, labelPreview1.Font.Size, FontStyle.Italic);
                        labelPreview2.Font = new Font(family, labelPreview2.Font.Size, FontStyle.Italic);
                        labelPreview3.Font = new Font(family, labelPreview3.Font.Size, FontStyle.Italic);
                    }
                    catch
                    {
                        // ignore - keep default preview font
                    }
                }
            }
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.OK;
        }

        private void textBoxSearch_TextChanged(object sender, EventArgs e)
        {
            if (_fontNames == null)
            {
                return;
            }

            var searchText = textBoxSearch.Text;
            listBox1.BeginUpdate();
            listBox1.Items.Clear();
            foreach (var fn in _fontNames)
            {
                if (searchText.Length < 1 ||
                    fn.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                {
                    listBox1.Items.Add(fn);
                }
            }
            listBox1.EndUpdate();

            listBoxCollected.BeginUpdate();
            listBoxCollected.Items.Clear();
            foreach (var fn in _collectedFontNames)
            {
                if (searchText.Length < 1 ||
                    fn.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                {
                    listBoxCollected.Items.Add(fn);
                }
            }
            listBoxCollected.EndUpdate();

            buttonSearchClear.Enabled = searchText.Length > 0;
            UpdateSelectedFont();
        }

        private void buttonSearchClear_Click(object sender, EventArgs e)
        {
            textBoxSearch.Text = string.Empty;
        }

        private void ChooseFontName_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _previewFontCollection?.Dispose();
            _previewFontCollection = null;
            base.OnFormClosed(e);
        }
    }
}
