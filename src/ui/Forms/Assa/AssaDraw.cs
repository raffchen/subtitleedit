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
using System.Threading.Tasks;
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
        private readonly string _videoFileName;
        private readonly string _userShapeFile;
        private readonly LanguageStructure.AssaDrawLanguage _l = LanguageSettings.Current.AssaDraw;

        private readonly AssaDrawCanvas _canvas = new AssaDrawCanvas();
        private readonly List<string> _fontNames = new List<string>();
        private readonly Dictionary<DrawingTool, ToolStripButton> _toolButtons = new Dictionary<DrawingTool, ToolStripButton>();
        private readonly List<UndoState> _undoStack = new List<UndoState>();
        private readonly List<UndoState> _redoStack = new List<UndoState>();
        private readonly Timer _animationTimer = new Timer();
        private readonly Timer _previewTimer = new Timer();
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
        private Button _buttonBackgroundVideo;
        private Button _buttonBackgroundVideoAt;

        private GroupBox _groupPoint;
        private NumericUpDown _numericPointX;
        private NumericUpDown _numericPointY;

        private Button _buttonOk;
        private Button _buttonCancel;
        private Button _buttonCopyCode;
        private Label _labelCodePreview;
        private ToolStripStatusLabel _labelStatusPosition;
        private ToolStripStatusLabel _labelStatusShapes;
        private ToolStripStatusLabel _labelStatusZoom;
        private ToolStripStatusLabel _labelStatusPreview;

        private ToolStripButton _buttonUndo;
        private ToolStripButton _buttonRedo;
        private ToolStripButton _buttonGrid;
        private ToolStripButton _buttonPlayToolbar;
        private ToolStripButton _buttonLayerColor;
        private ToolStripButton _buttonPreview;
        private ToolStripMenuItem _menuItemUndo;
        private ToolStripMenuItem _menuItemRedo;
        private ToolStripMenuItem _menuItemPreview;
        private ToolStripMenuItem _menuItemBackgroundVideo;
        private ToolStripMenuItem _menuItemBackgroundVideoAt;
        private ToolStripMenuItem _menuItemBackgroundImage;
        private ToolStripMenuItem _menuItemBackgroundNone;
        private ToolStripMenuItem _menuItemBackgroundStretch;

        private ToolStripMenuItem _menuItemAddToLibrary;
        private ContextMenuStrip _listShapesMenu;
        private ContextMenuStrip _canvasContextMenu;
        private ContextMenuStrip _treeContextMenu;

        private bool _updating;
        private bool _updatingTree;
        private string _lastUndoKey;
        private DateTime _lastUndoTime;
        private bool _dirty;
        private bool _animationPlaying;
        private Image _backgroundImage;
        private Image _previewImage;
        private string _currentFileName;
        private PointF _lastPointer;
        private double _videoSeconds;
        private bool _hasBackground;
        private bool _backgroundRequested;
        private bool _showPreview;
        private bool _previewBusy;
        private string _previewSource;
        private string _previewStatusText;
        private bool _okPressed;
        private bool _closingConfirmed;
        private bool _codePreviewDirty = true;
        private Font _boldTreeFont;

        public Subtitle UpdatedSubtitle { get; private set; }
        public string AssaDrawingCode { get; private set; }
        public int LineDurationMs { get; private set; }
        public AssaDrawDocument Document { get { return _document; } }
        public AssaDrawCanvas Canvas { get { return _canvas; } }

        public AssaDraw(Subtitle subtitle, int lineDurationMs = 2000, string initialHeader = null, string videoFileName = null, double videoSeconds = 0, string userShapeFile = null)
        {
            UiUtil.PreInitialize(this);
            _videoFileName = videoFileName;
            _videoSeconds = Math.Max(0, videoSeconds);
            _userShapeFile = userShapeFile;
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
            _canvas.DefaultText = _l.DrawDefaultText;
            _canvas.ShowGrid = Configuration.Settings.SubtitleSettings.AssaDrawShowGrid;
            _canvas.BackgroundOpacity = Configuration.Settings.SubtitleSettings.AssaDrawBackgroundOpacity;
            _canvas.BackgroundStretch = Configuration.Settings.SubtitleSettings.AssaDrawBackgroundStretch;
            _buttonGrid.Checked = _canvas.ShowGrid;
            _canvas.ResetInteraction();

            _animationTimer.Interval = 33;
            _animationTimer.Tick += AnimationTimerTick;
            _previewTimer.Interval = 250;
            _previewTimer.Tick += (sender, args) => UpdatePreview();
            AllowDrop = true;
            _canvas.AllowDrop = true;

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
            editMenu.DropDownItems.Add(new ToolStripSeparator());
            _menuItemAddToLibrary = MakeMenuItem(_l.DrawAddToLibrary.TrimEnd('.'), Keys.Control | Keys.Shift | Keys.L, AddSelectionToLibrary);
            editMenu.DropDownItems.Add(_menuItemAddToLibrary);

            var viewMenu = new ToolStripMenuItem("&View");
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawZoomIn, Keys.Control | Keys.Oemplus, () => _canvas.ZoomIn()));
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawZoomOut, Keys.Control | Keys.OemMinus, () => _canvas.ZoomOut()));
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawResetView, Keys.Control | Keys.D0, () => _canvas.ResetView()));
            viewMenu.DropDownItems.Add(new ToolStripSeparator());
            viewMenu.DropDownItems.Add(MakeMenuItem(_l.DrawToggleGrid, Keys.Control | Keys.OemQuotes, ToggleGrid));
            _menuItemPreview = MakeMenuItem(_l.DrawTogglePreview, Keys.F9, TogglePreview);
            viewMenu.DropDownItems.Add(_menuItemPreview);
            viewMenu.DropDownItems.Add(new ToolStripSeparator());

            var backgroundMenu = new ToolStripMenuItem("Background");
            _menuItemBackgroundVideo = MakeMenuItem(_l.DrawBackgroundVideoFrame, Keys.None, () => LoadVideoFrameBackgroundOrShowError(_videoSeconds));
            _menuItemBackgroundVideoAt = MakeMenuItem(_l.DrawBackgroundVideoFrameAt.TrimEnd('.'), Keys.None, PickVideoFrameAt);
            _menuItemBackgroundImage = MakeMenuItem(_l.DrawBackgroundImage.TrimEnd('.'), Keys.None, PickBackgroundImage);
            _menuItemBackgroundStretch = MakeMenuItem(_l.DrawBackgroundStretch, Keys.None, ToggleBackgroundStretch);
            _menuItemBackgroundNone = MakeMenuItem(_l.DrawBackgroundNone, Keys.None, ClearBackgroundImage);
            backgroundMenu.DropDownItems.Add(_menuItemBackgroundVideo);
            backgroundMenu.DropDownItems.Add(_menuItemBackgroundVideoAt);
            backgroundMenu.DropDownItems.Add(_menuItemBackgroundImage);
            backgroundMenu.DropDownItems.Add(new ToolStripSeparator());
            backgroundMenu.DropDownItems.Add(_menuItemBackgroundStretch);
            backgroundMenu.DropDownItems.Add(_menuItemBackgroundNone);
            viewMenu.DropDownItems.Add(backgroundMenu);
            backgroundMenu.DropDownOpening += (sender, args) => UpdateBackgroundMenuState();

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
            _buttonLayerColor = new ToolStripButton("Color: #FFFFFF") { ToolTipText = "New shape color" };
            _buttonLayerColor.Click += (sender, args) => PickLayerColor();
            _toolStrip.Items.Add(_buttonLayerColor);
            _buttonGrid = new ToolStripButton(_l.DrawToggleGrid) { CheckOnClick = false, Checked = true };
            _buttonGrid.Click += (sender, args) => ToggleGrid();
            _toolStrip.Items.Add(_buttonGrid);
            _buttonPreview = new ToolStripButton(_l.DrawTogglePreview) { CheckOnClick = false, ToolTipText = _l.DrawTogglePreview };
            _buttonPreview.Click += (sender, args) => TogglePreview();
            _toolStrip.Items.Add(_buttonPreview);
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
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 34,
            };
            _listShapes.DrawItem += ShapeListDrawItem;
            _listShapes.SelectedIndexChanged += (sender, args) =>
            {
                var selected = _listShapes.SelectedItem as ShapeListItem;
                if (selected != null)
                {
                    _canvas.InsertShapeItem = selected.Item;
                    if (!_updating)
                    {
                        SetTool(DrawingTool.Shape);
                    }
                }
            };

            _listShapesMenu = new ContextMenuStrip();
            var removeFromLibraryItem = new ToolStripMenuItem(_l.DrawRemoveFromLibrary);
            removeFromLibraryItem.Click += (sender, args) => RemoveSelectedLibraryShape();
            _listShapesMenu.Items.Add(removeFromLibraryItem);
            _listShapes.ContextMenuStrip = _listShapesMenu;
            _listShapes.MouseUp += (sender, args) =>
            {
                if (args.Button != MouseButtons.Right)
                {
                    return;
                }

                var selected = _listShapes.SelectedItem as ShapeListItem;
                removeFromLibraryItem.Enabled = selected != null && selected.Item.UserShape != null;
                _listShapesMenu.Show(_listShapes, args.Location);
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
                Text = "Background",
                Location = new Point(6, 666),
                Size = new Size(284, 162),
            };

            var labelOpacity = new Label { Text = _l.DrawBackgroundOpacity, Location = new Point(10, 24), AutoSize = true };
            _numericBackgroundOpacity = new NumericUpDown { Location = new Point(170, 20), Width = 92, DecimalPlaces = 2, Increment = 0.05m, Minimum = 0.05m, Maximum = 1m, Value = 0.6m };
            _numericBackgroundOpacity.ValueChanged += (sender, args) => ApplyBackgroundValues();
            _checkBackgroundStretch = new CheckBox { Text = _l.DrawBackgroundStretch, Location = new Point(10, 50), AutoSize = true };
            _checkBackgroundStretch.Checked = true;
            _checkBackgroundStretch.CheckedChanged += (sender, args) => ApplyBackgroundValues();
            _buttonBackgroundImage = new Button { Text = _l.DrawBackgroundImage.TrimEnd('.'), Location = new Point(10, 78), Size = new Size(125, 24) };
            _buttonBackgroundImage.Click += (sender, args) => PickBackgroundImage();
            _buttonBackgroundVideo = new Button { Text = "Video frame", Location = new Point(145, 78), Size = new Size(120, 24) };
            _buttonBackgroundVideo.Click += (sender, args) => LoadVideoFrameBackgroundOrShowError(_videoSeconds);
            _buttonBackgroundVideoAt = new Button { Text = "Video at...", Location = new Point(10, 108), Size = new Size(125, 24) };
            _buttonBackgroundVideoAt.Click += (sender, args) => PickVideoFrameAt();
            _buttonBackgroundClear = new Button { Text = _l.DrawBackgroundNone, Location = new Point(145, 108), Size = new Size(120, 24) };
            _buttonBackgroundClear.Click += (sender, args) => ClearBackgroundImage();
            _groupBackground.Controls.AddRange(new Control[]
            {
                labelOpacity, _numericBackgroundOpacity, _checkBackgroundStretch, _buttonBackgroundImage, _buttonBackgroundVideo, _buttonBackgroundVideoAt, _buttonBackgroundClear,
            });

            // Canvas panel
            var groupCanvas = new GroupBox
            {
                Text = "Canvas",
                Location = new Point(6, 834),
                Size = new Size(284, 72),
            };
            var labelCanvasW = new Label { Text = "W", Location = new Point(10, 28), AutoSize = true };
            _numericCanvasWidth = new NumericUpDown { Location = new Point(30, 24), Width = 70, Maximum = 4096, Minimum = 125 };
            _numericCanvasWidth.ValueChanged += (sender, args) => ApplyCanvasSize();
            var labelCanvasH = new Label { Text = "H", Location = new Point(112, 28), AutoSize = true };
            _numericCanvasHeight = new NumericUpDown { Location = new Point(132, 24), Width = 70, Maximum = 4096, Minimum = 125 };
            _numericCanvasHeight.ValueChanged += (sender, args) => ApplyCanvasSize();
            groupCanvas.Controls.AddRange(new Control[] { labelCanvasW, _numericCanvasWidth, labelCanvasH, _numericCanvasHeight });

            _groupPoint = new GroupBox
            {
                Text = _l.DrawSelectedPoint,
                Location = new Point(6, 912),
                Size = new Size(284, 72),
                Enabled = false,
            };
            var labelPointX = new Label { Text = "X", Location = new Point(10, 28), AutoSize = true };
            _numericPointX = new NumericUpDown { Location = new Point(28, 24), Width = 100, DecimalPlaces = 1, Maximum = 10000, Minimum = -10000 };
            _numericPointX.ValueChanged += (sender, args) => ApplyPointPosition();
            var labelPointY = new Label { Text = "Y", Location = new Point(146, 28), AutoSize = true };
            _numericPointY = new NumericUpDown { Location = new Point(164, 24), Width = 100, DecimalPlaces = 1, Maximum = 10000, Minimum = -10000 };
            _numericPointY.ValueChanged += (sender, args) => ApplyPointPosition();
            _groupPoint.Controls.AddRange(new Control[] { labelPointX, _numericPointX, labelPointY, _numericPointY });

            PopulateAnimationCombos();

            _rightPanel.Controls.Add(_groupProperties);
            _rightPanel.Controls.Add(_groupText);
            _rightPanel.Controls.Add(_groupAnimation);
            _rightPanel.Controls.Add(_groupBackground);
            _rightPanel.Controls.Add(groupCanvas);
            _rightPanel.Controls.Add(_groupPoint);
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

            _labelCodePreview = new Label
            {
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0),
                Font = new Font("Consolas", 9f),
                ForeColor = SystemColors.GrayText,
            };
            _bottomPanel.Controls.Add(_labelCodePreview);
            _bottomPanel.Controls.Add(_buttonCopyCode);
            _bottomPanel.Controls.Add(_buttonCancel);
            _bottomPanel.Controls.Add(_buttonOk);
        }

        private void BuildStatusStrip()
        {
            _statusStrip = new StatusStrip { Dock = DockStyle.Bottom };
            _labelStatusPosition = new ToolStripStatusLabel(_l.DrawPositionXY.Replace("{0}", "0").Replace("{1}", "0"));
            _labelStatusShapes = new ToolStripStatusLabel(string.Format(_l.DrawXShapes, 0));
            _labelStatusPreview = new ToolStripStatusLabel(string.Empty) { ForeColor = Color.OrangeRed };
            _labelStatusZoom = new ToolStripStatusLabel(_l.DrawZoom + " " + _l.DrawResetView);
            _statusStrip.Items.Add(_labelStatusPosition);
            _statusStrip.Items.Add(_labelStatusShapes);
            _statusStrip.Items.Add(_labelStatusPreview);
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
                UpdateLayerColorButton();
                UpdateColorButton(_buttonFillColor, color);
            };
            _canvas.ToolChanged += (sender, args) =>
            {
                _canvas.Cursor = _canvas.CurrentTool == DrawingTool.Select ? Cursors.Default : Cursors.Cross;
                foreach (var pair in _toolButtons)
                {
                    pair.Value.Checked = pair.Key == _canvas.CurrentTool;
                }
            };
            _canvas.MouseUp += CanvasMouseUp;
            _canvas.DragEnter += FormDragEnter;
            _canvas.DragDrop += FormDragDrop;
            DragEnter += FormDragEnter;
            DragDrop += FormDragDrop;

            _treeShapes.NodeMouseClick += TreeShapesNodeMouseClick;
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
            var previousCategory = _comboCategory.SelectedItem as CategoryItem;
            var previousCategoryKey = previousCategory == null ? null : previousCategory.Key;
            _updating = true;
            try
            {
                _libraryItems.Clear();
                _libraryItems.AddRange(ShapeLibrary.BuiltIn);
                _libraryItems.AddRange(ShapeLibrary.GetUserShapes(_userShapeFile));

                var categories = new Dictionary<string, string>();
                foreach (var item in _libraryItems)
                {
                    if (!categories.ContainsKey(item.Category))
                    {
                        categories[item.Category] = GetLanguageString(item.Category);
                    }
                }

                _comboCategory.Items.Clear();
                foreach (var category in categories)
                {
                    _comboCategory.Items.Add(new CategoryItem(category.Key, category.Value));
                }

                var selectedIndex = 0;
                if (previousCategoryKey != null)
                {
                    for (var i = 0; i < _comboCategory.Items.Count; i++)
                    {
                        var item = _comboCategory.Items[i] as CategoryItem;
                        if (item != null && item.Key == previousCategoryKey)
                        {
                            selectedIndex = i;
                            break;
                        }
                    }
                }

                if (_comboCategory.Items.Count > 0)
                {
                    _comboCategory.SelectedIndex = selectedIndex;
                }
            }
            finally
            {
                _updating = false;
            }

            _updating = true;
            try
            {
                PopulateShapesForCategory();
            }
            finally
            {
                _updating = false;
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
                var first = _listShapes.Items[0] as ShapeListItem;
                if (first != null)
                {
                    _canvas.InsertShapeItem = first.Item;
                }
            }
        }

        private void ShapeListDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
            {
                return;
            }

            e.DrawBackground();
            var item = _listShapes.Items[e.Index] as ShapeListItem;
            if (item == null)
            {
                return;
            }

            var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            var textColor = selected ? SystemColors.HighlightText : SystemColors.WindowText;
            var bounds = item.Item.Bounds;
            var width = bounds.Right - bounds.Left;
            var height = bounds.Bottom - bounds.Top;
            if (width > 0.01f && height > 0.01f)
            {
                var thumb = new RectangleF(e.Bounds.X + 3, e.Bounds.Y + 3, 28, e.Bounds.Height - 6);
                var scale = Math.Min(thumb.Width / width, thumb.Height / height);
                var offsetX = thumb.X + (thumb.Width - width * scale) / 2f - bounds.Left * scale;
                var offsetY = thumb.Y + (thumb.Height - height * scale) / 2f - bounds.Top * scale;
                try
                {
                    foreach (var shape in item.Item.Template)
                    {
                        if (shape.Points.Count < 2 || shape.IsTextBox)
                        {
                            continue;
                        }

                        using (var path = BuildThumbnailPath(shape, scale, offsetX, offsetY))
                        {
                            if (path.PointCount == 0)
                            {
                                continue;
                            }

                            Color color;
                            if (shape.IsEraser)
                            {
                                color = Color.FromArgb(120, 120, 120);
                            }
                            else if (item.Item.HasOwnColors)
                            {
                                color = shape.ForeColor;
                            }
                            else
                            {
                                color = selected ? SystemColors.HighlightText : Color.FromArgb(90, 90, 90);
                            }

                            if (shape.Points.Count > 2)
                            {
                                using (var brush = new SolidBrush(color))
                                {
                                    e.Graphics.FillPath(brush, path);
                                }
                            }
                            else
                            {
                                using (var pen = new Pen(color, 1.5f))
                                {
                                    e.Graphics.DrawPath(pen, path);
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // ignore malformed user shapes
                }
            }

            var textRect = new Rectangle(e.Bounds.X + 35, e.Bounds.Y, e.Bounds.Width - 36, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, item.Name, e.Font, textRect, textColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.DrawFocusRectangle();
        }

        private static GraphicsPath BuildThumbnailPath(DrawShape shape, float scale, float offsetX, float offsetY)
        {
            var path = new GraphicsPath(FillMode.Winding);
            if (shape.Points.Count == 0)
            {
                return path;
            }

            var current = new PointF(shape.Points[0].X * scale + offsetX, shape.Points[0].Y * scale + offsetY);
            var i = 1;
            while (i < shape.Points.Count)
            {
                var point = shape.Points[i];
                if (point.DrawType == DrawCoordinateType.BezierCurveSupport1 && i + 2 < shape.Points.Count)
                {
                    var c1 = new PointF(point.X * scale + offsetX, point.Y * scale + offsetY);
                    var c2 = new PointF(shape.Points[i + 1].X * scale + offsetX, shape.Points[i + 1].Y * scale + offsetY);
                    var end = new PointF(shape.Points[i + 2].X * scale + offsetX, shape.Points[i + 2].Y * scale + offsetY);
                    path.AddBezier(current, c1, c2, end);
                    current = end;
                    i += 3;
                }
                else
                {
                    var next = new PointF(point.X * scale + offsetX, point.Y * scale + offsetY);
                    path.AddLine(current, next);
                    current = next;
                    i++;
                }
            }

            if (shape.Points.Count > 2)
            {
                path.CloseFigure();
            }

            return path;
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
                var hasVideo = HasVideo;
                if (_buttonBackgroundVideo != null)
                {
                    _buttonBackgroundVideo.Enabled = hasVideo;
                }

                if (_buttonBackgroundVideoAt != null)
                {
                    _buttonBackgroundVideoAt.Enabled = hasVideo;
                }
            }
            finally
            {
                _updating = false;
            }

            UpdateLayerColorButton();
            UpdateBackgroundMenuState();
        }

        private bool HasVideo
        {
            get { return !string.IsNullOrEmpty(_videoFileName) && File.Exists(_videoFileName); }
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
            Configuration.Settings.SubtitleSettings.AssaDrawShowGrid = _canvas.ShowGrid;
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

                if (_boldTreeFont == null)
                {
                    _boldTreeFont = new Font(_treeShapes.Font, FontStyle.Bold);
                }

                _treeShapes.BeginUpdate();
                _treeShapes.Nodes.Clear();
                foreach (var layerGroup in _document.Shapes.GroupBy(s => s.Layer).OrderBy(g => g.Key))
                {
                    var layerNode = new TreeNode(string.Format(_l.DrawLayerX, layerGroup.Key))
                    {
                        Tag = new LayerTag(layerGroup.Key),
                        NodeFont = _boldTreeFont,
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

                        if (!shape.IsTextBox)
                        {
                            foreach (var point in shape.Points)
                            {
                                node.Nodes.Add(new TreeNode(point.GetText(point.X, point.Y)) { Tag = point });
                            }
                        }

                        if (shape.Expanded)
                        {
                            node.Expand();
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
                var activePoint = _canvas.ActivePoint;
                foreach (TreeNode layerNode in _treeShapes.Nodes)
                {
                    foreach (TreeNode shapeNode in layerNode.Nodes)
                    {
                        var shape = shapeNode.Tag as DrawShape;
                        var isSelected = shape != null && _canvas.SelectedShapes.Contains(shape);
                        shapeNode.BackColor = isSelected ? SystemColors.Highlight : Color.Empty;
                        shapeNode.ForeColor = isSelected ? SystemColors.HighlightText : (shape != null && shape.Hidden ? SystemColors.GrayText : SystemColors.WindowText);
                        if (first == null && isSelected)
                        {
                            first = shapeNode;
                        }

                        foreach (TreeNode pointNode in shapeNode.Nodes)
                        {
                            var point = pointNode.Tag as DrawCoordinate;
                            if (point != null && ReferenceEquals(point, activePoint))
                            {
                                pointNode.BackColor = SystemColors.Highlight;
                                pointNode.ForeColor = SystemColors.HighlightText;
                                first = pointNode;
                            }
                            else
                            {
                                pointNode.BackColor = Color.Empty;
                                pointNode.ForeColor = SystemColors.WindowText;
                            }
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

            var point = e.Node.Tag as DrawCoordinate;
            if (point != null)
            {
                _canvas.SelectPoint(point);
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
                _groupText.Enabled = shape != null;
                _groupAnimation.Enabled = shape != null;
                var activePoint = _canvas.ActivePoint;
                _groupPoint.Enabled = activePoint != null;
                if (activePoint != null)
                {
                    _numericPointX.Value = ClampNumeric(_numericPointX, (decimal)Math.Round(activePoint.X, 1));
                    _numericPointY.Value = ClampNumeric(_numericPointY, (decimal)Math.Round(activePoint.Y, 1));
                }

                if (shape == null)
                {
                    return;
                }

                _canvas.LayerColor = shape.ForeColor;
                UpdateLayerColorButton();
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
                var layers = _canvas.SelectedShapes.Select(s => s.Layer).Distinct().ToList();
                SaveUndoCoalesced("layer-color");
                foreach (var target in _document.Shapes.Where(s => layers.Contains(s.Layer)))
                {
                    target.ForeColor = chosen;
                }

                _canvas.LayerColor = chosen;
                UpdateLayerColorButton();
                _canvas.InvalidateCanvas();
                RefreshTree();
                LoadProperties();
                UpdateStatus();
            }
            else
            {
                var targets = GetOutlineTargets();
                if (targets.Count == 0)
                {
                    return;
                }

                SaveUndoCoalesced("outline-color");
                foreach (var target in targets)
                {
                    target.OutlineColor = chosen;
                }

                _dirty = true;
                _codePreviewDirty = true;
                _canvas.InvalidateCanvas();
                UpdateColorButton(_buttonOutlineColor, chosen);
                UpdateStatus();
            }
        }

        private List<DrawShape> GetOutlineTargets()
        {
            var targets = _canvas.SelectedShapes.ToList();
            if (targets.Count == 0)
            {
                return targets;
            }

            var result = new List<DrawShape>();
            var textBoxes = targets.Where(s => s.IsTextBox).ToList();
            if (textBoxes.Count > 0)
            {
                return textBoxes;
            }

            var layers = targets.Select(s => s.Layer).Distinct().ToList();
            foreach (var shape in _document.Shapes.Where(s => layers.Contains(s.Layer) && !s.IsEraser && !s.IsTextBox))
            {
                result.Add(shape);
            }

            return result.Count > 0 ? result : targets;
        }

        private void PickLayerColor()
        {
            var chosen = ChooseColor(_canvas.LayerColor, true);
            var targets = _canvas.SelectedShapes.ToList();
            if (targets.Count > 0)
            {
                var layers = targets.Select(s => s.Layer).Distinct().ToList();
                SaveUndoCoalesced("layer-color");
                foreach (var shape in _document.Shapes.Where(s => layers.Contains(s.Layer)))
                {
                    shape.ForeColor = chosen;
                }

                _dirty = true;
                _canvas.LayerColor = chosen;
                _canvas.InvalidateCanvas();
                RefreshTree();
                LoadProperties();
                UpdateStatus();
            }
            else
            {
                _canvas.LayerColor = chosen;
                UpdateLayerColorButton();
                UpdateColorButton(_buttonFillColor, chosen);
            }
        }

        private void UpdateLayerColorButton()
        {
            if (_buttonLayerColor == null)
            {
                return;
            }

            var color = _canvas.LayerColor;
            _buttonLayerColor.Text = string.Format(CultureInfo.InvariantCulture, "Color: #{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
            _buttonLayerColor.ToolTipText = "New shape color";
        }

        private void ApplyPointPosition()
        {
            if (_updating)
            {
                return;
            }

            var point = _canvas.ActivePoint;
            if (point == null)
            {
                return;
            }

            var x = (float)_numericPointX.Value;
            var y = (float)_numericPointY.Value;
            if (Math.Abs(point.X - x) < 0.001f && Math.Abs(point.Y - y) < 0.001f)
            {
                return;
            }

            SaveUndoCoalesced("point");
            point.X = x;
            point.Y = y;
            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            UpdateStatus();
        }

        private void ApplyPointPositionLegacy()
        {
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
            var targets = GetOutlineTargets();
            if (targets.Count == 0)
            {
                return;
            }

            SaveUndoCoalesced("outline-width");
            foreach (var target in targets)
            {
                target.OutlineWidth = value;
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            UpdateStatus();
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
            var targets = _canvas.SelectedShapes.Where(s => !s.IsEraser).ToList();
            if (targets.Count == 0)
            {
                return;
            }

            SaveUndoCoalesced("text");
            foreach (var shape in targets)
            {
                if (string.IsNullOrEmpty(shape.Text) && !string.IsNullOrEmpty(text))
                {
                    if (!shape.IsTextBox && shape.TextColor.ToArgb() == Color.Black.ToArgb())
                    {
                        shape.TextColor = ContrastColor(shape.ForeColor);
                    }

                    if (Math.Abs(shape.FontSize - 48f) < 0.01f)
                    {
                        shape.FontSize = DefaultFontSize(20f);
                    }
                }

                shape.Text = text ?? string.Empty;
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private float DefaultFontSize(float linesPerFrame)
        {
            return Math.Max(AssaTextLayout.MinFontSize, (float)Math.Round(CanvasHeight / linesPerFrame));
        }

        private float CanvasHeight
        {
            get { return Math.Max(1, _document.CanvasHeight); }
        }

        private static Color ContrastColor(Color color)
        {
            var luminance = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
            return luminance > 140 ? Color.Black : Color.White;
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
            _codePreviewDirty = true;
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
            Configuration.Settings.SubtitleSettings.AssaDrawBackgroundOpacity = _canvas.BackgroundOpacity;
            Configuration.Settings.SubtitleSettings.AssaDrawBackgroundStretch = _canvas.BackgroundStretch;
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

                LoadImageBackground(dialog.FileName);
            }
        }

        private bool LoadImageBackground(string fileName)
        {
            try
            {
                Image image;
                using (var stream = File.OpenRead(fileName))
                using (var loaded = Image.FromStream(stream))
                {
                    image = new Bitmap(loaded);
                }

                _backgroundRequested = true;
                SetBackgroundImage(image);
                return true;
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void SetBackgroundImage(Image image)
        {
            if (_backgroundImage != null)
            {
                _backgroundImage.Dispose();
            }

            _backgroundImage = image;
            _canvas.BackgroundImage = image;
            _hasBackground = image != null;
            _canvas.BackgroundOpacity = (double)_numericBackgroundOpacity.Value;
            _canvas.BackgroundStretch = _checkBackgroundStretch.Checked;
            _canvas.InvalidateCanvas();
            UpdateBackgroundMenuState();
        }

        private void ClearBackgroundImage()
        {
            _backgroundRequested = true;
            SetBackgroundImage(null);
        }

        private void ToggleBackgroundStretch()
        {
            _canvas.BackgroundStretch = !_canvas.BackgroundStretch;
            _checkBackgroundStretch.Checked = _canvas.BackgroundStretch;
            Configuration.Settings.SubtitleSettings.AssaDrawBackgroundStretch = _canvas.BackgroundStretch;
            _canvas.InvalidateCanvas();
            UpdateBackgroundMenuState();
        }

        private void UpdateBackgroundMenuState()
        {
            var hasVideo = HasVideo;
            if (_menuItemBackgroundVideo != null)
            {
                _menuItemBackgroundVideo.Enabled = hasVideo;
            }

            if (_menuItemBackgroundVideoAt != null)
            {
                _menuItemBackgroundVideoAt.Enabled = hasVideo;
            }

            if (_menuItemBackgroundStretch != null)
            {
                _menuItemBackgroundStretch.Checked = _canvas.BackgroundStretch;
            }

            if (_menuItemBackgroundNone != null)
            {
                _menuItemBackgroundNone.Enabled = _hasBackground;
            }

            if (_buttonBackgroundVideo != null)
            {
                _buttonBackgroundVideo.Enabled = hasVideo;
            }

            if (_buttonBackgroundVideoAt != null)
            {
                _buttonBackgroundVideoAt.Enabled = hasVideo;
            }

            if (_checkBackgroundStretch != null)
            {
                _checkBackgroundStretch.Checked = _canvas.BackgroundStretch;
            }
        }

        private void PickVideoFrameAt()
        {
            if (!HasVideo)
            {
                return;
            }

            var initial = new TimeCode(TimeSpan.FromSeconds(_videoSeconds)).ToDisplayString();
            using (var prompt = new TextPrompt(_l.DrawBackgroundVideoFrameAt.TrimEnd('.'), _l.DrawBackgroundVideoFrameAt.TrimEnd('.'), initial, 320))
            {
                if (prompt.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(prompt.InputText))
                {
                    return;
                }

                double seconds;
                try
                {
                    seconds = TimeCode.ParseToMilliseconds(prompt.InputText) / 1000.0;
                }
                catch
                {
                    if (!double.TryParse(prompt.InputText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) &&
                        !double.TryParse(prompt.InputText.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out seconds))
                    {
                        return;
                    }
                }

                _videoSeconds = Math.Max(0, seconds);
                LoadVideoFrameBackgroundOrShowError(_videoSeconds);
            }
        }

        private async void LoadVideoFrameBackgroundOrShowError(double seconds)
        {
            if (!HasVideo)
            {
                return;
            }

            if (!VideoPreviewGenerator.HasFfmpeg())
            {
                MessageBox.Show(this, _l.DrawPreviewFailed, LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var ok = await LoadVideoFrameBackgroundAsync(seconds);
            if (!ok && !IsDisposed)
            {
                var timeCode = new TimeCode(TimeSpan.FromSeconds(seconds)).ToDisplayString();
                MessageBox.Show(this, string.Format(_l.DrawBackgroundVideoFrameFailed, timeCode), LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task<bool> LoadVideoFrameBackgroundAsync(double seconds)
        {
            if (!HasVideo)
            {
                return false;
            }

            _backgroundRequested = true;
            var videoFileName = _videoFileName;
            var timeCode = seconds.ToString("0.###", CultureInfo.InvariantCulture);
            try
            {
                var image = await Task.Run(() =>
                {
                    var path = VideoPreviewGenerator.GetScreenShot(videoFileName, timeCode);
                    try
                    {
                        if (string.IsNullOrEmpty(path) || !File.Exists(path))
                        {
                            return null;
                        }

                        using (var stream = File.OpenRead(path))
                        using (var loaded = Image.FromStream(stream))
                        {
                            return new Bitmap(loaded);
                        }
                    }
                    finally
                    {
                        try
                        {
                            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                            {
                                File.Delete(path);
                            }
                        }
                        catch
                        {
                            // ignore cleanup errors
                        }
                    }
                });

                if (IsDisposed || image == null)
                {
                    if (image != null)
                    {
                        image.Dispose();
                    }

                    return false;
                }

                SetBackgroundImage(image);
                return true;
            }
            catch
            {
                return false;
            }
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
            _codePreviewDirty = true;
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
            _codePreviewDirty = true;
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
            _codePreviewDirty = true;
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
                    _codePreviewDirty = true;
                    _previewSource = null;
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

                ImportSvgFile(dialog.FileName);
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
            _okPressed = true;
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

        private void AddSelectionToLibrary()
        {
            var shapes = _canvas.SelectedShapes.Count > 0
                ? _canvas.SelectedShapes.ToList()
                : (_canvas.SelectedShape != null ? new List<DrawShape> { _canvas.SelectedShape } : new List<DrawShape>());
            if (shapes.Count == 0)
            {
                return;
            }

            using (var prompt = new TextPrompt(_l.DrawAddToLibrary.TrimEnd('.'), _l.DrawShapeName, string.Empty, 320))
            {
                if (prompt.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(prompt.InputText))
                {
                    return;
                }

                var name = prompt.InputText.Trim();
                ShapeLibrary.Save(name, shapes, _userShapeFile);
                RefreshShapeLibraryAndSelect("DrawCategoryMyShapes", name);
                UpdateStatus();
            }
        }

        private void AddShapeToLibrary(DrawShape shape)
        {
            if (shape == null)
            {
                return;
            }

            SelectShapeForContext(shape);
            AddSelectionToLibrary();
        }

        private void RefreshShapeLibraryAndSelect(string categoryKey, string shapeName)
        {
            PopulateShapeLibrary();
            for (var i = 0; i < _comboCategory.Items.Count; i++)
            {
                var category = _comboCategory.Items[i] as CategoryItem;
                if (category != null && category.Key == categoryKey)
                {
                    _comboCategory.SelectedIndex = i;
                    break;
                }
            }

            for (var i = 0; i < _listShapes.Items.Count; i++)
            {
                var item = _listShapes.Items[i] as ShapeListItem;
                if (item != null && item.Name == shapeName)
                {
                    _listShapes.SelectedIndex = i;
                    _canvas.InsertShapeItem = item.Item;
                    break;
                }
            }
        }

        private void RemoveSelectedLibraryShape()
        {
            var selected = _listShapes.SelectedItem as ShapeListItem;
            if (selected == null || selected.Item.UserShape == null)
            {
                return;
            }

            ShapeLibrary.Remove(selected.Item.UserShape, _userShapeFile);
            PopulateShapeLibrary();
            if (_canvas.InsertShapeItem == selected.Item)
            {
                _canvas.InsertShapeItem = _libraryItems.FirstOrDefault();
            }
        }

        private void TogglePreview()
        {
            if (_showPreview)
            {
                StopPreview();
                return;
            }

            if (!VideoPreviewGenerator.HasFfmpeg())
            {
                MessageBox.Show(this, _l.DrawPreviewFailed, LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _showPreview = true;
            _previewStatusText = string.Empty;
            _previewSource = null;
            if (!_backgroundRequested && HasVideo)
            {
                _ = LoadVideoFrameBackgroundAsync(_videoSeconds);
            }

            _previewTimer.Start();
            UpdatePreviewIndicators();
            UpdatePreview();
            UpdateStatus();
        }

        private void UpdatePreviewIndicators()
        {
            if (_menuItemPreview != null)
            {
                _menuItemPreview.Checked = _showPreview;
            }

            if (_buttonPreview != null)
            {
                _buttonPreview.Checked = _showPreview;
            }
        }

        private void StopPreview()
        {
            _showPreview = false;
            if (_previewTimer != null)
            {
                _previewTimer.Stop();
            }

            _previewSource = null;
            _previewBusy = false;
            _previewStatusText = string.Empty;
            SetPreviewImage(null);
            UpdatePreviewIndicators();
            UpdateStatus();
        }

        private void SetPreviewImage(Image image)
        {
            if (_previewImage != null)
            {
                _previewImage.Dispose();
            }

            _previewImage = image;
            _canvas.PreviewImage = image;
            _canvas.InvalidateCanvas();
        }

        private void UpdatePreview()
        {
            if (!_showPreview || _previewBusy || IsDisposed)
            {
                return;
            }

            if (_document.Shapes.Count == 0)
            {
                _previewSource = string.Empty;
                _previewStatusText = string.Empty;
                SetPreviewImage(null);
                UpdateStatus();
                return;
            }

            var subtitle = _document.GenerateSubtitle(_measurer, false, false, false, false);
            var source = new AdvancedSubStationAlpha().ToText(subtitle, string.Empty) +
                         _document.CanvasWidth.ToString(CultureInfo.InvariantCulture) + "x" + _document.CanvasHeight.ToString(CultureInfo.InvariantCulture);
            if (source == _previewSource)
            {
                return;
            }

            _previewSource = source;
            _previewBusy = true;
            var width = _document.CanvasWidth;
            var height = _document.CanvasHeight;
            Task.Run(() => VideoPreviewGenerator.GetScreenShotWithSubtitle(subtitle, width, height)).ContinueWith(task =>
            {
                if (IsDisposed || !IsHandleCreated)
                {
                    if (!task.IsFaulted && task.Result != null)
                    {
                        TryDeleteFile(task.Result);
                    }

                    return;
                }

                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        _previewBusy = false;
                        if (IsDisposed)
                        {
                            return;
                        }

                        var path = task.IsFaulted ? null : task.Result;
                        Image image = null;
                        if (!string.IsNullOrEmpty(path))
                        {
                            try
                            {
                                if (File.Exists(path))
                                {
                                    using (var stream = File.OpenRead(path))
                                    using (var loaded = Image.FromStream(stream))
                                    {
                                        image = new Bitmap(loaded);
                                    }
                                }
                            }
                            catch
                            {
                                image = null;
                            }

                            TryDeleteFile(path);
                        }

                        if (image != null && _showPreview)
                        {
                            SetPreviewImage(image);
                            _previewStatusText = string.Empty;
                        }
                        else
                        {
                            if (image != null)
                            {
                                image.Dispose();
                            }

                            _previewStatusText = _l.DrawPreviewFailed;
                        }

                        UpdateStatus();
                    }));
                }
                catch
                {
                    // window closed while rendering
                }
            });
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // ignore cleanup errors
            }
        }

        private void ConvertPointToCurve(DrawCoordinate point)
        {
            var shape = point == null ? null : point.DrawShape;
            if (shape == null || !shape.IsLineSegment(point))
            {
                return;
            }

            SaveUndo();
            if (!shape.ConvertSegmentToCurve(point))
            {
                _undoStack.RemoveAt(_undoStack.Count - 1);
                UpdateUndoButtons();
                return;
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void ConvertPointToLine(DrawCoordinate point)
        {
            var shape = point == null ? null : point.DrawShape;
            if (shape == null || !shape.IsCurveSegment(point))
            {
                return;
            }

            var end = shape.GetSegmentEnd(point);
            SaveUndo();
            if (!shape.ConvertSegmentToLine(point))
            {
                _undoStack.RemoveAt(_undoStack.Count - 1);
                UpdateUndoButtons();
                return;
            }

            _dirty = true;
            if (end != null && shape.Points.Contains(end))
            {
                _canvas.SelectPoint(end);
            }

            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void DeletePoint(DrawCoordinate point)
        {
            if (point == null)
            {
                return;
            }

            var shape = point.DrawShape;
            if (shape == null)
            {
                return;
            }

            if (!shape.Points.Contains(point) ||
                point.DrawType == DrawCoordinateType.BezierCurveSupport1 ||
                point.DrawType == DrawCoordinateType.BezierCurveSupport2)
            {
                return;
            }

            SaveUndo();
            shape.RemovePoint(point);
            if (shape.Points.Count == 0)
            {
                _document.Shapes.Remove(shape);
                _canvas.ResetInteraction();
            }
            else
            {
                _canvas.SelectShapes(new[] { shape });
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void ConvertShapeToCurves(DrawShape shape)
        {
            if (shape == null || !shape.Points.Any(shape.IsLineSegment))
            {
                return;
            }

            SaveUndo();
            shape.ConvertAllLinesToCurves();
            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void ConvertShapeToLines(DrawShape shape)
        {
            if (shape == null || !shape.Points.Any(shape.IsCurveSegment))
            {
                return;
            }

            SaveUndo();
            var active = _canvas.ActivePoint;
            if (active != null && (active.DrawType == DrawCoordinateType.BezierCurveSupport1 || active.DrawType == DrawCoordinateType.BezierCurveSupport2))
            {
                _canvas.SelectShapes(_canvas.SelectedShapes.ToList());
            }

            shape.ConvertAllCurvesToLines();
            _dirty = true;
            _codePreviewDirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void ToggleShapeEraser(DrawShape shape)
        {
            if (shape == null)
            {
                return;
            }

            SaveUndo();
            shape.IsEraser = !shape.IsEraser;
            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void ToggleShapeVisibility(DrawShape shape)
        {
            if (shape == null)
            {
                return;
            }

            SaveUndo();
            shape.Hidden = !shape.Hidden;
            _dirty = true;
            _codePreviewDirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void ToggleLayerVisibility(int layer)
        {
            var shapes = _document.Shapes.Where(s => s.Layer == layer).ToList();
            if (shapes.Count == 0)
            {
                return;
            }

            SaveUndo();
            var hide = !shapes.All(s => s.Hidden);
            foreach (var shape in shapes)
            {
                shape.Hidden = hide;
            }

            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void DeleteLayer(int layer)
        {
            var shapes = _document.Shapes.Where(s => s.Layer == layer).ToList();
            if (shapes.Count == 0)
            {
                return;
            }

            SaveUndo();
            foreach (var shape in shapes)
            {
                _document.Shapes.Remove(shape);
            }

            _canvas.ResetInteraction();
            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void MoveSelectedToLayer(int layer)
        {
            var targets = _canvas.SelectedShapes.ToList();
            if (targets.Count == 0)
            {
                return;
            }

            SaveUndo();
            foreach (var shape in targets)
            {
                shape.Layer = layer;
            }

            _canvas.CurrentLayer = layer;
            _dirty = true;
            _canvas.InvalidateCanvas();
            RefreshTree();
            LoadProperties();
            UpdateStatus();
        }

        private void SelectShapeForContext(DrawShape shape)
        {
            if (shape == null)
            {
                return;
            }

            if (shape.GroupId != 0)
            {
                _canvas.SelectShapes(_document.Shapes.Where(s => s.GroupId == shape.GroupId));
            }
            else
            {
                _canvas.SelectShapes(new[] { shape });
            }
        }

        private static ToolStripMenuItem ContextItem(string text, Action action, bool enabled = true)
        {
            var item = new ToolStripMenuItem(text) { Enabled = enabled };
            item.Click += (sender, args) => action();
            return item;
        }

        private static void ContextSeparator(ContextMenuStrip menu)
        {
            if (menu.Items.Count > 0 && !(menu.Items[menu.Items.Count - 1] is ToolStripSeparator))
            {
                menu.Items.Add(new ToolStripSeparator());
            }
        }

        private void AddPointContextItems(ContextMenuStrip menu, DrawCoordinate point)
        {
            var shape = point == null ? null : point.DrawShape;
            if (shape != null && shape.IsLineSegment(point))
            {
                menu.Items.Add(ContextItem(_l.DrawConvertToCurve, () => ConvertPointToCurve(point)));
            }
            else if (shape != null && shape.IsCurveSegment(point))
            {
                menu.Items.Add(ContextItem(_l.DrawConvertToLine, () => ConvertPointToLine(point)));
            }

            var isControl = point != null && (point.DrawType == DrawCoordinateType.BezierCurveSupport1 || point.DrawType == DrawCoordinateType.BezierCurveSupport2);
            menu.Items.Add(ContextItem(_l.DrawDeletePoint, () => DeletePoint(point), !isControl));
        }

        private void AddShapeContextItems(ContextMenuStrip menu, DrawShape shape)
        {
            if (shape == null)
            {
                return;
            }

            menu.Items.Add(ContextItem("Duplicate", DuplicateSelection));
            if (_canvas.SelectedShapes.Count >= 2)
            {
                menu.Items.Add(ContextItem(_l.DrawGroup, GroupSelection));
            }

            if (_canvas.SelectedShapes.Any(s => s.GroupId != 0))
            {
                menu.Items.Add(ContextItem(_l.DrawUngroup, UngroupSelection));
            }

            var moveToLayer = new ToolStripMenuItem(_l.DrawMoveToLayer);
            var usedLayers = _document.Shapes.Select(s => s.Layer).Distinct().OrderBy(l => l).ToList();
            var maxLayer = GetMaxLayer();
            if (!usedLayers.Contains(maxLayer + 1))
            {
                usedLayers.Add(maxLayer + 1);
            }

            foreach (var layer in usedLayers)
            {
                var targetLayer = layer;
                moveToLayer.DropDownItems.Add(ContextItem(string.Format(_l.DrawLayerX, layer), () => MoveSelectedToLayer(targetLayer)));
            }

            menu.Items.Add(moveToLayer);
            ContextSeparator(menu);
            menu.Items.Add(ContextItem(_l.DrawRotateClockwise, () => RotateSelection(90f)));
            menu.Items.Add(ContextItem(_l.DrawRotateCounterClockwise, () => RotateSelection(-90f)));
            menu.Items.Add(ContextItem(_l.DrawFlipHorizontal, () => FlipSelection(true)));
            menu.Items.Add(ContextItem(_l.DrawFlipVertical, () => FlipSelection(false)));
            menu.Items.Add(ContextItem(_l.DrawConvertShapeToCurves, () => ConvertShapeToCurves(shape), shape.Points.Any(shape.IsLineSegment)));
            menu.Items.Add(ContextItem(_l.DrawConvertShapeToLines, () => ConvertShapeToLines(shape), shape.Points.Any(shape.IsCurveSegment)));
            menu.Items.Add(ContextItem(_l.DrawUseShapeForErase, () => ToggleShapeEraser(shape)));
            menu.Items.Add(ContextItem(shape.Hidden ? _l.DrawShowShape : _l.DrawHideShape, () => ToggleShapeVisibility(shape)));
            ContextSeparator(menu);
            menu.Items.Add(ContextItem(_l.DrawAddToLibrary.TrimEnd('.'), () => AddShapeToLibrary(shape)));
            ContextSeparator(menu);
            menu.Items.Add(ContextItem(_l.DrawDeleteShape, () => _canvas.DeleteSelection()));
        }

        private void AddLayerContextItems(ContextMenuStrip menu, int layer)
        {
            var shapes = _document.Shapes.Where(s => s.Layer == layer).ToList();
            var hidden = shapes.Count > 0 && shapes.All(s => s.Hidden);
            menu.Items.Add(ContextItem(hidden ? _l.DrawShowLayer : _l.DrawHideLayer, () => ToggleLayerVisibility(layer)));
            menu.Items.Add(ContextItem(_l.DrawDeleteLayer, () => DeleteLayer(layer)));
        }

        private ToolStripMenuItem CreateBackgroundSubMenu()
        {
            var menu = new ToolStripMenuItem("Background");
            var video = ContextItem(_l.DrawBackgroundVideoFrame, () => LoadVideoFrameBackgroundOrShowError(_videoSeconds), HasVideo);
            var videoAt = ContextItem(_l.DrawBackgroundVideoFrameAt.TrimEnd('.'), PickVideoFrameAt, HasVideo);
            var image = ContextItem(_l.DrawBackgroundImage.TrimEnd('.'), PickBackgroundImage);
            var stretch = ContextItem(_l.DrawBackgroundStretch, ToggleBackgroundStretch);
            stretch.Checked = _canvas.BackgroundStretch;
            var none = ContextItem(_l.DrawBackgroundNone, ClearBackgroundImage, _hasBackground);
            menu.DropDownItems.Add(video);
            menu.DropDownItems.Add(videoAt);
            menu.DropDownItems.Add(image);
            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add(stretch);
            menu.DropDownItems.Add(none);
            return menu;
        }

        private void AddCanvasContextItems(ContextMenuStrip menu)
        {
            menu.Items.Add(ContextItem("Undo", Undo, _undoStack.Count > 0));
            menu.Items.Add(ContextItem("Redo", Redo, _redoStack.Count > 0));
            if (_canvas.ActiveShape != null)
            {
                ContextSeparator(menu);
                menu.Items.Add(ContextItem(_l.DrawCloseShape, () => _canvas.CloseShape()));
                menu.Items.Add(ContextItem(_l.DrawCancelDrawing, () => _canvas.CancelDrawing()));
            }

            ContextSeparator(menu);
            menu.Items.Add(ContextItem("Select all", () => _canvas.SelectAll(), _document.Shapes.Count > 0));
            menu.Items.Add(ContextItem(_l.DrawZoomIn.TrimEnd('.'), () => _canvas.ZoomIn()));
            menu.Items.Add(ContextItem(_l.DrawZoomOut.TrimEnd('.'), () => _canvas.ZoomOut()));
            menu.Items.Add(ContextItem(_l.DrawResetView, () => _canvas.ResetView()));
            var grid = ContextItem(_l.DrawToggleGrid, ToggleGrid);
            grid.Checked = _canvas.ShowGrid;
            menu.Items.Add(grid);
            var preview = ContextItem(_l.DrawTogglePreview, TogglePreview);
            preview.Checked = _showPreview;
            menu.Items.Add(preview);
            ContextSeparator(menu);
            menu.Items.Add(ContextItem(_l.DrawImportSvg.TrimEnd('.'), ImportSvg));
            menu.Items.Add(CreateBackgroundSubMenu());
            if (_document.Shapes.Count > 0)
            {
                ContextSeparator(menu);
                menu.Items.Add(ContextItem(_l.DrawClearAll, NewDocument));
            }
        }

        private void CanvasMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right)
            {
                return;
            }

            _canvas.Focus();
            DrawShape shape;
            DrawCoordinate point;
            _canvas.GetHitInfo(e.Location, out shape, out point);
            var menu = new ContextMenuStrip();
            if (point != null)
            {
                if (shape != null)
                {
                    SelectShapeForContext(shape);
                    _canvas.SelectPoint(point);
                }

                AddPointContextItems(menu, point);
                if (shape != null)
                {
                    ContextSeparator(menu);
                    AddShapeContextItems(menu, shape);
                }
            }
            else if (shape != null)
            {
                SelectShapeForContext(shape);
                AddShapeContextItems(menu, shape);
            }
            else
            {
                AddCanvasContextItems(menu);
            }

            if (menu.Items.Count > 0)
            {
                menu.Show(_canvas, e.Location);
            }
        }

        private void TreeShapesNodeMouseClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.Node == null)
            {
                return;
            }

            _treeShapes.SelectedNode = e.Node;
            var menu = new ContextMenuStrip();
            var layerTag = e.Node.Tag as LayerTag;
            if (layerTag != null)
            {
                AddLayerContextItems(menu, layerTag.Layer);
            }
            else
            {
                var point = e.Node.Tag as DrawCoordinate;
                if (point != null)
                {
                    if (point.DrawShape != null)
                    {
                        SelectShapeForContext(point.DrawShape);
                    }

                    _canvas.SelectPoint(point);
                    AddPointContextItems(menu, point);
                    if (point.DrawShape != null)
                    {
                        ContextSeparator(menu);
                        AddShapeContextItems(menu, point.DrawShape);
                    }
                }
                else
                {
                    var shape = e.Node.Tag as DrawShape;
                    if (shape != null)
                    {
                        SelectShapeForContext(shape);
                        AddShapeContextItems(menu, shape);
                    }
                }
            }

            if (menu.Items.Count > 0)
            {
                menu.Show(_treeShapes, _treeShapes.PointToClient(Cursor.Position));
            }
        }

        private static string GetDroppedFile(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return null;
            }

            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null)
            {
                return null;
            }

            foreach (var file in files)
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".svg" || ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif" || ext == ".webp")
                {
                    return file;
                }
            }

            return null;
        }

        private void FormDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = GetDroppedFile(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void FormDragDrop(object sender, DragEventArgs e)
        {
            var file = GetDroppedFile(e);
            if (file == null)
            {
                return;
            }

            if (string.Equals(Path.GetExtension(file), ".svg", StringComparison.OrdinalIgnoreCase))
            {
                ImportSvgFile(file);
            }
            else
            {
                LoadImageBackground(file);
            }
        }

        private void ImportSvgFile(string fileName)
        {
            try
            {
                var text = File.ReadAllText(fileName);
                SaveUndo();
                if (!_document.ImportSvgText(text))
                {
                    MessageBox.Show(this, _l.DrawSvgNoShapes, _l.DrawImportSvg.TrimEnd('.'), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    _undoStack.RemoveAt(_undoStack.Count - 1);
                    UpdateUndoButtons();
                    return;
                }

                _canvas.ResetInteraction();
                _codePreviewDirty = true;
                var maxGroup = _document.Shapes.Max(s => s.GroupId);
                _canvas.SelectShapes(_document.Shapes.Where(s => s.GroupId != 0 && s.GroupId == maxGroup));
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

        private void UpdateStatus()
        {
            if (_labelStatusPosition == null)
            {
                return;
            }

            _labelStatusPosition.Text = FormattableString.Invariant($"{string.Format(_l.DrawPositionXY, (int)Math.Round(_lastPointer.X), (int)Math.Round(_lastPointer.Y))}");
            _labelStatusShapes.Text = string.Format(_l.DrawXShapes, _document.Shapes.Count) +
                (_canvas.SelectedShapes.Count > 0 ? " - " + _canvas.SelectedShapes.Count + " " + _l.DrawSelectedShape : string.Empty);
            _labelStatusPreview.Text = _previewStatusText;
            _labelStatusZoom.Text = _l.DrawZoom + " " + FormattableString.Invariant($"{_canvas.ZoomPercent:0}%");
            UpdateCodePreview();
        }

        private void UpdateCodePreview()
        {
            if (_labelCodePreview == null || !_codePreviewDirty)
            {
                return;
            }

            _codePreviewDirty = false;
            var code = _document.GenerateAssaCode();
            if (code.Length > 400)
            {
                code = code.Substring(0, 400) + "...";
            }

            _labelCodePreview.Text = code;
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
            else if (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back)
            {
                if (_canvas.ActiveShape != null)
                {
                    _canvas.RemoveLastDrawnPoint();
                }
                else
                {
                    _canvas.DeleteSelection();
                }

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
                TogglePreview();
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
            if (!_okPressed && !_closingConfirmed && _dirty)
            {
                var result = MessageBox.Show(this, _l.DrawDiscardChanges, _l.AssaDraw, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (result != DialogResult.Yes)
                {
                    e.Cancel = true;
                    base.OnFormClosing(e);
                    return;
                }

                _closingConfirmed = true;
            }

            StopAnimation();
            StopPreview();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            _animationTimer.Dispose();
            _previewTimer.Dispose();
            if (_previewImage != null)
            {
                _previewImage.Dispose();
                _previewImage = null;
            }

            if (_backgroundImage != null)
            {
                _backgroundImage.Dispose();
                _backgroundImage = null;
            }

            if (_boldTreeFont != null)
            {
                _boldTreeFont.Dispose();
                _boldTreeFont = null;
            }
        }

    }
}
