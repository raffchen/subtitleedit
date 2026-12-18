using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms.Assa
{
    public sealed partial class AssaApplyAdvancedEffect : Form
    {
        private sealed class CategoryItem
        {
            public AdvancedEffectCategory Category { get; }
            public string Name { get; }
            public int Count { get; }

            public CategoryItem(AdvancedEffectCategory category, string name, int count)
            {
                Category = category;
                Name = name;
                Count = count;
            }

            public override string ToString() => string.Format("{0} ({1})", Name, Count);
        }

        private sealed class LineItem
        {
            public int Index { get; }
            public Paragraph Paragraph { get; }

            public LineItem(int index, Paragraph paragraph)
            {
                Index = index;
                Paragraph = paragraph;
            }

            public override string ToString()
            {
                var number = Paragraph.Number > 0 ? Paragraph.Number : Index + 1;
                var text = HtmlUtil.RemoveHtmlTags(Utilities.RemoveSsaTags(Paragraph.Text ?? string.Empty), true)
                    .Replace("\\N", " ")
                    .Replace("\r\n", " ")
                    .Replace("\r", " ")
                    .Replace("\n", " ")
                    .Trim();
                if (text.Length > 90)
                {
                    text = text.Substring(0, 90) + "...";
                }

                return string.Format("{0}: {1}", number, text);
            }
        }

        public Subtitle UpdatedSubtitle { get; private set; }

        private readonly Subtitle _subtitle;
        private readonly int[] _selectedIndices;
        private readonly string _videoFileName;
        private readonly WavePeakData _wavePeaks;
        private readonly AdvancedSubStationAlpha _assaFormat = new AdvancedSubStationAlpha();
        private readonly List<IAdvancedEffectDisplay> _allEffects;
        private readonly List<IAdvancedEffectDisplay> _effects;
        private readonly List<CategoryItem> _categories = new List<CategoryItem>();
        private readonly List<AdvancedEffectTile> _effectTiles = new List<AdvancedEffectTile>();
        private readonly VideoPlayerContainer _videoPlayerContainer;
        private readonly AdvancedEffectPreviewControl _largePreview;
        private readonly ToolTip _toolTip;

        private VideoInfo _videoInfo;
        private IAdvancedEffectDisplay _currentEffect;
        private Subtitle _previewSubtitle;
        private bool _isInitializing;
        private bool _videoLoaded;
        private bool _videoFileExists;
        private bool _closing;

        public AssaApplyAdvancedEffect(Subtitle subtitle, int[] selectedIndices, string videoFileName, VideoInfo videoInfo, WavePeakData wavePeaks)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            _isInitializing = true;
            _subtitle = subtitle;
            _selectedIndices = (selectedIndices ?? new int[0])
                .Where(i => i >= 0 && i < subtitle.Paragraphs.Count)
                .Distinct()
                .OrderBy(i => i)
                .ToArray();
            _videoFileName = videoFileName ?? string.Empty;
            _videoInfo = videoInfo;
            _wavePeaks = wavePeaks;

            var l = LanguageSettings.Current.AssaAdvancedEffect;
            var general = LanguageSettings.Current.General;
            Text = l.Title;
            labelSearch.Text = l.SearchWatermark;
            labelPreviewNoVideo.Text = l.PreviewNoVideo;
            groupBoxCustomize.Text = l.Customize;
            groupBoxApplyTo.Text = l.ApplyTo;
            buttonPlayCurrent.Text = l.PlayCurrent;
            buttonOK.Text = general.Ok;
            buttonCancel.Text = general.Cancel;
            radioButtonAllLines.Text = l.AllLines;
            radioButtonSelectedLines.Text = string.Format(l.SelectedLinesX, _selectedIndices.Length);
            radioButtonSelectedAndForward.Text = l.SelectedLinesAndForward;
            labelSelectionInfo.Text = BuildSelectionInfo();

            if (_selectedIndices.Length > 1)
            {
                radioButtonSelectedLines.Checked = true;
            }
            else
            {
                radioButtonAllLines.Checked = true;
            }

            _videoPlayerContainer = new VideoPlayerContainer
            {
                Dock = DockStyle.Fill,
                Visible = false,
            };
            panelPreview.Controls.Add(_videoPlayerContainer);
            _videoPlayerContainer.TryLoadGfx();

            _largePreview = new AdvancedEffectPreviewControl
            {
                Dock = DockStyle.Fill,
                Visible = false,
            };
            panelPreview.Controls.Add(_largePreview);
            _toolTip = new ToolTip();

            _allEffects = AdvancedEffectCatalog.CreateAll();
            AdvancedEffectEngine.ConfigureEffects(_allEffects, _subtitle);
            _effects = AdvancedEffectEngine.GetAvailableEffects(_allEffects, _wavePeaks);

            PopulateLines();
            BuildCategories();
            InitializeVideoPreview();

            _isInitializing = false;
            ApplyFilter();
        }

        private string BuildSelectionInfo()
        {
            var l = LanguageSettings.Current.AssaAdvancedEffect;
            if (_selectedIndices.Length == 0)
            {
                return string.Format(l.SelectedLinesX, 0);
            }

            if (_selectedIndices.Length > 10)
            {
                return string.Format(l.SelectedLinesX, _selectedIndices.Length);
            }

            var numbers = _selectedIndices
                .Where(i => i >= 0 && i < _subtitle.Paragraphs.Count)
                .Select(i =>
                {
                    var p = _subtitle.Paragraphs[i];
                    return p.Number > 0 ? p.Number : i + 1;
                });
            return string.Format(l.SelectedLinesX, string.Join(", ", numbers));
        }

        private void PopulateLines()
        {
            comboBoxLines.Items.Clear();
            for (var i = 0; i < _subtitle.Paragraphs.Count; i++)
            {
                comboBoxLines.Items.Add(new LineItem(i, _subtitle.Paragraphs[i]));
            }

            if (comboBoxLines.Items.Count > 0)
            {
                var selectedIndex = _selectedIndices.Length > 0 ? _selectedIndices[0] : 0;
                if (selectedIndex < 0 || selectedIndex >= comboBoxLines.Items.Count)
                {
                    selectedIndex = 0;
                }

                comboBoxLines.SelectedIndex = selectedIndex;
            }
        }

        private void BuildCategories()
        {
            _categories.Clear();
            comboBoxCategory.Items.Clear();

            foreach (var category in (AdvancedEffectCategory[])Enum.GetValues(typeof(AdvancedEffectCategory)))
            {
                var count = category == AdvancedEffectCategory.All
                    ? _effects.Count
                    : _effects.Count(e => AdvancedEffectCatalog.GetCategory(e) == category);
                if (count == 0 && category != AdvancedEffectCategory.All)
                {
                    continue;
                }

                var item = new CategoryItem(category, AdvancedEffectLocalization.GetCategoryName(category), count);
                _categories.Add(item);
                comboBoxCategory.Items.Add(item);
            }

            if (comboBoxCategory.Items.Count > 0)
            {
                comboBoxCategory.SelectedIndex = 0;
            }
        }

        private void InitializeVideoPreview()
        {
            _videoFileExists = !string.IsNullOrEmpty(_videoFileName) && File.Exists(_videoFileName);
            _videoPlayerContainer.Visible = _videoFileExists;
            _largePreview.Visible = false;
            if (_videoFileExists)
            {
                labelPreviewNoVideo.Visible = false;
                _videoPlayerContainer.BringToFront();
            }
            else
            {
                labelNoMatches.Visible = false;
                ShowNoVideoMessage(false);
            }
        }

        private void ShowNoVideoMessage(bool showSamplePreview)
        {
            var l = LanguageSettings.Current.AssaAdvancedEffect;
            labelPreviewNoVideo.Text = l.PreviewNoVideo;
            labelPreviewNoVideo.BackColor = Color.FromArgb(32, 32, 32);
            labelPreviewNoVideo.ForeColor = Color.White;
            if (showSamplePreview)
            {
                labelPreviewNoVideo.Dock = DockStyle.Top;
                labelPreviewNoVideo.Height = 24;
                labelPreviewNoVideo.TextAlign = ContentAlignment.MiddleLeft;
                labelPreviewNoVideo.Padding = new Padding(8, 0, 0, 0);
                _largePreview.Visible = true;
                _largePreview.BringToFront();
                panelPreview.Controls.SetChildIndex(_largePreview, 0);
                labelPreviewNoVideo.Visible = true;
                labelPreviewNoVideo.BringToFront();
                panelPreview.Controls.SetChildIndex(labelPreviewNoVideo, panelPreview.Controls.Count - 1);
            }
            else
            {
                labelPreviewNoVideo.Dock = DockStyle.Fill;
                labelPreviewNoVideo.TextAlign = ContentAlignment.MiddleCenter;
                labelPreviewNoVideo.Padding = Padding.Empty;
                _largePreview.Visible = false;
                labelPreviewNoVideo.Visible = true;
                labelPreviewNoVideo.BringToFront();
                panelPreview.Controls.SetChildIndex(labelPreviewNoVideo, panelPreview.Controls.Count - 1);
            }
        }

        private void UpdateLargePreview()
        {
            if (_closing)
            {
                return;
            }

            if (_videoLoaded || _videoFileExists)
            {
                _largePreview.IsPlaying = false;
                _largePreview.Visible = false;
                labelPreviewNoVideo.Visible = false;
                return;
            }

            if (_currentEffect != null)
            {
                _largePreview.Effect = _currentEffect;
                _largePreview.IsPlaying = true;
                ShowNoVideoMessage(true);
            }
            else
            {
                _largePreview.IsPlaying = false;
                ShowNoVideoMessage(false);
            }
        }

        private void ApplyFilter()
        {
            if (_isInitializing)
            {
                return;
            }

            var selectedCategory = comboBoxCategory.SelectedItem as CategoryItem;
            var category = selectedCategory == null ? AdvancedEffectCategory.All : selectedCategory.Category;
            var search = (textBoxSearch.Text ?? string.Empty).Trim();

            var matches = _effects
                .Where(e => category == AdvancedEffectCategory.All || AdvancedEffectCatalog.GetCategory(e) == category)
                .Where(e =>
                {
                    if (search.Length == 0)
                    {
                        return true;
                    }

                    var name = AdvancedEffectLocalization.GetName(e) ?? string.Empty;
                    var description = AdvancedEffectLocalization.GetDescription(e) ?? string.Empty;
                    return name.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                           description.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;
                })
                .OrderBy(e => (int)AdvancedEffectCatalog.GetCategory(e))
                .ThenBy(e => AdvancedEffectLocalization.GetName(e), StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            _effectTiles.Clear();
            panelEffects.SuspendLayout();
            while (panelEffects.Controls.Count > 0)
            {
                var oldControl = panelEffects.Controls[0];
                panelEffects.Controls.RemoveAt(0);
                _toolTip.SetToolTip(oldControl, null);
                oldControl.Dispose();
            }

            foreach (var effect in matches)
            {
                var tile = new AdvancedEffectTile(effect, AdvancedEffectLocalization.GetName(effect));
                tile.Activated += (sender, args) =>
                {
                    var clicked = sender as AdvancedEffectTile;
                    if (clicked != null)
                    {
                        SelectEffect(clicked.Effect);
                    }
                };
                _toolTip.SetToolTip(tile, AdvancedEffectLocalization.GetDescription(effect) ?? string.Empty);
                panelEffects.Controls.Add(tile);
                _effectTiles.Add(tile);
            }

            panelEffects.ResumeLayout();
            panelEffects.AutoScrollPosition = new Point(0, 0);

            if (matches.Count == 0)
            {
                _currentEffect = null;
                ShowNoMatches();
                return;
            }

            labelNoMatches.Visible = false;
            if (_currentEffect == null || !matches.Contains(_currentEffect))
            {
                _currentEffect = matches[0];
            }

            SelectEffect(_currentEffect);
        }

        private void SelectEffect(IAdvancedEffectDisplay effect)
        {
            if (effect == null)
            {
                return;
            }

            _currentEffect = effect;
            foreach (var tile in _effectTiles)
            {
                tile.IsSelected = ReferenceEquals(tile.Effect, effect);
            }

            labelNoMatches.Visible = false;
            ShowEffectSettings();
        }

        private void ShowNoMatches()
        {
            var l = LanguageSettings.Current.AssaAdvancedEffect;
            labelEffectName.Text = l.NoMatches;
            labelEffectDescription.Text = string.Empty;
            panelSettings.Controls.Clear();
            buttonOK.Enabled = false;
            _previewSubtitle = null;
            labelNoMatches.Text = l.NoMatches;
            labelNoMatches.Visible = true;
            labelNoMatches.BringToFront();
            _largePreview.IsPlaying = false;
            _largePreview.Visible = false;
            if (!_videoLoaded && !_videoFileExists)
            {
                ShowNoVideoMessage(false);
            }

            UpdateVideoPreview();
        }

        private void ShowEffectSettings()
        {
            if (_currentEffect == null)
            {
                return;
            }

            labelEffectName.Text = AdvancedEffectLocalization.GetName(_currentEffect);
            labelEffectDescription.Text = AdvancedEffectLocalization.GetDescription(_currentEffect);
            BuildSettings(_currentEffect);
            buttonOK.Enabled = true;
            RefreshPreview();
        }

        private void BuildSettings(IAdvancedEffectDisplay effect)
        {
            panelSettings.Controls.Clear();
            var l = LanguageSettings.Current.AssaAdvancedEffect;
            var table = new TableLayoutPanel
            {
                ColumnCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Margin = new Padding(0),
                Padding = new Padding(0),
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            panelSettings.Controls.Add(table);

            if (effect is AdvancedEffectSnow snow)
            {
                AddNumericSetting(table, l.SnowFlakeCount, 10, 3000, snow.FlakeCount, 0, 1, v => snow.FlakeCount = (int)v);
            }
            else if (effect is AdvancedEffectStarfield starfield)
            {
                AddNumericSetting(table, l.StarfieldStarCount, 50, 3000, starfield.StarCount, 0, 1, v => starfield.StarCount = (int)v);
                AddNumericSetting(table, l.Speed, 0.1m, 10m, starfield.SpeedMultiplier, 1, 0.1m, v => starfield.SpeedMultiplier = v);
            }
            else if (effect is AdvancedEffectConfetti confetti)
            {
                AddNumericSetting(table, l.Amount, 10, 1000, confetti.PieceCount, 0, 1, v => confetti.PieceCount = (int)v);
            }
            else if (effect is AdvancedEffectFireflies fireflies)
            {
                AddNumericSetting(table, l.Amount, 5, 500, fireflies.FireflyCount, 0, 1, v => fireflies.FireflyCount = (int)v);
            }
            else if (effect is AdvancedEffectHearts hearts)
            {
                AddNumericSetting(table, l.Amount, 10, 1000, hearts.HeartCount, 0, 1, v => hearts.HeartCount = (int)v);
            }
            else if (effect is AdvancedEffectMatrix matrix)
            {
                AddNumericSetting(table, l.Amount, 5, 200, matrix.ColumnCount, 0, 1, v => matrix.ColumnCount = (int)v);
            }
            else if (effect is AdvancedEffectKaraoke karaoke)
            {
                AddCheckSetting(table, l.KaraokeRightToLeft, karaoke.RightToLeft, v => karaoke.RightToLeft = v);
            }
            else if (effect is AdvancedEffectFancyKaraoke fancyKaraoke)
            {
                AddCheckSetting(table, l.FancyKaraokeAutoDetectActiveWord, fancyKaraoke.AutoDetectActiveWord, v => fancyKaraoke.AutoDetectActiveWord = v);
                AddCheckSetting(table, l.KaraokeRightToLeft, fancyKaraoke.RightToLeft, v => fancyKaraoke.RightToLeft = v);

                var glowPanel = new FlowLayoutPanel
                {
                    AutoSize = true,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    Margin = new Padding(0),
                    Padding = new Padding(0),
                };
                var applyGlow = new CheckBox
                {
                    AutoSize = true,
                    Checked = fancyKaraoke.ApplyGlow,
                    Margin = new Padding(0, 4, 8, 0),
                    Text = string.Empty,
                };
                var glowColor = MakeColorButton(fancyKaraoke.GlowColor, false, color =>
                {
                    fancyKaraoke.GlowColor = color;
                    RefreshPreview();
                });
                glowColor.Enabled = fancyKaraoke.ApplyGlow;
                applyGlow.CheckedChanged += (sender, args) =>
                {
                    fancyKaraoke.ApplyGlow = applyGlow.Checked;
                    glowColor.Enabled = applyGlow.Checked;
                    RefreshPreview();
                };
                glowPanel.Controls.Add(applyGlow);
                glowPanel.Controls.Add(glowColor);
                AddSettingRow(table, l.FancyKaraokeGlow, glowPanel);

                AddColorSetting(table, l.FancyKaraokeActiveColor, fancyKaraoke.ActiveWordColor, false, c => fancyKaraoke.ActiveWordColor = c);
                AddColorSetting(table, l.FancyKaraokeInactiveColor, fancyKaraoke.InactiveWordColor, true, c => fancyKaraoke.InactiveWordColor = c);
            }
            else if (effect is AdvancedEffectHighlightBox highlightBox)
            {
                AddColorSetting(table, l.BoxColor, highlightBox.BoxColor, false, c => highlightBox.BoxColor = c);
                AddColorSetting(table, l.FancyKaraokeActiveColor, highlightBox.ActiveTextColor, false, c => highlightBox.ActiveTextColor = c);
                AddCheckSetting(table, l.UpperCase, highlightBox.UpperCase, v => highlightBox.UpperCase = v);
            }
            else if (effect is AdvancedEffectSingleWordPop singleWordPop)
            {
                AddColorSetting(table, l.TextColor, singleWordPop.TextColor, false, c => singleWordPop.TextColor = c);
                AddNumericSetting(table, l.TextSizePercent, 50, 500, singleWordPop.TextSizePercent, 0, 1, v => singleWordPop.TextSizePercent = (int)v);
                AddCheckSetting(table, l.UpperCase, singleWordPop.UpperCase, v => singleWordPop.UpperCase = v);
            }
            else if (effect is AdvancedEffectBoldCaptions boldCaptions)
            {
                AddColorSetting(table, l.HighlightColor, boldCaptions.HighlightColor, false, c => boldCaptions.HighlightColor = c);
                AddCheckSetting(table, l.UpperCase, boldCaptions.UpperCase, v => boldCaptions.UpperCase = v);
            }
            else if (effect is AdvancedEffectSmoothFill smoothFill)
            {
                AddColorSetting(table, l.FillColor, smoothFill.FillColor, false, c => smoothFill.FillColor = c);
                AddColorSetting(table, l.TextColor, smoothFill.BaseColor, false, c => smoothFill.BaseColor = c);
                AddCheckSetting(table, l.UpperCase, smoothFill.UpperCase, v => smoothFill.UpperCase = v);
                AddCheckSetting(table, l.KaraokeRightToLeft, smoothFill.RightToLeft, v => smoothFill.RightToLeft = v);
            }
            else if (effect is AdvancedEffectBlurInWords blurInWords)
            {
                AddCheckSetting(table, l.Rise, blurInWords.Rise, v => blurInWords.Rise = v);
                AddCheckSetting(table, l.UpperCase, blurInWords.UpperCase, v => blurInWords.UpperCase = v);
            }
            else if (effect is AdvancedEffectLowerThird lowerThird)
            {
                AddColorSetting(table, l.LowerThirdAccentColor, lowerThird.AccentColor, false, c => lowerThird.AccentColor = c);
            }
            else if (effect is AdvancedEffectWordSpacing wordSpacing)
            {
                AddNumericSetting(table, l.WordSpacingPixels, 0, 100, wordSpacing.SpacingPixels, 1, 0.1m, v => wordSpacing.SpacingPixels = v);
            }
            else
            {
                var noSettings = new Label
                {
                    AutoSize = true,
                    Font = new Font(Font, FontStyle.Italic),
                    ForeColor = SystemColors.GrayText,
                    Location = new Point(4, 6),
                    Text = l.NoSettings,
                };
                panelSettings.Controls.Add(noSettings);
                noSettings.BringToFront();
            }
        }

        private void AddSettingRow(TableLayoutPanel table, string labelText, Control control)
        {
            var label = new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 5, 8, 5),
                Text = labelText,
            };
            control.Anchor = AnchorStyles.Left;
            control.Margin = new Padding(0, 3, 0, 3);
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(label);
            table.Controls.Add(control);
        }

        private void AddNumericSetting(TableLayoutPanel table, string label, decimal minimum, decimal maximum, decimal value, int decimalPlaces, decimal increment, Action<decimal> setter)
        {
            if (value < minimum)
            {
                value = minimum;
            }
            else if (value > maximum)
            {
                value = maximum;
            }

            var numeric = new NumericUpDown
            {
                DecimalPlaces = decimalPlaces,
                Increment = increment,
                Minimum = minimum,
                Maximum = maximum,
                Value = value,
                Width = 140,
            };
            numeric.ValueChanged += (sender, args) =>
            {
                setter(numeric.Value);
                RefreshPreview();
            };
            AddSettingRow(table, label, numeric);
        }

        private void AddCheckSetting(TableLayoutPanel table, string label, bool value, Action<bool> setter)
        {
            var checkBox = new CheckBox
            {
                AutoSize = true,
                Checked = value,
                Text = string.Empty,
            };
            checkBox.CheckedChanged += (sender, args) =>
            {
                setter(checkBox.Checked);
                RefreshPreview();
            };
            AddSettingRow(table, label, checkBox);
        }

        private void AddColorSetting(TableLayoutPanel table, string label, Color value, bool showAlpha, Action<Color> setter)
        {
            var button = MakeColorButton(value, showAlpha, color =>
            {
                setter(color);
                RefreshPreview();
            });
            AddSettingRow(table, label, button);
        }

        private Button MakeColorButton(Color value, bool showAlpha, Action<Color> setter)
        {
            var button = new Button
            {
                FlatStyle = FlatStyle.Flat,
                Height = 23,
                Width = 140,
            };
            UpdateColorButton(button, value);
            button.Click += (sender, args) =>
            {
                using (var colorChooser = new ColorChooser { Color = button.BackColor, ShowAlpha = showAlpha })
                {
                    if (colorChooser.ShowDialog(this) != DialogResult.OK)
                    {
                        return;
                    }

                    var chosen = colorChooser.Color;
                    if (!showAlpha)
                    {
                        chosen = Color.FromArgb(255, chosen.R, chosen.G, chosen.B);
                    }

                    UpdateColorButton(button, chosen);
                    setter(chosen);
                }
            };
            return button;
        }

        private static void UpdateColorButton(Button button, Color color)
        {
            button.BackColor = color;
            var brightness = (color.R * 299 + color.G * 587 + color.B * 114) / 1000;
            button.ForeColor = brightness > 160 ? Color.Black : Color.White;
            button.Text = ColorTranslator.ToHtml(Color.FromArgb(255, color.R, color.G, color.B));
        }

        private AdvancedEffectApplyMode GetApplyMode()
        {
            if (radioButtonSelectedLines.Checked)
            {
                return AdvancedEffectApplyMode.SelectedLines;
            }

            if (radioButtonSelectedAndForward.Checked)
            {
                return AdvancedEffectApplyMode.SelectedLinesAndForward;
            }

            return AdvancedEffectApplyMode.All;
        }

        private AdvancedEffectApplySettings GetApplySettings()
        {
            return new AdvancedEffectApplySettings
            {
                ApplyMode = GetApplyMode(),
                Width = _videoInfo != null && _videoInfo.Width > 0 ? _videoInfo.Width : 1920,
                Height = _videoInfo != null && _videoInfo.Height > 0 ? _videoInfo.Height : 1080,
                WavePeaks = _wavePeaks,
            };
        }

        private void RefreshPreview()
        {
            if (_isInitializing || _closing)
            {
                return;
            }

            if (!_videoLoaded)
            {
                _previewSubtitle = null;
                _largePreview.Effect = _currentEffect;
                _largePreview.RefreshPreview();
                UpdateLargePreview();
                return;
            }

            if (_currentEffect == null)
            {
                _previewSubtitle = null;
                UpdateVideoPreview();
                return;
            }

            try
            {
                _previewSubtitle = AdvancedEffectEngine.Apply(_subtitle, _currentEffect, _selectedIndices, GetApplySettings());
            }
            catch (Exception exception)
            {
                SeLogger.Error(exception, "Error building advanced effect preview");
                _previewSubtitle = null;
            }

            UpdateVideoPreview();
        }

        private void UpdateVideoPreview()
        {
            if (!_videoLoaded || _videoPlayerContainer.VideoPlayer == null || _previewSubtitle == null)
            {
                return;
            }

            try
            {
                _videoPlayerContainer.SetSubtitleText(string.Empty, null, _previewSubtitle, _assaFormat);
            }
            catch (Exception exception)
            {
                SeLogger.Error(exception, "Error updating advanced effect video preview");
            }
        }

        private void SeekToSelectedLine()
        {
            if (!_videoLoaded || _videoPlayerContainer.VideoPlayer == null)
            {
                return;
            }

            var line = comboBoxLines.SelectedItem as LineItem;
            if (line == null)
            {
                return;
            }

            _videoPlayerContainer.Pause();
            _videoPlayerContainer.CurrentPosition = line.Paragraph.StartTime.TotalSeconds;
            _videoPlayerContainer.RefreshProgressBar();
        }

        private void OpenVideo()
        {
            if (string.IsNullOrEmpty(_videoFileName) || !File.Exists(_videoFileName))
            {
                return;
            }

            if (_videoInfo == null || _videoInfo.Width <= 0 || _videoInfo.Height <= 0)
            {
                _videoInfo = UiUtil.GetVideoInfo(_videoFileName);
            }

            if (!UiUtil.InitializeVideoPlayerAndContainer(_videoFileName, _videoInfo, _videoPlayerContainer, VideoStartLoaded, VideoStartEnded))
            {
                _videoPlayerContainer.Visible = false;
                _videoFileExists = false;
                _videoLoaded = false;
                UpdateLargePreview();
            }
        }

        private void VideoStartEnded(object sender, EventArgs e)
        {
            _videoPlayerContainer.Pause();
        }

        private void VideoStartLoaded(object sender, EventArgs e)
        {
            _videoLoaded = true;
            _largePreview.IsPlaying = false;
            _largePreview.Visible = false;
            _videoPlayerContainer.Pause();
            _videoPlayerContainer.Visible = true;
            _videoPlayerContainer.BringToFront();
            panelPreview.Controls.SetChildIndex(_videoPlayerContainer, 0);
            labelPreviewNoVideo.Visible = false;
            SeekToSelectedLine();
            RefreshPreview();
        }

        private void textBoxSearch_TextChanged(object sender, EventArgs e)
        {
            ApplyFilter();
        }

        private void comboBoxCategory_SelectedIndexChanged(object sender, EventArgs e)
        {
            ApplyFilter();
        }

        private void comboBoxLines_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_isInitializing)
            {
                return;
            }

            SeekToSelectedLine();
        }

        private void ApplyToChanged(object sender, EventArgs e)
        {
            var radioButton = sender as RadioButton;
            if (_isInitializing || radioButton == null || !radioButton.Checked)
            {
                return;
            }

            RefreshPreview();
        }

        private async void buttonPlayCurrent_Click(object sender, EventArgs e)
        {
            if (!_videoLoaded || _videoPlayerContainer.VideoPlayer == null)
            {
                return;
            }

            var line = comboBoxLines.SelectedItem as LineItem;
            if (line == null)
            {
                return;
            }

            var originalPosition = _videoPlayerContainer.CurrentPosition;
            buttonPlayCurrent.Enabled = false;
            try
            {
                _videoPlayerContainer.Pause();
                _videoPlayerContainer.CurrentPosition = line.Paragraph.StartTime.TotalSeconds;
                _videoPlayerContainer.Play();
                var delay = (int)Math.Max(100, line.Paragraph.Duration.TotalMilliseconds);
                await Task.Delay(delay);
                if (!_closing && !IsDisposed)
                {
                    _videoPlayerContainer.Pause();
                    _videoPlayerContainer.CurrentPosition = originalPosition;
                    _videoPlayerContainer.RefreshProgressBar();
                }
            }
            finally
            {
                if (!IsDisposed)
                {
                    buttonPlayCurrent.Enabled = true;
                }
            }
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            if (_currentEffect == null)
            {
                return;
            }

            try
            {
                UpdatedSubtitle = AdvancedEffectEngine.Apply(_subtitle, _currentEffect, _selectedIndices, GetApplySettings());
            }
            catch (Exception exception)
            {
                SeLogger.Error(exception, "Error applying advanced effect");
                MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void AssaApplyAdvancedEffect_Shown(object sender, EventArgs e)
        {
            OpenVideo();
        }

        private void AssaApplyAdvancedEffect_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        private void AssaApplyAdvancedEffect_FormClosing(object sender, FormClosingEventArgs e)
        {
            _closing = true;
            try
            {
                if (_videoPlayerContainer.VideoPlayer != null)
                {
                    _videoPlayerContainer.Pause();
                    _videoPlayerContainer.VideoPlayer.DisposeVideoPlayer();
                }
            }
            catch
            {
                // ignore video player teardown errors while closing
            }

            _largePreview.IsPlaying = false;
            _toolTip.Dispose();
        }
    }
}
