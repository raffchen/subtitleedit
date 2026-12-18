using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms.Assa
{
    /// <summary>
    /// Additive WinForms ASSA Draw window: GDI+ canvas, layers/shape tree, shape library,
    /// properties, animation panel, background image, .assadraw/ASSA/SVG import/export.
    /// Ported from v5 AssaDrawWindow/ViewModel without Avalonia or MVVM.
    /// </summary>
    public sealed class AssaDraw : Form
    {
        private sealed class EnumItem
        {
            public object Value { get; }
            public string Text { get; }

            public EnumItem(object value, string text)
            {
                Value = value;
                Text = text;
            }

            public override string ToString()
            {
                return Text;
            }
        }

        private sealed class CategoryItem
        {
            public string Key { get; }
            public string Name { get; }

            public CategoryItem(string key, string name)
            {
                Key = key;
                Name = name;
            }

            public override string ToString()
            {
                return Name;
            }
        }

        private sealed class ShapeListItem
        {
            public ShapeLibraryItem Item { get; }
            public string Name { get; }

            public ShapeListItem(ShapeLibraryItem item, string name)
            {
                Item = item;
                Name = name;
            }

            public override string ToString()
            {
                return Name;
            }
        }

        private sealed class LayerTag
        {
            public int Layer { get; }
            public LayerTag(int layer) { Layer = layer; }
        }

        private sealed class UndoState
        {
            public List<DrawShape> Shapes { get; set; }
            public List<int> SelectedIndices { get; set; }
        }

        private readonly AssaDrawDocument _document = new AssaDrawDocument();
        private readonly GdiAssaTextMeasurer _measurer = new GdiAssaTextMeasurer();
        private readonly string _mainHeader;
        private readonly LanguageStructure.AssaDrawLanguage _l = LanguageSettings.Current.AssaDraw;

        private readonly AssaDrawCanvas _canvas = new AssaDrawCanvas();
        private readonly List<string> _fontNames = new List<string>();
        private readonly Dictionary<DrawingTool, ToolStripButton> _toolButtons = new Dictionary<DrawingTool, ToolStripButton>();
        private readonly List<UndoState> _undoStack = new List<UndoState>();
        private readonly List<UndoState> _redoStack = new List<UndoState>();
        private readonly Timer _animationTimer = new Timer();
        private readonly Stopwatch _animationClock = new Stopwatch();
        private readonly List<ShapeLibraryItem> _libraryItems = new List<ShapeLibraryItem>();

        private MenuStrip _menuStrip;
        private ToolStrip _toolStrip;
        private Panel _leftPanel;
        private Panel _rightPanel;
        private Panel _bottomPanel;
        private StatusStrip _statusStrip;
        private ComboBox _comboCategory;
        private ListBox _listShapes;
        private Label _labelLibraryHint;
        private TreeView _treeShapes;
        private NumericUpDown _numericCanvasWidth;
        private NumericUpDown _numericCanvasHeight;

        private GroupBox _groupProperties;
        private Button _buttonFillColor;
        private NumericUpDown _numericOutlineWidth;
        private Button _buttonOutlineColor;
        private NumericUpDown _numericLayer;
        private CheckBox _checkHidden;
        private CheckBox _checkEraser;
        private NumericUpDown _numericX;
        private NumericUpDown _numericY;
        private NumericUpDown _numericWidth;
        private NumericUpDown _numericHeight;

        private GroupBox _groupText;
        private TextBox _textBoxText;
        private ComboBox _comboFont;
        private NumericUpDown _numericFontSize;
        private CheckBox _checkBold;
        private CheckBox _checkShrinkToFit;
        private Button _buttonTextColor;

        private GroupBox _groupAnimation;
        private ComboBox _comboAnimIn;
        private NumericUpDown _numericAnimInMs;
        private ComboBox _comboAnimOut;
        private NumericUpDown _numericAnimOutMs;
        private ComboBox _comboAnimLoop;
        private NumericUpDown _numericAnimLoopMs;
        private Button _buttonPlayAnimation;
        private Label _labelAnimHint;

        private GroupBox _groupBackground;
        private NumericUpDown _numericBackgroundOpacity;
        private CheckBox _checkBackgroundStretch;
        private Button _buttonBackgroundImage;
        private Button _buttonBackgroundClear;

        private Button _buttonOk;
        private Button _buttonCancel;
        private Button _buttonCopyCode;
        private ToolStripStatusLabel _labelStatusPosition;
        private ToolStripStatusLabel _labelStatusShapes;
        private ToolStripStatusLabel _labelStatusZoom;

        private ToolStripButton _buttonUndo;
        private ToolStripButton _buttonRedo;
        private ToolStripButton _buttonGrid;
        private ToolStripButton _buttonPlayToolbar;
        private ToolStripMenuItem _menuItemUndo;
        private ToolStripMenuItem _menuItemRedo;

        private bool _updating;
        private bool _updatingTree;
        private string _lastUndoKey;
        private DateTime _lastUndoTime;
        private bool _dirty;
        private bool _animationPlaying;
        private Image _backgroundImage;
        private string _currentFileName;
        private PointF _lastPointer;

        public Subtitle UpdatedSubtitle { get; private set; }
        public string AssaDrawingCode { get; private set; }
        public int LineDurationMs { get; private set; }
        public AssaDrawDocument Document { get { return _document; } }
        public AssaDrawCanvas Canvas { get { return _canvas; } }

        public AssaDraw(Subtitle subtitle, int lineDurationMs = 2000, string initialHeader = null)
        {
            UiUtil.PreInitialize(this);
            _mainHeader = initialHeader;
            if (string.IsNullOrEmpty(_mainHeader) && subtitle != null)
            {
                _mainHeader = subtitle.Header;
            }

            LineDurationMs = lineDurationMs > 0 ? lineDurationMs : 2000;
            _document.LineDurationMs = LineDurationMs;
            _document.Header = string.IsNullOrEmpty(_mainHeader) ? AdvancedSubStationAlpha.DefaultHeader : _mainHeader;

            int width;
            int height;
            if (AssaDrawDocument.TryGetPlayRes(_document.Header, out width, out height))
            {
                _document.CanvasWidth = width;
                _document.CanvasHeight = height;
            }

            BuildUi();
            UiUtil.FixFonts(this);
            _canvas.Shapes = _document.Shapes;
            _canvas.CanvasWidth = _document.CanvasWidth;
            _canvas.CanvasHeight = _document.CanvasHeight;
            _canvas.LineDurationMs = LineDurationMs;
            _canvas.ResetInteraction();

            _animationTimer.Interval = 33;
            _animationTimer.Tick += AnimationTimerTick;

            WireEvents();
            PopulateFontNames();
            PopulateShapeLibrary();
            UpdateCanvasValues();
            RefreshTree();
            LoadProperties();
            UpdateUndoButtons();
            UpdateStatus();
            SetTool(DrawingTool.Select);
        }

        private void BuildUi()
        {
            Text = _l.AssaDraw;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1320, 840);
            MinimumSize = new Size(1040, 680);
            KeyPreview = true;
            DoubleBuffered = true;
            ShowInTaskbar = false;

            _canvas.Dock = DockStyle.Fill;
            _canvas.CanvasWidth = _document.CanvasWidth;
            _canvas.CanvasHeight = _document.CanvasHeight;
            _canvas.LineDurationMs = LineDurationMs;

            BuildMenu();
            BuildToolStrip();
            BuildLeftPanel();
            BuildRightPanel();
            BuildBottomPanel();
            BuildStatusStrip();

            // Fill added first so docked edges get their space.
            Controls.Add(_canvas);
            Controls.Add(_leftPanel);
            Controls.Add(_rightPanel);
            Controls.Add(_bottomPanel);
            Controls.Add(_statusStrip);
            Controls.Add(_toolStrip);
            Controls.Add(_menuStrip);
        }

        private void BuildMenu()
        {
            _menuStrip = new MenuStrip();

            var fileMenu = new ToolStripMenuItem("&File");
            fileMenu.DropDownItems.Add(MakeMenuItem("&New", Keys.Control | Keys.N, NewDocument));
            fileMenu.DropDownItems.Add(MakeMenuItem("&Open...", Keys.Control | Keys.O, OpenDocument));
            fileMenu.DropDownItems.Add(MakeMenuItem("&Save...", Keys.Control | Keys.S, SaveDocument));
            fileMenu.DropDownItems.Add(new ToolStripSeparator());
            fileMenu.DropDownItems.Add(MakeMenuItem(_l.DrawImportSvg.TrimEnd('.'), Keys.None, ImportSvg));
            fileMenu.DropDownItems.Add(MakeMenuItem(_l.DrawCopyToClipboard, Keys.Control | Keys.C, CopyCodeToClipboard));
            fileMenu.DropDownItems.Add(new ToolStripSeparator());
            fileMenu.DropDownItems.Add(MakeMenuItem("&Close", Keys.None, CloseForm));

            var editMenu = new ToolStripMenuItem("&Edit");
            _menuItemUndo = MakeMenuItem("&Undo", Keys.Control | Keys.Z, Undo);
            _menuItemRedo = MakeMenuItem("&Redo", Keys.Control | Keys.Y, Redo);
            editMenu.DropDownItems.Add(_menuItemUndo);
            editMenu.DropDownItems.Add(_menuItemRedo);
            editMenu.DropDownItems.Add(new ToolStripSeparator());
            editMenu.DropDownItems.Add(MakeMenuItem(_l.DrawCloseShape, Keys.F8, () => _canvas.CloseShape()));
            editMenu.DropDownItems.Add(MakeMenuItem(_l.DrawDeleteShape, Keys.None, () => _canvas.DeleteSelection()));
            editMenu.DropDownItems.Add(MakeMenuItem(_l.DrawDeletePoint, Keys.None, () => _canvas.DeleteActivePoint()));
            editMenu.DropDownItems.Add(new ToolStripSeparator());
            editMenu.DropDownItems.Add(MakeMenuItem("Select &all", Keys.Control | Keys.A, () => _canvas.SelectAll()));
            editMenu.DropDownItems.Add(MakeMenuItem("&Duplicate", Keys.Control | Keys.D, DuplicateSelection));
            editMenu.DropDownItems.Add(new ToolStripSeparator());
            editMenu.DropDownItems.Add(MakeMenuItem(_l.DrawGroup, Keys.Control | Keys.G, GroupSelection));
            editMenu.DropDownItems.Add(MakeMenuItem(_l.DrawUngroup, Keys.Control | Keys.Shift | Keys.G, UngroupSelection));
            editMenu.DropDownItems.Add(MakeMenuItem(_l.DrawFlipHorizontal, Keys.None, () => FlipSelection(true)));
            editMenu.DropDownItems.Add(MakeMenuItem(_l.DrawFlipVertical, Keys.None, () => FlipSelection(false)));
            editMenu.DropDownItems.Add(MakeMenuItem(_l.DrawRotateClockwise, Keys.None, () => RotateSelection(90f)));
            editMenu.DropDownItems.Add(MakeMenuItem(_l.DrawRotateCounterClockwise, Keys.None, () => RotateSelection(-90f)));

            var viewMenu = new ToolStripMenuItem("&View");
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawZoomIn, Keys.Control | Keys.Oemplus, () => _canvas.ZoomIn()));
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawZoomOut, Keys.Control | Keys.OemMinus, () => _canvas.ZoomOut()));
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawResetView, Keys.Control | Keys.D0, () => _canvas.ResetView()));
            viewMenu.DropDownItems.Add(new ToolStripSeparator());
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawToggleGrid, Keys.Control | Keys.OemQuotes, ToggleGrid));
            viewMenu.DropDownItems.Add(new ToolStripSeparator());
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawBackgroundImage.TrimEnd('.'), Keys.None, PickBackgroundImage));
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawBackgroundNone, Keys.None, ClearBackgroundImage));

            _menuStrip.Items.Add(fileMenu);
            _menuStrip.Items.Add(editMenu);
            _menuStrip.Items.Add(viewMenu);
            MainMenuStrip = _menuStrip;
        }

        private static ToolStripMenuItem MakeMenuItem(string text, Keys shortcut, Action action)
        {
            var item = new ToolStripMenuItem(text);
            if (shortcut != Keys.None)
            {
                item.ShortcutKeys = shortcut;
            }

            item.Click += (sender, args) => action();
            return item;
        }

        private void BuildToolStrip()
        {
            _toolStrip = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };

            AddToolButton(DrawingTool.Select, _l.DrawSelectTool, () => SetTool(DrawingTool.Select));
            AddToolButton(DrawingTool.Line, _l.DrawLineTool, () => SetTool(DrawingTool.Line));
            AddToolButton(DrawingTool.Bezier, _l.DrawBezierTool, () => SetTool(DrawingTool.Bezier));
            AddToolButton(DrawingTool.Rectangle, _l.DrawRectangleTool, () => SetTool(DrawingTool.Rectangle));
            AddToolButton(DrawingTool.Circle, _l.DrawCircleTool, () => SetTool(DrawingTool.Circle));
            AddToolButton(DrawingTool.Shape, _l.DrawShapeTool, () => SetTool(DrawingTool.Shape));
            AddToolButton(DrawingTool.Text, _l.DrawTextTool, () => SetTool(DrawingTool.Text));
            AddToolButton(DrawingTool.ColorPicker, _l.DrawColorPickerToolName, () => SetTool(DrawingTool.ColorPicker));

            _toolStrip.Items.Add(new ToolStripSeparator());
            _buttonUndo = new ToolStripButton("Undo") { ToolTipText = "Undo (Ctrl+Z)" };
            _buttonUndo.Click += (sender, args) => Undo();
            _toolStrip.Items.Add(_buttonUndo);
            _buttonRedo = new ToolStripButton("Redo") { ToolTipText = "Redo (Ctrl+Y)" };
            _buttonRedo.Click += (sender, args) => Redo();
            _toolStrip.Items.Add(_buttonRedo);
            var renameClose = new ToolStripButton("Close shape") { ToolTipText = _l.DrawCloseShape };
            renameClose.Click += (sender, args) => _canvas.CloseShape();
            _toolStrip.Items.Add(renameClose);
            var delete = new ToolStripButton("Delete") { ToolTipText = _l.DrawDeleteShape };
            delete.Click += (sender, args) => _canvas.DeleteSelection();
            _toolStrip.Items.Add(delete);

            _toolStrip.Items.Add(new ToolStripSeparator());
            var newLayer = new ToolStripButton("New layer") { ToolTipText = _l.DrawLayerX.Replace("{0}", (GetMaxLayer() + 1).ToString()) };
            newLayer.Click += (sender, args) => AddNewLayer();
            _toolStrip.Items.Add(newLayer);
            var group = new ToolStripButton("Group") { ToolTipText = _l.DrawGroup };
            group.Click += (sender, args) => GroupSelection();
            _toolStrip.Items.Add(group);
            var ungroup = new ToolStripButton("Ungroup") { ToolTipText = _l.DrawUngroup };
            ungroup.Click += (sender, args) => UngroupSelection();
            _toolStrip.Items.Add(ungroup);

            _toolStrip.Items.Add(new ToolStripSeparator());
            _buttonGrid = new ToolStripButton(_l.DrawToggleGrid) { CheckOnClick = false, Checked = true };
            _buttonGrid.Click += (sender, args) => ToggleGrid();
            _toolStrip.Items.Add(_buttonGrid);
            var zoomIn = new ToolStripButton("+") { ToolTipText = _l.DrawZoomIn };
            zoomIn.Click += (sender, args) => _canvas.ZoomIn();
            _toolStrip.Items.Add(zoomIn);
            var zoomOut = new ToolStripButton("-") { ToolTipText = _l.DrawZoomOut };
            zoomOut.Click += (sender, args) => _canvas.ZoomOut();
            _toolStrip.Items.Add(zoomOut);
            var fit = new ToolStripButton("Fit") { ToolTipText = _l.DrawResetView };
            fit.Click += (sender, args) => _canvas.ResetView();
            _toolStrip.Items.Add(fit);

            _toolStrip.Items.Add(new ToolStripSeparator());
            _buttonPlayToolbar = new ToolStripButton(_l.DrawAnimationPlay);
            _buttonPlayToolbar.Click += (sender, args) => ToggleAnimationPlayback();
            _toolStrip.Items.Add(_buttonPlayToolbar);
        }

        private void AddToolButton(DrawingTool tool, string tooltip, Action action)
        {
            var text = tooltip;
            var space = text.IndexOf(' ');
            if (space > 0 && text != _l.DrawBezierTool)
            {
                text = text.Substring(0, space);
            }

            if (tool == DrawingTool.Bezier)
            {
                text = "Bezier";
            }
            else if (tool == DrawingTool.ColorPicker)
            {
                text = "Color";
            }

            var button = new ToolStripButton(text)
            {
                ToolTipText = tooltip,
                CheckOnClick = false,
                AutoSize = true,
            };
            button.Click += (sender, args) => action();
            _toolButtons[tool] = button;
            _toolStrip.Items.Add(button);
        }

        private void BuildLeftPanel()
        {
            _leftPanel = new Panel { Dock = DockStyle.Left, Width = 250, Padding = new Padding(6) };

            var libraryGroup = new GroupBox
            {
                Text = _l.DrawShapeLibrary,
                Dock = DockStyle.Top,
                Height = 300,
                Padding = new Padding(6),
            };

            var labelCategory = new Label { Text = "Category", Location = new Point(8, 22), AutoSize = true };
            _comboCategory = new ComboBox
            {
                Location = new Point(8, 42),
                Width = 218,
                DropDownStyle = ComboBoxStyle.DropDownList,
            };
            _comboCategory.SelectedIndexChanged += (sender, args) => PopulateShapesForCategory();

            _listShapes = new ListBox
            {
                Location = new Point(8, 72),
                Size = new Size(218, 160),
                IntegralHeight = false,
            };
            _listShapes.SelectedIndexChanged += (sender, args) =>
            {
                var selected = _listShapes.SelectedItem as ShapeListItem;
                if (selected != null)
                {
                    _canvas.InsertShapeItem = selected.Item;
                    SetTool(DrawingTool.Shape);
                }
            };

            _labelLibraryHint = new Label
            {
                Text = _l.DrawShapeLibraryHint,
                Location = new Point(8, 238),
                Size = new Size(218, 52),
                AutoEllipsis = true,
            };

            libraryGroup.Controls.Add(labelCategory);
            libraryGroup.Controls.Add(_comboCategory);
            libraryGroup.Controls.Add(_listShapes);
            libraryGroup.Controls.Add(_labelLibraryHint);

            var shapesGroup = new GroupBox
            {
                Text = _l.DrawShapes,
                Dock = DockStyle.Fill,
                Padding = new Padding(6),
            };

            _treeShapes = new TreeView
            {
                Dock = DockStyle.Fill,
                HideSelection = false,
                ShowLines = true,
                ShowPlusMinus = true,
            };
            _treeShapes.AfterSelect += TreeShapesAfterSelect;

            var treeButtons = new Panel { Dock = DockStyle.Bottom, Height = 28 };
            var buttonDelete = new Button { Text = "Delete", Width = 68, Height = 24, Location = new Point(0, 2) };
            buttonDelete.Click += (sender, args) => _canvas.DeleteSelection();
            var buttonHide = new Button { Text = "Hide", Width = 60, Height = 24, Location = new Point(72, 2) };
            buttonHide.Click += (sender, args) => ToggleHideSelection();
            var buttonNewLayer = new Button { Text = "New layer", Width = 78, Height = 24, Location = new Point(136, 2) };
            buttonNewLayer.Click += (sender, args) => AddNewLayer();
            treeButtons.Controls.Add(buttonDelete);
            treeButtons.Controls.Add(buttonHide);
            treeButtons.Controls.Add(buttonNewLayer);

            shapesGroup.Controls.Add(_treeShapes);
            shapesGroup.Controls.Add(treeButtons);

            _leftPanel.Controls.Add(shapesGroup);
            _leftPanel.Controls.Add(libraryGroup);
        }

        private void BuildRightPanel()
        {
            _rightPanel = new Panel { Dock = DockStyle.Right, Width = 300, AutoScroll = true, Padding = new Padding(6) };

            // Shape properties
            _groupProperties = new GroupBox
            {
                Text = _l.DrawSelectedShape,
                Location = new Point(6, 6),
                Size = new Size(284, 222),
            };

            var labelFill = new Label { Text = "Fill color", Location = new Point(10, 24), AutoSize = true };
            _buttonFillColor = new Button { Location = new Point(110, 20), Size = new Size(150, 23), FlatStyle = FlatStyle.Flat };
            _buttonFillColor.Click += (sender, args) => PickShapeColor(true);

            var labelOutline = new Label { Text = "Outline width", Location = new Point(10, 52), AutoSize = true };
            _numericOutlineWidth = new NumericUpDown { Location = new Point(110, 48), Width = 70, DecimalPlaces = 1, Increment = 0.5m, Maximum = 50, Minimum = 0 };
            _numericOutlineWidth.ValueChanged += (sender, args) => ApplyOutlineWidth();
            _buttonOutlineColor = new Button { Location = new Point(190, 48), Size = new Size(70, 23), FlatStyle = FlatStyle.Flat };
            _buttonOutlineColor.Click += (sender, args) => PickShapeColor(false);

            var labelLayer = new Label { Text = _l.DrawLayerX.Replace("{0}", string.Empty).Trim(), Location = new Point(10, 80), AutoSize = true };
            _numericLayer = new NumericUpDown { Location = new Point(110, 76), Width = 70, Maximum = 1000, Minimum = 0 };
            _numericLayer.ValueChanged += (sender, args) => ApplyLayerNumber();
            _checkEraser = new CheckBox { Text = _l.DrawUseShapeForErase, Location = new Point(10, 104), AutoSize = true };
            _checkEraser.CheckedChanged += (sender, args) => ApplyEraserFlag();
            _checkHidden = new CheckBox { Text = _l.DrawHideShape, Location = new Point(10, 126), AutoSize = true };
            _checkHidden.CheckedChanged += (sender, args) => ApplyHiddenFlag();

            var labelX = new Label { Text = "X", Location = new Point(10, 156), AutoSize = true };
            _numericX = new NumericUpDown { Location = new Point(28, 152), Width = 54, DecimalPlaces = 1, Maximum = 10000, Minimum = -10000 };
            _numericX.ValueChanged += (sender, args) => ApplyPositionValues(false);
            var labelY = new Label { Text = "Y", Location = new Point(88, 156), AutoSize = true };
            _numericY = new NumericUpDown { Location = new Point(104, 152), Width = 54, DecimalPlaces = 1, Maximum = 10000, Minimum = -10000 };
            _numericY.ValueChanged += (sender, args) => ApplyPositionValues(false);
            var labelW = new Label { Text = "W", Location = new Point(164, 156), AutoSize = true };
            _numericWidth = new NumericUpDown { Location = new Point(182, 152), Width = 54, DecimalPlaces = 1, Maximum = 10000, Minimum = 0 };
            _numericWidth.ValueChanged += (sender, args) => ApplyPositionValues(true);
            var labelH = new Label { Text = "H", Location = new Point(10, 186), AutoSize = true };
            _numericHeight = new NumericUpDown { Location = new Point(28, 182), Width = 54, DecimalPlaces = 1, Maximum = 10000, Minimum = 0 };
            _numericHeight.ValueChanged += (sender, args) => ApplyPositionValues(true);

            _groupProperties.Controls.AddRange(new Control[]
            {
                labelFill, _buttonFillColor, labelOutline, _numericOutlineWidth, _buttonOutlineColor,
                labelLayer, _numericLayer, _checkEraser, _checkHidden,
                labelX, _numericX, labelY, _numericY, labelW, _numericWidth, labelH, _numericHeight,
            });

            // Text properties
            _groupText = new GroupBox
            {
                Text = _l.DrawTextTool,
                Location = new Point(6, 234),
                Size = new Size(284, 230),
                Enabled = false,
            };

            var labelText = new Label { Text = "Text", Location = new Point(10, 24), AutoSize = true };
            _textBoxText = new TextBox
            {
                Location = new Point(70, 20),
                Size = new Size(190, 48),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
            };
            _textBoxText.TextChanged += (sender, args) => ApplyTextValue();

            var labelFont = new Label { Text = "Font", Location = new Point(10, 78), AutoSize = true };
            _comboFont = new ComboBox { Location = new Point(70, 74), Width = 190, DropDownStyle = ComboBoxStyle.DropDown };
            _comboFont.SelectedIndexChanged += (sender, args) => ApplyFontValue();
            _comboFont.Leave += (sender, args) => ApplyFontValue();

            var labelSize = new Label { Text = "Size", Location = new Point(10, 108), AutoSize = true };
            _numericFontSize = new NumericUpDown { Location = new Point(70, 104), Width = 70, DecimalPlaces = 1, Maximum = 500, Minimum = 4 };
            _numericFontSize.ValueChanged += (sender, args) => ApplyFontSizeValue();
            _checkBold = new CheckBox { Text = "Bold", Location = new Point(150, 105), AutoSize = true };
            _checkBold.CheckedChanged += (sender, args) => ApplyBoldValue();
            _checkShrinkToFit = new CheckBox { Text = _l.DrawShrinkToFit, Location = new Point(70, 132), AutoSize = true };
            _checkShrinkToFit.CheckedChanged += (sender, args) => ApplyShrinkValue();

            var labelTextColor = new Label { Text = "Color", Location = new Point(10, 162), AutoSize = true };
            _buttonTextColor = new Button { Location = new Point(70, 158), Size = new Size(190, 23), FlatStyle = FlatStyle.Flat };
            _buttonTextColor.Click += (sender, args) => PickTextColor();

            _groupText.Controls.AddRange(new Control[]
            {
                labelText, _textBoxText, labelFont, _comboFont, labelSize, _numericFontSize,
                _checkBold, _checkShrinkToFit, labelTextColor, _buttonTextColor,
            });

            // Animation panel
            _groupAnimation = new GroupBox
            {
                Text = _l.DrawAnimation,
                Location = new Point(6, 470),
                Size = new Size(284, 190),
                Enabled = false,
            };

            var labelIn = new Label { Text = _l.DrawAnimationIn, Location = new Point(10, 24), AutoSize = true };
            _comboAnimIn = new ComboBox { Location = new Point(70, 20), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            _numericAnimInMs = new NumericUpDown { Location = new Point(198, 20), Width = 64, Maximum = 20000, Minimum = 0, Increment = 50 };
            _numericAnimInMs.ValueChanged += (sender, args) => ApplyAnimationFromControls();

            var labelOut = new Label { Text = _l.DrawAnimationOut, Location = new Point(10, 54), AutoSize = true };
            _comboAnimOut = new ComboBox { Location = new Point(70, 50), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            _numericAnimOutMs = new NumericUpDown { Location = new Point(198, 50), Width = 64, Maximum = 20000, Minimum = 0, Increment = 50 };
            _numericAnimOutMs.ValueChanged += (sender, args) => ApplyAnimationFromControls();

            var labelLoop = new Label { Text = _l.DrawAnimationLoop, Location = new Point(10, 84), AutoSize = true };
            _comboAnimLoop = new ComboBox { Location = new Point(70, 80), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            _numericAnimLoopMs = new NumericUpDown { Location = new Point(198, 80), Width = 64, Maximum = 20000, Minimum = 50, Increment = 50 };
            _numericAnimLoopMs.ValueChanged += (sender, args) => ApplyAnimationFromControls();

            _comboAnimIn.SelectedIndexChanged += (sender, args) => ApplyAnimationFromControls();
            _comboAnimOut.SelectedIndexChanged += (sender, args) => ApplyAnimationFromControls();
            _comboAnimLoop.SelectedIndexChanged += (sender, args) => ApplyAnimationFromControls();

            _buttonPlayAnimation = new Button { Text = _l.DrawAnimationPlay, Location = new Point(70, 112), Size = new Size(120, 24) };
            _buttonPlayAnimation.Click += (sender, args) => ToggleAnimationPlayback();

            _labelAnimHint = new Label
            {
                Text = _l.DrawAnimationLayerHint,
                Location = new Point(10, 140),
                Size = new Size(262, 42),
                AutoEllipsis = true,
            };

            _groupAnimation.Controls.AddRange(new Control[]
            {
                labelIn, _comboAnimIn, _numericAnimInMs,
                labelOut, _comboAnimOut, _numericAnimOutMs,
                labelLoop, _comboAnimLoop, _numericAnimLoopMs,
                _buttonPlayAnimation, _labelAnimHint,
            });

            // Background panel
            _groupBackground = new GroupBox
            {
                Text = _l.DrawBackgroundImage.TrimEnd('.'),
                Location = new Point(6, 666),
                Size = new Size(284, 130),
            };

            var labelOpacity = new Label { Text = _l.DrawBackgroundOpacity, Location = new Point(10, 24), AutoSize = true };
            _numericBackgroundOpacity = new NumericUpDown { Location = new Point(170, 20), Width = 92, DecimalPlaces = 2, Increment = 0.05m, Minimum = 0.05m, Maximum = 1m, Value = 0.6m };
            _numericBackgroundOpacity.ValueChanged += (sender, args) => ApplyBackgroundValues();
            _checkBackgroundStretch = new CheckBox { Text = _l.DrawBackgroundStretch, Location = new Point(10, 50), AutoSize = true };
            _checkBackgroundStretch.Checked = true;
            _checkBackgroundStretch.CheckedChanged += (sender, args) => ApplyBackgroundValues();
            _buttonBackgroundImage = new Button { Text = _l.DrawBackgroundImage.TrimEnd('.'), Location = new Point(10, 78), Size = new Size(125, 24) };
            _buttonBackgroundImage.Click += (sender, args) => PickBackgroundImage();
            _buttonBackgroundClear = new Button { Text = _l.DrawBackgroundNone, Location = new Point(145, 78), Size = new Size(120, 24) };
            _buttonBackgroundClear.Click += (sender, args) => ClearBackgroundImage();
            _groupBackground.Controls.AddRange(new Control[]
            {
                labelOpacity, _numericBackgroundOpacity, _checkBackgroundStretch, _buttonBackgroundImage, _buttonBackgroundClear,
            });

            // Canvas panel
            var groupCanvas = new GroupBox
            {
                Text = "Canvas",
                Location = new Point(6, 802),
                Size = new Size(284, 72),
            };
            var labelCanvasW = new Label { Text = "W", Location = new Point(10, 28), AutoSize = true };
            _numericCanvasWidth = new NumericUpDown { Location = new Point(30, 24), Width = 70, Maximum = 4096, Minimum = 125 };
            _numericCanvasWidth.ValueChanged += (sender, args) => ApplyCanvasSize();
            var labelCanvasH = new Label { Text = "H", Location = new Point(112, 28), AutoSize = true };
            _numericCanvasHeight = new NumericUpDown { Location = new Point(132, 24), Width = 70, Maximum = 4096, Minimum = 125 };
            _numericCanvasHeight.ValueChanged += (sender, args) => ApplyCanvasSize();
            groupCanvas.Controls.AddRange(new Control[] { labelCanvasW, _numericCanvasWidth, labelCanvasH, _numericCanvasHeight });

            PopulateAnimationCombos();

            _rightPanel.Controls.Add(_groupProperties);
            _rightPanel.Controls.Add(_groupText);
            _rightPanel.Controls.Add(_groupAnimation);
            _rightPanel.Controls.Add(_groupBackground);
            _rightPanel.Controls.Add(groupCanvas);
        }

        private void BuildBottomPanel()
        {
            _bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(8, 6, 8, 6) };
            _buttonOk = new Button
            {
                Text = LanguageSettings.Current.General.Ok,
                Size = new Size(86, 28),
                Dock = DockStyle.Right,
            };
            _buttonOk.Click += ButtonOkClick;
            _buttonCancel = new Button
            {
                Text = LanguageSettings.Current.General.Cancel,
                Size = new Size(86, 28),
                Dock = DockStyle.Right,
            };
            _buttonCancel.Click += (sender, args) => Close();
            _buttonCopyCode = new Button
            {
                Text = _l.DrawCopyToClipboard.Split('(')[0].Trim(),
                Size = new Size(150, 28),
                Dock = DockStyle.Left,
            };
            _buttonCopyCode.Click += (sender, args) => CopyCodeToClipboard();

            _bottomPanel.Controls.Add(_buttonCopyCode);
            _bottomPanel.Controls.Add(_buttonCancel);
            _bottomPanel.Controls.Add(_buttonOk);
        }

        private void BuildStatusStrip()
        {
            _statusStrip = new StatusStrip { Dock = DockStyle.Bottom };
            _labelStatusPosition = new ToolStripStatusLabel(_l.DrawPositionXY.Replace("{0}", "0").Replace("{1}", "0"));
            _labelStatusShapes = new ToolStripStatusLabel(string.Format(_l.DrawXShapes, 0));
            _labelStatusZoom = new ToolStripStatusLabel(_l.DrawZoom + " " + _l.DrawResetView);
            _statusStrip.Items.Add(_labelStatusPosition);
            _statusStrip.Items.Add(_labelStatusShapes);
            _statusStrip.Items.Add(_labelStatusZoom);
        }

        private void WireEvents()
        {
            _canvas.BeforeEdit += (sender, args) => SaveUndo();
            _canvas.DocumentChanged += (sender, args) =>
            {
                _dirty = true;
                RefreshTree();
                LoadProperties();
                UpdateStatus();
            };
            _canvas.SelectionChanged += (sender, args) =>
            {
                SyncTreeSelection();
                LoadProperties();
                UpdateStatus();
            };
            _canvas.PointerCanvasMoved += (sender, p) =>
            {
                _lastPointer = p;
                UpdateStatus();
            };
            _canvas.TextEditRequested += (sender, shape) => FocusTextBox();
            _canvas.ShapeCreated += (sender, shape) =>
            {
                if (shape != null && shape.TextFrame.HasValue)
                {
                    FocusTextBox();
                }
            };
            _canvas.ColorPicked += (sender, color) =>
            {
                _canvas.LayerColor = color;
                UpdateColorButton(_buttonFillColor, color);
            };

            KeyDown += AssaDrawKeyDown;
        }

        private void PopulateFontNames()
        {
            try
            {
                foreach (var family in FontFamily.Families.OrderBy(f => f.Name))
                {
                    _fontNames.Add(family.Name);
                }
            }
            catch
            {
                // ignore font enumeration errors
            }

            if (_fontNames.Count == 0)
            {
                _fontNames.Add("Arial");
            }

            _comboFont.Items.AddRange(_fontNames.Cast<object>().ToArray());
        }

        private void PopulateShapeLibrary()
        {
            _libraryItems.Clear();
            _libraryItems.AddRange(ShapeLibrary.BuiltIn);

            var categories = new Dictionary<string, string>();
            foreach (var item in _libraryItems)
            {
                if (!categories.ContainsKey(item.Category))
                {
                    categories[item.Category] = GetLanguageString(item.Category);
                }
            }

            foreach (var category in categories)
            {
                _comboCategory.Items.Add(new CategoryItem(category.Key, category.Value));
            }

            if (_comboCategory.Items.Count > 0)
            {
                _comboCategory.SelectedIndex = 0;
            }
        }

        private void PopulateShapesForCategory()
        {
            var selected = _comboCategory.SelectedItem as CategoryItem;
            _listShapes.BeginUpdate();
            _listShapes.Items.Clear();
            if (selected != null)
            {
                foreach (var item in _libraryItems.Where(i => i.Category == selected.Key))
                {
                    _listShapes.Items.Add(new ShapeListItem(item, GetLanguageString(item.Name)));
                }
            }

            _listShapes.EndUpdate();
            if (_listShapes.Items.Count > 0)
            {
                _listShapes.SelectedIndex = 0;
            }
        }

        private string GetLanguageString(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            var property = typeof(LanguageStructure.AssaDrawLanguage).GetProperty(key, BindingFlags.Instance | BindingFlags.Public);
            var value = property == null ? null : property.GetValue(_l, null) as string;
            if (!string.IsNullOrEmpty(value))
            {
                return value;
            }

            // Humanize an unknown key as fallback.
            var text = key;
            if (text.StartsWith("DrawShape", StringComparison.Ordinal))
            {
                text = text.Substring("DrawShape".Length);
            }
            else if (text.StartsWith("DrawClipArt", StringComparison.Ordinal))
            {
                text = text.Substring("DrawClipArt".Length);
            }
            else if (text.StartsWith("DrawCategory", StringComparison.Ordinal))
            {
                text = text.Substring("DrawCategory".Length);
            }

            var sb = new StringBuilder();
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(text[i - 1]))
                {
                    sb.Append(' ');
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private void PopulateAnimationCombos()
        {
            var none = LanguageSettings.Current.General.None;
            _comboAnimIn.Items.Add(new EnumItem(DrawAnimationEffect.None, none));
            _comboAnimIn.Items.Add(new EnumItem(DrawAnimationEffect.Fade, _l.DrawAnimationFade));
            _comboAnimIn.Items.Add(new EnumItem(DrawAnimationEffect.Pop, _l.DrawAnimationPop));
            _comboAnimIn.Items.Add(new EnumItem(DrawAnimationEffect.Zoom, _l.DrawAnimationZoom));
            _comboAnimIn.Items.Add(new EnumItem(DrawAnimationEffect.Spin, _l.DrawAnimationSpin));
            _comboAnimIn.Items.Add(new EnumItem(DrawAnimationEffect.Left, _l.DrawAnimationFromLeft));
            _comboAnimIn.Items.Add(new EnumItem(DrawAnimationEffect.Right, _l.DrawAnimationFromRight));
            _comboAnimIn.Items.Add(new EnumItem(DrawAnimationEffect.Top, _l.DrawAnimationFromTop));
            _comboAnimIn.Items.Add(new EnumItem(DrawAnimationEffect.Bottom, _l.DrawAnimationFromBottom));

            _comboAnimOut.Items.Add(new EnumItem(DrawAnimationEffect.None, none));
            _comboAnimOut.Items.Add(new EnumItem(DrawAnimationEffect.Fade, _l.DrawAnimationFade));
            _comboAnimOut.Items.Add(new EnumItem(DrawAnimationEffect.Pop, _l.DrawAnimationPop));
            _comboAnimOut.Items.Add(new EnumItem(DrawAnimationEffect.Zoom, _l.DrawAnimationZoom));
            _comboAnimOut.Items.Add(new EnumItem(DrawAnimationEffect.Spin, _l.DrawAnimationSpin));
            _comboAnimOut.Items.Add(new EnumItem(DrawAnimationEffect.Left, _l.DrawAnimationToLeft));
            _comboAnimOut.Items.Add(new EnumItem(DrawAnimationEffect.Right, _l.DrawAnimationToRight));
            _comboAnimOut.Items.Add(new EnumItem(DrawAnimationEffect.Top, _l.DrawAnimationToTop));
            _comboAnimOut.Items.Add(new EnumItem(DrawAnimationEffect.Bottom, _l.DrawAnimationToBottom));

            _comboAnimLoop.Items.Add(new EnumItem(DrawLoopEffect.None, none));
            _comboAnimLoop.Items.Add(new EnumItem(DrawLoopEffect.Spin, _l.DrawAnimationSpin));
            _comboAnimLoop.Items.Add(new EnumItem(DrawLoopEffect.Pulse, _l.DrawAnimationPulse));
            _comboAnimLoop.Items.Add(new EnumItem(DrawLoopEffect.Blink, _l.DrawAnimationBlink));
            _comboAnimLoop.Items.Add(new EnumItem(DrawLoopEffect.Bounce, _l.DrawAnimationBounce));
            _comboAnimLoop.Items.Add(new EnumItem(DrawLoopEffect.Shake, _l.DrawAnimationShake));
            _comboAnimLoop.Items.Add(new EnumItem(DrawLoopEffect.ShakeHorizontal, _l.DrawAnimationShakeHorizontal));
            _comboAnimLoop.Items.Add(new EnumItem(DrawLoopEffect.Swing, _l.DrawAnimationSwing));
            _comboAnimLoop.Items.Add(new EnumItem(DrawLoopEffect.Flip, _l.DrawAnimationFlip));

            _comboAnimIn.SelectedIndex = 0;
            _comboAnimOut.SelectedIndex = 0;
            _comboAnimLoop.SelectedIndex = 0;
        }

        private static void SelectComboValue(ComboBox combo, object value)
        {
            for (var i = 0; i < combo.Items.Count; i++)
            {
                var item = combo.Items[i] as EnumItem;
                if (item != null && item.Value.Equals(value))
                {
                    combo.SelectedIndex = i;
                    return;
                }
            }

            if (combo.Items.Count > 0)
            {
                combo.SelectedIndex = 0;
            }
        }

        private static T GetComboValue<T>(ComboBox combo, T fallback)
        {
            var item = combo.SelectedItem as EnumItem;
            if (item != null && item.Value is T)
            {
                return (T)item.Value;
            }

            return fallback;
        }

        private void UpdateCanvasValues()
        {
            _updating = true;
            try
            {
                _numericCanvasWidth.Value = _document.CanvasWidth;
                _numericCanvasHeight.Value = _document.CanvasHeight;
                _numericBackgroundOpacity.Value = (decimal)Math.Max(0.05, Math.Min(1.0, _canvas.BackgroundOpacity));
                _checkBackgroundStretch.Checked = _canvas.BackgroundStretch;
            }
            finally
            {
                _updating = false;
            }
        }

        private void SetTool(DrawingTool tool)
        {
            if (tool == DrawingTool.Shape && _canvas.InsertShapeItem == null && _listShapes.Items.Count > 0)
            {
                _listShapes.SelectedIndex = 0;
            }

            _canvas.CurrentTool = tool;
            _canvas.Cursor = tool == DrawingTool.Select ? Cursors.Default : Cursors.Cross;
            foreach (var pair in _toolButtons)
            {
                pair.Value.Checked = pair.Key == tool;
            }
        }

        private void ToggleGrid()
        {
            _canvas.ToggleGrid();
            _buttonGrid.Checked = _canvas.ShowGrid;
        }

        private void AddNewLayer()
        {
            var layer = GetMaxLayer() + 1;
            _canvas.CurrentLayer = layer;
            _canvas.LayerColor = _canvas.LayerColor;
            UpdateStatus();
        }

        private int GetMaxLayer()
        {
            var max = -1;
            foreach (var shape in _document.Shapes)
            {
                if (shape.Layer > max)
                {
                    max = shape.Layer;
                }
            }

            return max;
        }

        private void RefreshTree()
        {
            _updatingTree = true;
            try
            {
                var selected = new HashSet<DrawShape>(_canvas.SelectedShapes);
                var expandedLayers = new HashSet<int>();
                foreach (TreeNode node in _treeShapes.Nodes)
                {
                    var tag = node.Tag as LayerTag;
                    if (tag != null && node.IsExpanded)
                    {
                        expandedLayers.Add(tag.Layer);
                    }
                }

                _treeShapes.BeginUpdate();
                _treeShapes.Nodes.Clear();
                foreach (var layerGroup in _document.Shapes.GroupBy(s => s.Layer).OrderBy(g => g.Key))
                {
                    var layerNode = new TreeNode(string.Format(_l.DrawLayerX, layerGroup.Key))
                    {
                        Tag = new LayerTag(layerGroup.Key),
                        NodeFont = new Font(_treeShapes.Font, FontStyle.Bold),
                    };
                    var number = 0;
                    foreach (var shape in layerGroup)
                    {
                        number++;
                        var node = new TreeNode(GetShapeNodeText(shape, number)) { Tag = shape };
                        if (shape.Hidden)
                        {
                            node.ForeColor = SystemColors.GrayText;
                        }

                        layerNode.Nodes.Add(node);
                    }

                    _treeShapes.Nodes.Add(layerNode);
                    layerNode.Expand();
                }

                _treeShapes.EndUpdate();
            }
            finally
            {
                _updatingTree = false;
            }

            SyncTreeSelection();
        }

        private string GetShapeNodeText(DrawShape shape, int shapeNumber)
        {
            var text = (shape.Text ?? string.Empty).Replace("\r", string.Empty).Replace("\n", " ").Trim();
            if (text.Length > 24)
            {
                text = text.Substring(0, 24) + "...";
            }

            if (shape.IsTextBox)
            {
                return text.Length > 0 ? _l.DrawTextBox + ": " + text : _l.DrawTextBox;
            }

            var name = string.Format(shape.IsEraser ? _l.DrawShapeXErase : _l.DrawShapeXDraw, shapeNumber);
            if (text.Length > 0 && !shape.IsEraser)
            {
                name += ": " + text;
            }

            if (shape.GroupId != 0)
            {
                name += " [" + string.Format(_l.DrawGroupX, shape.GroupId) + "]";
            }

            if (shape.Hidden)
            {
                name += " (" + _l.DrawHideShape + ")";
            }

            return name;
        }

        private void SyncTreeSelection()
        {
            if (_updatingTree)
            {
                return;
            }

            _updatingTree = true;
            try
            {
                TreeNode first = null;
                foreach (TreeNode layerNode in _treeShapes.Nodes)
                {
                    foreach (TreeNode shapeNode in layerNode.Nodes)
                    {
                        var shape = shapeNode.Tag as DrawShape;
                        shapeNode.BackColor = shape != null && _canvas.SelectedShapes.Contains(shape) ? SystemColors.Highlight : Color.Empty;
                        shapeNode.ForeColor = shape != null && _canvas.SelectedShapes.Contains(shape) ? SystemColors.HighlightText : (shape != null && shape.Hidden ? SystemColors.GrayText : SystemColors.WindowText);
                        if (first == null && shape != null && _canvas.SelectedShapes.Contains(shape))
                        {
                            first = shapeNode;
                        }
                    }
                }

                if (first != null)
                {
                    _treeShapes.SelectedNode = first;
                }
                else
                {
                    _treeShapes.SelectedNode = null;
                }
            }
            finally
            {
                _updatingTree = false;
            }
        }

        private void TreeShapesAfterSelect(object sender, TreeViewEventArgs e)
        {
            if (_updatingTree || e.Node == null)
            {
                return;
            }

            var shape = e.Node.Tag as DrawShape;
            if (shape != null)
            {
                if (shape.GroupId != 0)
                {
                    _canvas.SelectShapes(_document.Shapes.Where(s => s.GroupId == shape.GroupId && !s.Hidden));
                }
                else
                {
                    _canvas.SelectShapes(new[] { shape });
                }

                return;
            }

            var layerTag = e.Node.Tag as LayerTag;
            if (layerTag != null)
            {
                _canvas.CurrentLayer = layerTag.Layer;
                _canvas.SelectShapes(_document.Shapes.Where(s => s.Layer == layerTag.Layer && !s.Hidden));
            }
        }

        private void LoadProperties()
        {
            _updating = true;
            try
            {
                var shape = _canvas.SelectedShape;
                var targets = _canvas.SelectedShapes;
                _groupProperties.Enabled = shape != null;
                var hasTextShape = targets.Any(s => s.HasText || s.IsTextBox);
                _groupText.Enabled = shape != null;
                _groupAnimation.Enabled = shape != null;

                if (shape == null)
                {
                    return;
                }

                UpdateColorButton(_buttonFillColor, shape.ForeColor);
                _numericOutlineWidth.Value = ClampNumeric(_numericOutlineWidth, (decimal)shape.OutlineWidth);
                UpdateColorButton(_buttonOutlineColor, shape.OutlineColor);
                _numericLayer.Value = ClampNumeric(_numericLayer, shape.Layer);
                _checkEraser.Checked = shape.IsEraser;
                _checkHidden.Checked = shape.Hidden;

                var bounds = shape.GetBounds();
                _numericX.Value = ClampNumeric(_numericX, (decimal)Math.Round(bounds.Left, 1));
                _numericY.Value = ClampNumeric(_numericY, (decimal)Math.Round(bounds.Top, 1));
                _numericWidth.Value = ClampNumeric(_numericWidth, (decimal)Math.Round(bounds.Right - bounds.Left, 1));
                _numericHeight.Value = ClampNumeric(_numericHeight, (decimal)Math.Round(bounds.Bottom - bounds.Top, 1));

                _textBoxText.Text = shape.Text ?? string.Empty;
                if (_comboFont.Items.Contains(shape.FontName))
                {
                    _comboFont.SelectedItem = shape.FontName;
                }
                else
                {
                    _comboFont.Text = shape.FontName ?? "Arial";
                }

                _numericFontSize.Value = ClampNumeric(_numericFontSize, (decimal)shape.FontSize);
                _checkBold.Checked = shape.FontBold;
                _checkShrinkToFit.Checked = shape.ShrinkToFit;
                UpdateColorButton(_buttonTextColor, shape.TextColor);

                // Load layer animation (one animation per layer/line).
                var animation = _document.GetLayerAnimation(shape.Layer);
                if (animation == null)
                {
                    SelectComboValue(_comboAnimIn, DrawAnimationEffect.None);
                    SelectComboValue(_comboAnimOut, DrawAnimationEffect.None);
                    SelectComboValue(_comboAnimLoop, DrawLoopEffect.None);
                    _numericAnimInMs.Value = DrawAnimation.DefaultDurationMs;
                    _numericAnimOutMs.Value = DrawAnimation.DefaultDurationMs;
                    _numericAnimLoopMs.Value = DrawAnimation.DefaultLoopMs;
                }
                else
                {
                    SelectComboValue(_comboAnimIn, animation.In);
                    SelectComboValue(_comboAnimOut, animation.Out);
                    SelectComboValue(_comboAnimLoop, animation.Loop);
                    _numericAnimInMs.Value = ClampNumeric(_numericAnimInMs, animation.InMs);
                    _numericAnimOutMs.Value = ClampNumeric(_numericAnimOutMs, animation.OutMs);
                    _numericAnimLoopMs.Value = ClampNumeric(_numericAnimLoopMs, animation.LoopMs);
                }
            }
            finally
            {
                _updating = false;
            }
        }

        private static decimal ClampNumeric(NumericUpDown control, decimal value)
        {
            if (value < control.Minimum)
            {
                return control.Minimum;
            }

            if (value > control.Maximum)
            {
                return control.Maximum;
            }

            return value;
        }

        private static void UpdateColorButton(Button button, Color color)
        {
            button.BackColor = Color.FromArgb(255, color.R, color.G, color.B);
            button.ForeColor = (color.R * 299 + color.G * 587 + color.B * 114) > 140000 ? Color.Black : Color.White;
            var text = string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
            if (color.A < 255)
            {
                text += string.Format(CultureInfo.InvariantCulture, " A{0:X2}", color.A);
            }

            button.Text = text;
        }

        private Color ChooseColor(Color current, bool showAlpha)
        {
            using (var chooser = new ColorChooser { Color = current, ShowAlpha = showAlpha })
            {
                if (chooser.ShowDialog(this) != DialogResult.OK)
                {
                    return current;
                }

                var chosen = chooser.Color;
                if (!showAlpha)
                {
                    chosen = Color.FromArgb(255, chosen.R, chosen.G, chosen.B);
                }

                return chosen;
            }
        }

        private void PickShapeColor(bool fill)
        {
            var shape = _canvas.SelectedShape;
            if (shape == null)
            {
                return;
            }

            var chosen = ChooseColor(fill ? shape.ForeColor : shape.OutlineColor, fill);
            if (fill)
            {
                ApplyToSelected("fill", s => s.ForeColor = chosen);
                UpdateColorButton(_buttonFillColor, chosen);
            }
            else
            {
                ApplyToSelected("outline-color", s => s.OutlineColor = chosen);
                UpdateColorButton(_buttonOutlineColor, chosen);
            }
        }

        private void PickTextColor()
        {
            var shape = _canvas.SelectedShape;
            if (shape == null)
            {
                return;
            }

            var chosen = ChooseColor(shape.TextColor, true);
            ApplyToSelected("text-color", s => s.TextColor = chosen);
            UpdateColorButton(_buttonTextColor, chosen);
        }

        private void ApplyOutlineWidth()
        {
            if (_updating)
            {
                return;
            }

            var value = (float)_numericOutlineWidth.Value;
            ApplyToSelected("outline-width", s => s.OutlineWidth = value);
        }

        private void ApplyLayerNumber()
        {
            if (_updating)
            {
                return;
            }

            var value = (int)_numericLayer.Value;
            ApplyToSelected("layer", s => s.Layer = value);
            _canvas.CurrentLayer = value;
            RefreshTree();
        }

        private void ApplyEraserFlag()
        {
            if (_updating)
            {
                return;
            }

            var value = _checkEraser.Checked;
            ApplyToSelected("eraser", s => s.IsEraser = value);
            RefreshTree();
        }

        private void ApplyHiddenFlag()
        {
            if (_updating)
            {
                return;
            }

            var value = _checkHidden.Checked;
            ApplyToSelected("hidden", s => s.Hidden = value);
            RefreshTree();
        }

        private void ApplyPositionValues(bool size)
        {
            if (_updating)
            {
                return;
            }

            var shape = _canvas.SelectedShape;
            if (shape == null)
            {
                return;
            }

            var bounds = shape.GetBounds();
            var width = bounds.Right - bounds.Left;
            var height = bounds.Bottom - bounds.Top;
            var newLeft = (float)_numericX.Value;
            var newTop = (float)_numericY.Value;
            var newWidth = (float)_numericWidth.Value;
            var newHeight = (float)_numericHeight.Value;
            if (width < 0.01f || height < 0.01f)
            {
                return;
            }

            var scaleX = newWidth / width;
            var scaleY = newHeight / height;
            if (scaleX <= 0.001f || scaleY <= 0.001f)
            {
                return;
            }

            SaveUndoCoalesced(size ? "bounds-size" : "bounds-pos");
            var hadTextFrame = shape.TextFrame.HasValue;
            var oldFrame = shape.GetTextFrame();
            var map = new Func<float, float, (float X, float Y)>((x, y) =>
            {
                var nx = newLeft + (x - bounds.Left) * scaleX;
                var ny = newTop + (y - bounds.Top) * scaleY;
                return (nx, ny);
            });
            foreach (var point in shape.Points)
            {
                var mapped = map(point.X, point.Y);
                point.X = mapped.X;
                point.Y = mapped.Y;
            }

            if (hadTextFrame || shape.HasText)
            {
                var center = map(oldFrame.CenterX, oldFrame.CenterY);
                shape.TextFrame = new DrawTextFrame(center.X, center.Y, oldFrame.Width * scaleX, oldFrame.Height * scaleY, oldFrame.Angle);
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            LoadProperties();
        }

        private DrawAnimation CreateAnimationFromControls()
        {
            var inEffect = GetComboValue(_comboAnimIn, DrawAnimationEffect.None);
            var outEffect = GetComboValue(_comboAnimOut, DrawAnimationEffect.None);
            var loopEffect = GetComboValue(_comboAnimLoop, DrawLoopEffect.None);
            var animation = new DrawAnimation
            {
                In = inEffect,
                InMs = (int)_numericAnimInMs.Value,
                Out = outEffect,
                OutMs = (int)_numericAnimOutMs.Value,
                Loop = loopEffect,
                LoopMs = Math.Max(50, (int)_numericAnimLoopMs.Value),
            };
            return animation.IsNone ? null : animation;
        }

        private void ApplyAnimationFromControls()
        {
            if (_updating)
            {
                return;
            }

            var shape = _canvas.SelectedShape;
            if (shape == null)
            {
                return;
            }

            var animation = CreateAnimationFromControls();
            SaveUndoCoalesced("animation");
            foreach (var s in _document.Shapes.Where(x => x.Layer == shape.Layer))
            {
                s.Animation = animation == null ? null : animation.Clone();
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
        }

        private void ApplyTextValue()
        {
            if (_updating)
            {
                return;
            }

            var text = _textBoxText.Text;
            ApplyToSelected("text", s => s.Text = text);
            RefreshTree();
        }

        private void ApplyFontValue()
        {
            if (_updating)
            {
                return;
            }

            var font = _comboFont.Text;
            if (string.IsNullOrWhiteSpace(font))
            {
                return;
            }

            ApplyToSelected("font", s => s.FontName = font);
        }

        private void ApplyFontSizeValue()
        {
            if (_updating)
            {
                return;
            }

            var size = (float)_numericFontSize.Value;
            ApplyToSelected("font-size", s => s.FontSize = size);
        }

        private void ApplyBoldValue()
        {
            if (_updating)
            {
                return;
            }

            var bold = _checkBold.Checked;
            ApplyToSelected("bold", s => s.FontBold = bold);
        }

        private void ApplyShrinkValue()
        {
            if (_updating)
            {
                return;
            }

            var shrink = _checkShrinkToFit.Checked;
            ApplyToSelected("shrink", s => s.ShrinkToFit = shrink);
        }

        private void ApplyToSelected(string undoKey, Action<DrawShape> action)
        {
            var targets = _canvas.SelectedShapes.ToList();
            if (targets.Count == 0)
            {
                return;
            }

            SaveUndoCoalesced(undoKey);
            foreach (var shape in targets)
            {
                action(shape);
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            UpdateStatus();
        }

        private void ApplyCanvasSize()
        {
            if (_updating)
            {
                return;
            }

            var width = (int)_numericCanvasWidth.Value;
            var height = (int)_numericCanvasHeight.Value;
            _document.CanvasWidth = width;
            _document.CanvasHeight = height;
            _canvas.CanvasWidth = width;
            _canvas.CanvasHeight = height;
            _document.LineDurationMs = LineDurationMs;
            _canvas.LineDurationMs = LineDurationMs;
            _canvas.ResetView();
            _dirty = true;
        }

        private void ApplyBackgroundValues()
        {
            if (_updating)
            {
                return;
            }

            _canvas.BackgroundOpacity = (double)_numericBackgroundOpacity.Value;
            _canvas.BackgroundStretch = _checkBackgroundStretch.Checked;
            _canvas.InvalidateCanvas();
        }

        private void PickBackgroundImage()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    using (var stream = File.OpenRead(dialog.FileName))
                    using (var image = Image.FromStream(stream))
                    {
                        _backgroundImage = new Bitmap(image);
                    }

                    _canvas.BackgroundImage = _backgroundImage;
                    _canvas.BackgroundOpacity = (double)_numericBackgroundOpacity.Value;
                    _canvas.BackgroundStretch = _checkBackgroundStretch.Checked;
                    _canvas.InvalidateCanvas();
                }
                catch (Exception exception)
                {
                    MessageBox.Show(this, exception.Message, LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void ClearBackgroundImage()
        {
            _canvas.BackgroundImage = null;
            _canvas.InvalidateCanvas();
        }

        private void ToggleHideSelection()
        {
            var targets = _canvas.SelectedShapes.ToList();
            if (targets.Count == 0)
            {
                return;
            }

            SaveUndo();
            var hide = !targets.All(s => s.Hidden);
            foreach (var shape in targets)
            {
                shape.Hidden = hide;
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
        }

        private void DuplicateSelection()
        {
            var targets = _canvas.SelectedShapes.ToList();
            if (targets.Count == 0)
            {
                return;
            }

            SaveUndo();
            var groupMap = new Dictionary<int, int>();
            var maxLayer = GetMaxLayer();
            var copies = new List<DrawShape>();
            foreach (var source in targets)
            {
                var copy = source.Clone();
                copy.Offset(20, 20);
                if (source.GroupId != 0)
                {
                    int newGroup;
                    if (!groupMap.TryGetValue(source.GroupId, out newGroup))
                    {
                        newGroup = NextGroupId();
                        groupMap[source.GroupId] = newGroup;
                    }

                    copy.GroupId = newGroup;
                }

                _document.Shapes.Add(copy);
                copies.Add(copy);
            }

            var unused = maxLayer;
            _dirty = true;
            _canvas.SelectShapes(copies);
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
        }

        private int NextGroupId()
        {
            return _document.NextGroupId();
        }

        private void GroupSelection()
        {
            var targets = _canvas.SelectedShapes.Where(s => !s.Hidden).ToList();
            if (targets.Count < 2)
            {
                return;
            }

            SaveUndo();
            var groupId = NextGroupId();
            foreach (var shape in targets)
            {
                shape.GroupId = groupId;
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
        }

        private void UngroupSelection()
        {
            var targets = _canvas.SelectedShapes.ToList();
            if (targets.Count == 0)
            {
                return;
            }

            SaveUndo();
            foreach (var shape in targets)
            {
                shape.GroupId = 0;
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
        }

        private void FlipSelection(bool horizontal)
        {
            var targets = _canvas.SelectedShapes.Where(s => !s.Hidden && s.Points.Count > 0).ToList();
            if (targets.Count == 0)
            {
                return;
            }

            SaveUndo();
            var bounds = DrawShape.GetBounds(targets);
            foreach (var shape in targets)
            {
                if (horizontal)
                {
                    shape.FlipHorizontal(bounds.Left, bounds.Right);
                }
                else
                {
                    shape.FlipVertical(bounds.Top, bounds.Bottom);
                }
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            LoadProperties();
            RefreshTree();
        }

        private void RotateSelection(float degrees)
        {
            var targets = _canvas.SelectedShapes.Where(s => !s.Hidden && s.Points.Count > 0).ToList();
            if (targets.Count == 0)
            {
                return;
            }

            SaveUndo();
            var bounds = DrawShape.GetBounds(targets);
            var cx = (bounds.Left + bounds.Right) / 2f;
            var cy = (bounds.Top + bounds.Bottom) / 2f;
            foreach (var shape in targets)
            {
                shape.Rotate(degrees, cx, cy);
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            LoadProperties();
            RefreshTree();
        }

        private UndoState CaptureUndoState()
        {
            var state = new UndoState
            {
                Shapes = _document.Shapes.Select(s => s.Clone()).ToList(),
                SelectedIndices = new List<int>(),
            };
            foreach (var selected in _canvas.SelectedShapes)
            {
                var index = _document.Shapes.IndexOf(selected);
                if (index >= 0)
                {
                    state.SelectedIndices.Add(index);
                }
            }

            return state;
        }

        private void SaveUndo()
        {
            SaveUndoInternal(null);
        }

        private void SaveUndoCoalesced(string key)
        {
            SaveUndoInternal(key);
        }

        private void SaveUndoInternal(string coalesceKey)
        {
            var now = DateTime.UtcNow;
            if (coalesceKey != null && coalesceKey == _lastUndoKey && (now - _lastUndoTime).TotalMilliseconds < 800 && _undoStack.Count > 0)
            {
                _lastUndoTime = now;
                return;
            }

            _lastUndoKey = coalesceKey;
            _lastUndoTime = now;
            _undoStack.Add(CaptureUndoState());
            if (_undoStack.Count > 100)
            {
                _undoStack.RemoveAt(0);
            }

            _redoStack.Clear();
            UpdateUndoButtons();
            _dirty = true;
        }

        private void ApplyUndoState(UndoState state)
        {
            _document.Shapes.Clear();
            foreach (var shape in state.Shapes)
            {
                _document.Shapes.Add(shape.Clone());
            }

            _canvas.ResetInteraction();
            var selected = new List<DrawShape>();
            foreach (var index in state.SelectedIndices)
            {
                if (index >= 0 && index < _document.Shapes.Count)
                {
                    selected.Add(_document.Shapes[index]);
                }
            }

            _canvas.SelectShapes(selected);
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void Undo()
        {
            if (_undoStack.Count == 0)
            {
                return;
            }

            _redoStack.Add(CaptureUndoState());
            var state = _undoStack[_undoStack.Count - 1];
            _undoStack.RemoveAt(_undoStack.Count - 1);
            _lastUndoKey = null;
            ApplyUndoState(state);
            UpdateUndoButtons();
            _dirty = true;
        }

        private void Redo()
        {
            if (_redoStack.Count == 0)
            {
                return;
            }

            _undoStack.Add(CaptureUndoState());
            var state = _redoStack[_redoStack.Count - 1];
            _redoStack.RemoveAt(_redoStack.Count - 1);
            _lastUndoKey = null;
            ApplyUndoState(state);
            UpdateUndoButtons();
            _dirty = true;
        }

        private void UpdateUndoButtons()
        {
            if (_buttonUndo != null)
            {
                _buttonUndo.Enabled = _undoStack.Count > 0;
            }

            if (_buttonRedo != null)
            {
                _buttonRedo.Enabled = _redoStack.Count > 0;
            }

            if (_menuItemUndo != null)
            {
                _menuItemUndo.Enabled = _undoStack.Count > 0;
            }

            if (_menuItemRedo != null)
            {
                _menuItemRedo.Enabled = _redoStack.Count > 0;
            }
        }

        private void NewDocument()
        {
            if (_document.Shapes.Count > 0)
            {
                var result = MessageBox.Show(this, _l.DrawClearAll, _l.AssaDraw, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (result != DialogResult.Yes)
                {
                    return;
                }
            }

            StopAnimation();
            _document.Shapes.Clear();
            _currentFileName = null;
            _undoStack.Clear();
            _redoStack.Clear();
            _canvas.ResetInteraction();
            _canvas.InvalidateCanvas();
            _dirty = false;
            RefreshTree();
            LoadProperties();
            UpdateUndoButtons();
            UpdateStatus();
        }

        private void OpenDocument()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = _l.DrawDrawingFiles + "|*.assadraw|" + _l.DrawAssFiles + "|*.ass";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    var text = File.ReadAllText(dialog.FileName);
                    _document.LoadFromText(text, dialog.FileName, _measurer);
                    _currentFileName = dialog.FileName;
                    _document.LineDurationMs = LineDurationMs;
                    _canvas.CanvasWidth = _document.CanvasWidth;
                    _canvas.CanvasHeight = _document.CanvasHeight;
                    _canvas.ResetInteraction();
                    _canvas.ResetView();
                    _canvas.InvalidateCanvas();
                    _undoStack.Clear();
                    _redoStack.Clear();
                    _dirty = false;
                    UpdateCanvasValues();
                    RefreshTree();
                    LoadProperties();
                    UpdateUndoButtons();
                    UpdateStatus();
                }
                catch (Exception exception)
                {
                    MessageBox.Show(this, exception.Message, LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void SaveDocument()
        {
            if (_document.Shapes.Count == 0)
            {
                return;
            }

            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = _l.DrawDrawingFiles + "|*.assadraw";
                dialog.FileName = string.IsNullOrEmpty(_currentFileName) ? "untitled.assadraw" : Path.GetFileName(_currentFileName);
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    var text = _document.GenerateAssaDrawText(_measurer);
                    File.WriteAllText(dialog.FileName, text);
                    _currentFileName = dialog.FileName;
                }
                catch (Exception exception)
                {
                    MessageBox.Show(this, exception.Message, LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void ImportSvg()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = _l.DrawSvgImages + "|*.svg";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    var text = File.ReadAllText(dialog.FileName);
                    SaveUndo();
                    if (!_document.ImportSvgText(text))
                    {
                        MessageBox.Show(this, _l.DrawSvgNoShapes, _l.DrawImportSvg.TrimEnd('.'), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        _undoStack.RemoveAt(_undoStack.Count - 1);
                        UpdateUndoButtons();
                        return;
                    }

                    _canvas.ResetInteraction();
                    _canvas.SelectShapes(_document.Shapes.Where(s => s.GroupId != 0 && s.GroupId == _document.Shapes.Max(x => x.GroupId)));
                    _canvas.InvalidateCanvas();
                    _dirty = true;
                    RefreshTree();
                    LoadProperties();
                    UpdateStatus();
                }
                catch (Exception exception)
                {
                    MessageBox.Show(this, exception.Message, LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void CopyCodeToClipboard()
        {
            var code = _document.GenerateAssaCode();
            if (!string.IsNullOrEmpty(code))
            {
                Clipboard.SetText(code);
                _labelStatusPosition.Text = "Copied";
            }
        }

        private void ToggleAnimationPlayback()
        {
            if (_animationPlaying)
            {
                StopAnimation();
                return;
            }

            _animationPlaying = true;
            _animationClock.Restart();
            _animationTimer.Start();
            _buttonPlayAnimation.Text = _l.DrawAnimationStop;
            _buttonPlayToolbar.Text = _l.DrawAnimationStop;
            _canvas.AnimationTime = 0;
            _canvas.InvalidateCanvas();
        }

        private void StopAnimation()
        {
            _animationPlaying = false;
            _animationTimer.Stop();
            _animationClock.Stop();
            _canvas.AnimationTime = null;
            if (_buttonPlayAnimation != null)
            {
                _buttonPlayAnimation.Text = _l.DrawAnimationPlay;
            }

            if (_buttonPlayToolbar != null)
            {
                _buttonPlayToolbar.Text = _l.DrawAnimationPlay;
            }

            if (_canvas != null)
            {
                _canvas.InvalidateCanvas();
            }
        }

        private void AnimationTimerTick(object sender, EventArgs e)
        {
            if (!_animationPlaying)
            {
                return;
            }

            var duration = Math.Max(1, LineDurationMs);
            var time = _animationClock.ElapsedMilliseconds % (duration + 400);
            _canvas.AnimationTime = Math.Min(duration, time);
            _canvas.InvalidateCanvas();
        }

        private void ButtonOkClick(object sender, EventArgs e)
        {
            StopAnimation();
            try
            {
                if (!string.IsNullOrEmpty(_mainHeader))
                {
                    _document.Header = _mainHeader;
                }

                var subtitle = _document.GenerateSubtitle(_measurer, includeAll: true);
                UpdatedSubtitle = subtitle;

                var codeDocument = new AssaDrawDocument
                {
                    CanvasWidth = _document.CanvasWidth,
                    CanvasHeight = _document.CanvasHeight,
                    LineDurationMs = LineDurationMs,
                    Header = _document.Header,
                };
                codeDocument.Shapes.AddRange(_document.Shapes.Select(s => s.Clone()));
                AssaDrawingCode = codeDocument.GenerateAssaCode();
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CloseForm()
        {
            StopAnimation();
            Close();
        }

        private void FocusTextBox()
        {
            if (_groupText.Enabled)
            {
                BeginInvoke(new Action(() =>
                {
                    _textBoxText.Focus();
                    _textBoxText.SelectAll();
                }));
            }
        }

        private void UpdateStatus()
        {
            if (_labelStatusPosition == null)
            {
                return;
            }

            _labelStatusPosition.Text = FormattableString.Invariant($"{string.Format(_l.DrawPositionXY, (int)Math.Round(_lastPointer.X), (int)Math.Round(_lastPointer.Y))}");
            _labelStatusShapes.Text = string.Format(_l.DrawXShapes, _document.Shapes.Count) +
                (_canvas.SelectedShapes.Count > 0 ? " - " + _canvas.SelectedShapes.Count + " " + _l.DrawSelectedShape : string.Empty);
            _labelStatusZoom.Text = _l.DrawZoom + " " + FormattableString.Invariant($"{_canvas.ZoomPercent:0}%");
        }

        private void AssaDrawKeyDown(object sender, KeyEventArgs e)
        {
            var typing = ActiveControl is TextBoxBase || ActiveControl is NumericUpDown || ActiveControl is ComboBox;
            if (typing)
            {
                return;
            }

            if (e.KeyCode == Keys.Escape)
            {
                _canvas.CancelDrawing();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Delete)
            {
                _canvas.DeleteSelection();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                _canvas.CloseShape();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.F4)
            {
                SetTool(DrawingTool.Line);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F5)
            {
                SetTool(DrawingTool.Bezier);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F6)
            {
                SetTool(DrawingTool.Rectangle);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F7)
            {
                SetTool(DrawingTool.Circle);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F8)
            {
                _canvas.CloseShape();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F9)
            {
                ToggleAnimationPlayback();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.V && e.Modifiers == Keys.None)
            {
                SetTool(DrawingTool.Select);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.L && e.Modifiers == Keys.None)
            {
                SetTool(DrawingTool.Line);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.B && e.Modifiers == Keys.None)
            {
                SetTool(DrawingTool.Bezier);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.R && e.Modifiers == Keys.None)
            {
                SetTool(DrawingTool.Rectangle);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.C && e.Modifiers == Keys.None)
            {
                SetTool(DrawingTool.Circle);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.S && e.Modifiers == Keys.None)
            {
                SetTool(DrawingTool.Shape);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.I && e.Modifiers == Keys.None)
            {
                SetTool(DrawingTool.ColorPicker);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.T && e.Modifiers == Keys.None)
            {
                SetTool(DrawingTool.Text);
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.Z)
            {
                Undo();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.Y)
            {
                Redo();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.A)
            {
                _canvas.SelectAll();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.D)
            {
                DuplicateSelection();
                e.Handled = true;
            }
            else if (e.Control && e.Shift && e.KeyCode == Keys.G)
            {
                UngroupSelection();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.G)
            {
                GroupSelection();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.D0)
            {
                _canvas.ResetView();
                e.Handled = true;
            }
            else if (e.Control && (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add))
            {
                _canvas.ZoomIn();
                e.Handled = true;
            }
            else if (e.Control && (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract))
            {
                _canvas.ZoomOut();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.OemQuotes)
            {
                ToggleGrid();
                e.Handled = true;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            StopAnimation();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            _animationTimer.Dispose();
            if (_backgroundImage != null)
            {
                _backgroundImage.Dispose();
                _backgroundImage = null;
            }
        }

        private void ApplyBackgroundImageFromPath(string path)
        {
            // helper kept for tests / future drag-drop
            try
            {
                using (var stream = File.OpenRead(path))
                using (var image = Image.FromStream(stream))
                {
                    _backgroundImage = new Bitmap(image);
                }

                _canvas.BackgroundImage = _backgroundImage;
                _canvas.BackgroundOpacity = (double)_numericBackgroundOpacity.Value;
                _canvas.BackgroundStretch = _checkBackgroundStretch.Checked;
                _canvas.InvalidateCanvas();
            }
            catch
            {
                // ignore
            }
        }

    }
}
