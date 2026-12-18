using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Controls
{
    /// <summary>
    /// GDI+ WinForms drawing canvas for ASSA Draw. Ported behaviourally from v5 AssaDrawCanvas
    /// without Avalonia: shape creation/editing, selection, move/scale/rotate, layers,
    /// animation preview, zoom/pan, grid and background image.
    /// </summary>
    public sealed class AssaDrawCanvas : Control
    {
        private const int RotateHandle = 8;
        private const float HandlePadding = 8;
        private const float RotateHandleDistance = 26;
        private const float DragSlop = 3;

        private readonly GdiAssaTextMeasurer _measurer = new GdiAssaTextMeasurer();

        private float _zoom = 1f;
        private float _panX;
        private float _panY;
        private bool _autoFit = true;
        private bool _needsFit = true;

        private Point _lastMouseScreen;
        private PointF _mouseCanvas;
        private bool _mouseInside;

        private bool _isPanning;
        private Point _panStartMouse;
        private float _panStartX;
        private float _panStartY;

        private DrawShape _activeShape;
        private DrawCoordinate _activePoint;

        private bool _rubberBand;
        private PointF _rubberStart;
        private PointF _rubberEnd;

        private bool _marquee;
        private PointF _marqueeStart;
        private PointF _marqueeEnd;
        private bool _marqueeAdditive;

        private DrawShape _pressedShape;
        private bool _pressedClickPending;

        private List<DrawShape> _dragShapes;
        private List<DrawShape> _dragOriginals;
        private PointF _dragStartCanvas;
        private bool _dragMoved;

        private DrawShape _dragPointShape;
        private DrawCoordinate _dragPoint;
        private PointF _dragPointOriginal;
        private bool _dragPointMoved;

        private int _transformHandle = -1;
        private List<DrawShape> _transformOriginals;
        private (float Left, float Top, float Right, float Bottom) _transformBounds;
        private PointF _transformStartCanvas;
        private float _transformStartAngle;
        private bool _transformStarted;
        private string _transformLabel;

        public AssaDrawCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            UpdateStyles();
            BackColor = Color.FromArgb(24, 25, 29);
            TabStop = true;
            Font = new Font("Segoe UI", 9f);
            DoubleBuffered = true;
        }

        public List<DrawShape> Shapes { get; set; } = new List<DrawShape>();
        public List<DrawShape> SelectedShapes { get; } = new List<DrawShape>();
        public int CanvasWidth { get; set; } = 1920;
        public int CanvasHeight { get; set; } = 1080;
        public int LineDurationMs { get; set; } = 2000;
        public DrawingTool CurrentTool { get; set; } = DrawingTool.Line;
        public Color LayerColor { get; set; } = Color.White;
        public int CurrentLayer { get; set; }
        public float NewShapeOutlineWidth { get; set; }
        public Color NewShapeOutlineColor { get; set; } = Color.Black;
        public bool ShowGrid { get; set; } = true;
        public bool SnapToGrid { get; set; }
        public int GridSize { get; set; } = 20;
        public ShapeLibraryItem InsertShapeItem { get; set; }
        public Image BackgroundImage { get; set; }
        public Image PreviewImage { get; set; }
        public double BackgroundOpacity { get; set; } = 1.0;
        public bool BackgroundStretch { get; set; }
        public double? AnimationTime { get; set; }
        public string DefaultText { get; set; } = "Text";

        public DrawShape ActiveShape { get { return _activeShape; } }
        public DrawCoordinate ActivePoint { get { return _activePoint; } }
        public DrawShape SelectedShape { get { return SelectedShapes.Count > 0 ? SelectedShapes[SelectedShapes.Count - 1] : null; } }
        public float ZoomPercent { get { return _zoom * 100f; } }

        public event EventHandler SelectionChanged;
        public event EventHandler BeforeEdit;
        public event EventHandler DocumentChanged;
        public event EventHandler<DrawShape> TextEditRequested;
        public event EventHandler<DrawShape> ShapeCreated;
        public event EventHandler<Color> ColorPicked;
        public event EventHandler<PointF> PointerCanvasMoved;
        public event EventHandler ToolChanged;

        public void InvalidateCanvas()
        {
            Invalidate();
        }

        public void FitToView(float padding = 24f)
        {
            if (CanvasWidth <= 0 || CanvasHeight <= 0 || ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return;
            }

            var availableWidth = Math.Max(20f, ClientSize.Width - padding * 2);
            var availableHeight = Math.Max(20f, ClientSize.Height - padding * 2);
            _zoom = Math.Min(availableWidth / CanvasWidth, availableHeight / CanvasHeight);
            if (_zoom <= 0.001f)
            {
                _zoom = 1f;
            }

            _panX = (ClientSize.Width - CanvasWidth * _zoom) / 2f;
            _panY = (ClientSize.Height - CanvasHeight * _zoom) / 2f;
            _autoFit = true;
            _needsFit = false;
            Invalidate();
        }

        public void ResetView()
        {
            FitToView();
        }

        public void ZoomIn()
        {
            ZoomAt(_zoom * 1.2f, new PointF(ClientSize.Width / 2f, ClientSize.Height / 2f));
        }

        public void ZoomOut()
        {
            ZoomAt(_zoom / 1.2f, new PointF(ClientSize.Width / 2f, ClientSize.Height / 2f));
        }

        public void ZoomAt(float zoom, PointF screenAnchor)
        {
            zoom = Math.Max(0.05f, Math.Min(20f, zoom));
            var canvasX = (screenAnchor.X - _panX) / _zoom;
            var canvasY = (screenAnchor.Y - _panY) / _zoom;
            _zoom = zoom;
            _panX = screenAnchor.X - canvasX * _zoom;
            _panY = screenAnchor.Y - canvasY * _zoom;
            _autoFit = false;
            Invalidate();
        }

        public PointF ToCanvasPoint(PointF screenPoint)
        {
            return new PointF((screenPoint.X - _panX) / _zoom, (screenPoint.Y - _panY) / _zoom);
        }

        public PointF ToScreenPoint(float x, float y)
        {
            return new PointF(_panX + x * _zoom, _panY + y * _zoom);
        }

        public PointF ToScreenPoint(PointF p)
        {
            return ToScreenPoint(p.X, p.Y);
        }

        private PointF Snap(PointF p)
        {
            if (!SnapToGrid || GridSize <= 0)
            {
                return p;
            }

            return new PointF((float)Math.Round(p.X / GridSize) * GridSize, (float)Math.Round(p.Y / GridSize) * GridSize);
        }

        private void RaiseBeforeEdit()
        {
            var handler = BeforeEdit;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void RaiseDocumentChanged()
        {
            var handler = DocumentChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void RaiseSelectionChanged()
        {
            var handler = SelectionChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void ClearSelection()
        {
            if (SelectedShapes.Count == 0 && _activePoint == null)
            {
                return;
            }

            SelectedShapes.Clear();
            _activePoint = null;
            RaiseSelectionChanged();
            Invalidate();
        }

        private void SetSelection(IEnumerable<DrawShape> shapes)
        {
            SelectedShapes.Clear();
            if (shapes != null)
            {
                foreach (var shape in shapes)
                {
                    if (shape != null && !SelectedShapes.Contains(shape))
                    {
                        SelectedShapes.Add(shape);
                    }
                }
            }

            _activePoint = null;
            RaiseSelectionChanged();
            Invalidate();
        }

        public void SelectAll()
        {
            SetSelection(Shapes.Where(s => !s.Hidden));
        }

        public void SelectShapes(IEnumerable<DrawShape> shapes)
        {
            SetSelection(shapes);
        }

        public void ResetInteraction()
        {
            _activeShape = null;
            _activePoint = null;
            _rubberBand = false;
            _marquee = false;
            _dragShapes = null;
            _dragOriginals = null;
            _dragPoint = null;
            _transformHandle = -1;
            _transformOriginals = null;
            SelectedShapes.Clear();
            Invalidate();
        }

        public void SelectPoint(DrawCoordinate point)
        {
            if (point == null)
            {
                return;
            }

            var shape = point.DrawShape;
            if (shape == null)
            {
                shape = Shapes.FirstOrDefault(s => s.Points.Contains(point));
            }

            SelectedShapes.Clear();
            if (shape != null && !SelectedShapes.Contains(shape))
            {
                SelectedShapes.Add(shape);
            }

            _activePoint = point;
            if (shape != null)
            {
                _activeShape = null;
            }

            RaiseSelectionChanged();
            Invalidate();
        }

        public bool GetHitInfo(Point screenPoint, out DrawShape hitShape, out DrawCoordinate hitPoint)
        {
            hitShape = null;
            hitPoint = null;
            var tolerance = 8f;
            for (var i = Shapes.Count - 1; i >= 0; i--)
            {
                var shape = Shapes[i];
                if (shape.Hidden || shape.IsTextBox)
                {
                    continue;
                }

                for (var p = shape.Points.Count - 1; p >= 0; p--)
                {
                    var sp = ToScreenPoint(shape.Points[p].X, shape.Points[p].Y);
                    if (Math.Abs(sp.X - screenPoint.X) <= tolerance && Math.Abs(sp.Y - screenPoint.Y) <= tolerance)
                    {
                        hitPoint = shape.Points[p];
                        hitShape = shape;
                        return true;
                    }
                }
            }

            var canvasPoint = ToCanvasPoint(new PointF(screenPoint.X, screenPoint.Y));
            hitShape = HitTestShape(canvasPoint, 6f / Math.Max(0.1f, _zoom));
            return hitShape != null;
        }

        private int GetMaxLayer()
        {
            var max = -1;
            foreach (var shape in Shapes)
            {
                if (shape.Layer > max)
                {
                    max = shape.Layer;
                }
            }

            return max;
        }

        private int GetLayerForColor(Color color)
        {
            if (CurrentLayer > GetMaxLayer())
            {
                return CurrentLayer;
            }

            foreach (var shape in Shapes)
            {
                if (!shape.IsEraser && !shape.IsTextBox && shape.ForeColor.ToArgb() == color.ToArgb())
                {
                    return shape.Layer;
                }
            }

            return GetMaxLayer() + 1;
        }

        private static Color ContrastColor(Color color)
        {
            var luminance = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
            return luminance > 140 ? Color.Black : Color.White;
        }

        private void SetToolInternal(DrawingTool tool)
        {
            CurrentTool = tool;
            var handler = ToolChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public void RemoveLastDrawnPoint()
        {
            if (_activeShape == null || _activeShape.Points.Count == 0)
            {
                return;
            }

            var count = _activeShape.Points.Count;
            var last = _activeShape.Points[count - 1];
            if (last.DrawType == DrawCoordinateType.BezierCurve && count >= 3 &&
                _activeShape.Points[count - 2].DrawType == DrawCoordinateType.BezierCurveSupport2 &&
                _activeShape.Points[count - 3].DrawType == DrawCoordinateType.BezierCurveSupport1)
            {
                _activeShape.Points.RemoveRange(count - 3, 3);
            }
            else
            {
                _activeShape.Points.RemoveAt(count - 1);
            }

            if (_activeShape.Points.Count == 0)
            {
                _activeShape = null;
                _activePoint = null;
                RaiseSelectionChanged();
            }
            else
            {
                _activePoint = _activeShape.Points[_activeShape.Points.Count - 1];
            }

            Invalidate();
        }

        public void CancelDrawing()
        {
            if (_activeShape != null)
            {
                _activeShape = null;
                _activePoint = null;
                _rubberBand = false;
                RaiseSelectionChanged();
                Invalidate();
                return;
            }

            if (_activePoint != null)
            {
                _activePoint = null;
                RaiseSelectionChanged();
                Invalidate();
                return;
            }

            ClearSelection();
        }

        public void CloseShape()
        {
            if (_activeShape == null)
            {
                return;
            }

            if (_activeShape.Points.Count >= 2)
            {
                RaiseBeforeEdit();
                Shapes.Add(_activeShape);
                SelectedShapes.Clear();
                SelectedShapes.Add(_activeShape);
                var created = _activeShape;
                _activeShape = null;
                _activePoint = null;
                RaiseSelectionChanged();
                RaiseDocumentChanged();
                var handler = ShapeCreated;
                if (handler != null)
                {
                    handler(this, created);
                }
            }
            else
            {
                _activeShape = null;
            }

            Invalidate();
        }

        public void DeleteSelection()
        {
            if (_activeShape != null)
            {
                CancelDrawing();
                return;
            }

            if (_activePoint != null && SelectedShapes.Count > 0)
            {
                DeleteActivePoint();
                return;
            }

            if (SelectedShapes.Count == 0)
            {
                return;
            }

            RaiseBeforeEdit();
            foreach (var shape in SelectedShapes.ToList())
            {
                Shapes.Remove(shape);
            }

            SelectedShapes.Clear();
            _activePoint = null;
            RaiseSelectionChanged();
            RaiseDocumentChanged();
            Invalidate();
        }

        public void DeleteActivePoint()
        {
            if (_activePoint == null)
            {
                return;
            }

            var point = _activePoint;
            var shape = point.DrawShape;
            if (shape == null || shape.Points.Count <= 2)
            {
                return;
            }

            if (point.DrawType == DrawCoordinateType.BezierCurveSupport1 || point.DrawType == DrawCoordinateType.BezierCurveSupport2)
            {
                return;
            }

            RaiseBeforeEdit();
            shape.RemovePoint(point);
            _activePoint = null;
            RaiseSelectionChanged();
            RaiseDocumentChanged();
            Invalidate();
        }

        public void NudgeSelection(float dx, float dy)
        {
            if (_activePoint != null)
            {
                RaiseBeforeEdit();
                _activePoint.X += dx;
                _activePoint.Y += dy;
            }
            else if (SelectedShapes.Count > 0)
            {
                RaiseBeforeEdit();
                foreach (var shape in SelectedShapes)
                {
                    shape.Offset(dx, dy);
                }
            }
            else
            {
                return;
            }

            RaiseDocumentChanged();
            Invalidate();
        }

        public void ToggleGrid()
        {
            ShowGrid = !ShowGrid;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_autoFit)
            {
                FitToView();
            }
            else
            {
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e.Delta > 0)
            {
                ZoomAt(_zoom * 1.15f, new PointF(e.X, e.Y));
            }
            else
            {
                ZoomAt(_zoom / 1.15f, new PointF(e.X, e.Y));
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _mouseInside = true;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _mouseInside = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            _lastMouseScreen = e.Location;
            _mouseCanvas = ToCanvasPoint(new PointF(e.X, e.Y));

            if (e.Button == MouseButtons.Middle)
            {
                _isPanning = true;
                _panStartMouse = e.Location;
                _panStartX = _panX;
                _panStartY = _panY;
                Capture = true;
                return;
            }

            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            var canvasPoint = Snap(_mouseCanvas);

            if (CurrentTool == DrawingTool.ColorPicker)
            {
                PickColor(canvasPoint);
                return;
            }

            if (CurrentTool == DrawingTool.Select)
            {
                HandleSelectMouseDown(e, canvasPoint);
                return;
            }

            if (CurrentTool == DrawingTool.Line || CurrentTool == DrawingTool.Bezier)
            {
                HandleLineBezierMouseDown(canvasPoint, e.Clicks > 1);
                return;
            }

            // Rectangle, circle, shape library and text: drag to define bounds (click uses default)
            _rubberBand = true;
            _rubberStart = canvasPoint;
            _rubberEnd = canvasPoint;
            _marquee = false;
            Capture = true;
            Invalidate();
        }

        private void HandleLineBezierMouseDown(PointF canvasPoint, bool doubleClick)
        {
            if (doubleClick && _activeShape != null)
            {
                CloseShape();
                return;
            }

            if (_activeShape == null)
            {
                _activeShape = new DrawShape
                {
                    Layer = GetLayerForColor(LayerColor),
                    ForeColor = LayerColor,
                    OutlineWidth = NewShapeOutlineWidth,
                    OutlineColor = NewShapeOutlineColor,
                };
                _activeShape.AddPoint(CurrentTool == DrawingTool.Bezier ? DrawCoordinateType.BezierCurve : DrawCoordinateType.Line,
                    canvasPoint.X, canvasPoint.Y, DrawSettings.PointColor);
                _activePoint = _activeShape.Points[0];
                RaiseSelectionChanged();
                Invalidate();
                return;
            }

            if (_activeShape.Points.Count > 2 && Distance(canvasPoint, _activeShape.Points[0].X, _activeShape.Points[0].Y) <= 10f / Math.Max(0.1f, _zoom))
            {
                CloseShape();
                return;
            }

            if (CurrentTool == DrawingTool.Bezier)
            {
                var previous = _activeShape.Points[_activeShape.Points.Count - 1];
                var cp1x = previous.X + (canvasPoint.X - previous.X) / 3f;
                var cp1y = previous.Y + (canvasPoint.Y - previous.Y) / 3f;
                var cp2x = previous.X + (canvasPoint.X - previous.X) * 2f / 3f;
                var cp2y = previous.Y + (canvasPoint.Y - previous.Y) * 2f / 3f;
                _activeShape.AddPoint(DrawCoordinateType.BezierCurveSupport1, cp1x, cp1y, DrawSettings.PointHelperColor);
                _activeShape.AddPoint(DrawCoordinateType.BezierCurveSupport2, cp2x, cp2y, DrawSettings.PointHelperColor);
                _activeShape.AddPoint(DrawCoordinateType.BezierCurve, canvasPoint.X, canvasPoint.Y, DrawSettings.PointColor);
            }
            else
            {
                _activeShape.AddPoint(DrawCoordinateType.Line, canvasPoint.X, canvasPoint.Y, DrawSettings.PointColor);
            }

            _activePoint = _activeShape.Points[_activeShape.Points.Count - 1];
            Invalidate();
        }

        private void HandleSelectMouseDown(MouseEventArgs e, PointF canvasPoint)
        {
            Capture = true;

            // Transform handles of current selection
            int handle;
            var targets = GetTransformTargets();
            var bounds = targets.Count > 0 ? GetUnionBounds(targets) : (Left: 0f, Top: 0f, Right: 0f, Bottom: 0f);
            handle = HitTestHandle(new PointF(e.X, e.Y), targets, bounds);
            if (handle >= 0)
            {
                _transformHandle = handle;
                _transformOriginals = targets.Select(s => s.Clone()).ToList();
                _transformBounds = bounds;
                _transformStartCanvas = canvasPoint;
                var center = GetSelectionCenter(bounds);
                _transformStartAngle = (float)(Math.Atan2(canvasPoint.Y - center.Y, canvasPoint.X - center.X) * 180 / Math.PI);
                _transformStarted = false;
                _transformLabel = null;
                _pressedShape = null;
                _pressedClickPending = false;
                return;
            }

            // Point editing on selected shapes
            DrawCoordinate point;
            DrawShape pointShape;
            HitTestPoint(new PointF(e.X, e.Y), out pointShape, out point);
            if (point != null)
            {
                _activePoint = point;
                _dragPoint = point;
                _dragPointShape = pointShape;
                _dragPointOriginal = new PointF(point.X, point.Y);
                _dragPointMoved = false;
                _pressedShape = null;
                _pressedClickPending = false;
                RaiseSelectionChanged();
                Invalidate();
                return;
            }

            // Shape hit test
            var hit = HitTestShape(canvasPoint, 6f / Math.Max(0.1f, _zoom));
            if (hit != null)
            {
                _pressedShape = hit;
                var modifiers = ModifierKeys;
                if ((modifiers & Keys.Shift) == Keys.Shift || (modifiers & Keys.Control) == Keys.Control)
                {
                    if (SelectedShapes.Contains(hit))
                    {
                        SelectedShapes.Remove(hit);
                    }
                    else
                    {
                        AddGroupOrShapeSelection(hit);
                    }

                    RaiseSelectionChanged();
                    Invalidate();
                    return;
                }

                if (!SelectedShapes.Contains(hit))
                {
                    SelectedShapes.Clear();
                    AddGroupOrShapeSelection(hit);
                    RaiseSelectionChanged();
                    Invalidate();
                }

                _dragShapes = SelectedShapes.Where(s => !s.Hidden && s.Points.Count > 0).ToList();
                _dragOriginals = _dragShapes.Select(s => s.Clone()).ToList();
                _dragStartCanvas = canvasPoint;
                _dragMoved = false;
                _pressedClickPending = true;
                _activePoint = null;
                return;
            }

            // Empty canvas: start marquee, clear selection unless additive
            var emptyModifiers = ModifierKeys;
            if ((emptyModifiers & Keys.Shift) != Keys.Shift && (emptyModifiers & Keys.Control) != Keys.Control)
            {
                SelectedShapes.Clear();
                _activePoint = null;
                RaiseSelectionChanged();
            }

            _marquee = true;
            _marqueeAdditive = (emptyModifiers & Keys.Shift) == Keys.Shift || (emptyModifiers & Keys.Control) == Keys.Control;
            _marqueeStart = canvasPoint;
            _marqueeEnd = canvasPoint;
            _pressedShape = null;
            _pressedClickPending = false;
            Invalidate();
        }

        private void AddGroupOrShapeSelection(DrawShape shape)
        {
            if (shape.GroupId != 0)
            {
                foreach (var member in Shapes.Where(s => s.GroupId == shape.GroupId && !s.Hidden))
                {
                    if (!SelectedShapes.Contains(member))
                    {
                        SelectedShapes.Add(member);
                    }
                }
            }
            else if (!SelectedShapes.Contains(shape))
            {
                SelectedShapes.Add(shape);
            }
        }

        private void HitTestPoint(PointF screenPoint, out DrawShape shape, out DrawCoordinate point)
        {
            shape = null;
            point = null;
            var tolerance = 8f;
            for (var i = SelectedShapes.Count - 1; i >= 0; i--)
            {
                var candidateShape = SelectedShapes[i];
                if (candidateShape.IsTextBox)
                {
                    continue;
                }

                for (var p = candidateShape.Points.Count - 1; p >= 0; p--)
                {
                    var candidate = candidateShape.Points[p];
                    var sp = ToScreenPoint(candidate.X, candidate.Y);
                    if (Math.Abs(sp.X - screenPoint.X) <= tolerance && Math.Abs(sp.Y - screenPoint.Y) <= tolerance)
                    {
                        shape = candidateShape;
                        point = candidate;
                        return;
                    }
                }
            }
        }

        private DrawShape HitTestShape(PointF canvasPoint, float tolerance)
        {
            for (var i = Shapes.Count - 1; i >= 0; i--)
            {
                var shape = Shapes[i];
                if (shape.Hidden || shape.Points.Count == 0)
                {
                    continue;
                }

                if (shape.IsTextBox)
                {
                    var b = shape.GetBounds();
                    if (canvasPoint.X >= b.Left - tolerance && canvasPoint.X <= b.Right + tolerance &&
                        canvasPoint.Y >= b.Top - tolerance && canvasPoint.Y <= b.Bottom + tolerance)
                    {
                        return shape;
                    }

                    continue;
                }

                if (shape.HitTest(canvasPoint.X, canvasPoint.Y, tolerance))
                {
                    return shape;
                }
            }

            return null;
        }

        private void PickColor(PointF canvasPoint)
        {
            var hit = HitTestShape(canvasPoint, 4f / Math.Max(0.1f, _zoom));
            var color = hit != null ? hit.ForeColor : DrawSettings.BackgroundColor;
            LayerColor = color;
            var handler = ColorPicked;
            if (handler != null)
            {
                handler(this, color);
            }
        }

        private List<DrawShape> GetTransformTargets()
        {
            if (SelectedShapes.Count > 1)
            {
                return SelectedShapes.Where(s => !s.Hidden && s.Points.Count > 0 && !s.IsTextBox).ToList();
            }

            if (SelectedShapes.Count == 1)
            {
                var shape = SelectedShapes[0];
                return !shape.Hidden && shape.Points.Count > 0 && Shapes.Contains(shape) ? new List<DrawShape> { shape } : new List<DrawShape>();
            }

            return new List<DrawShape>();
        }

        private static (float Left, float Top, float Right, float Bottom) GetUnionBounds(List<DrawShape> shapes)
        {
            var bounds = shapes[0].GetBounds();
            for (var i = 1; i < shapes.Count; i++)
            {
                var b = shapes[i].GetBounds();
                bounds = (Math.Min(bounds.Left, b.Left), Math.Min(bounds.Top, b.Top), Math.Max(bounds.Right, b.Right), Math.Max(bounds.Bottom, b.Bottom));
            }

            return bounds;
        }

        private static PointF GetSelectionCenter((float Left, float Top, float Right, float Bottom) bounds)
        {
            return new PointF((bounds.Left + bounds.Right) / 2f, (bounds.Top + bounds.Bottom) / 2f);
        }

        private RectangleF GetSelectionScreenRect((float Left, float Top, float Right, float Bottom) bounds)
        {
            var tl = ToScreenPoint(bounds.Left, bounds.Top);
            var br = ToScreenPoint(bounds.Right, bounds.Bottom);
            return new RectangleF(tl.X - HandlePadding, tl.Y - HandlePadding, br.X - tl.X + HandlePadding * 2, br.Y - tl.Y + HandlePadding * 2);
        }

        private static PointF[] GetHandleScreenPositions(RectangleF r)
        {
            var cx = r.Left + r.Width / 2f;
            var cy = r.Top + r.Height / 2f;
            return new[]
            {
                new PointF(r.Left, r.Top),
                new PointF(cx, r.Top),
                new PointF(r.Right, r.Top),
                new PointF(r.Right, cy),
                new PointF(r.Right, r.Bottom),
                new PointF(cx, r.Bottom),
                new PointF(r.Left, r.Bottom),
                new PointF(r.Left, cy),
                new PointF(cx, r.Top - RotateHandleDistance),
            };
        }

        private int HitTestHandle(PointF screenPoint, List<DrawShape> targets, (float Left, float Top, float Right, float Bottom) bounds)
        {
            if (targets == null || targets.Count == 0)
            {
                return -1;
            }

            if (bounds.Right - bounds.Left < 0.01f && bounds.Bottom - bounds.Top < 0.01f)
            {
                return -1;
            }

            var handles = GetHandleScreenPositions(GetSelectionScreenRect(bounds));
            for (var i = handles.Length - 1; i >= 0; i--)
            {
                if (Math.Abs(handles[i].X - screenPoint.X) <= 8 && Math.Abs(handles[i].Y - screenPoint.Y) <= 8)
                {
                    return i;
                }
            }

            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _lastMouseScreen = e.Location;
            _mouseCanvas = ToCanvasPoint(new PointF(e.X, e.Y));
            var canvasPoint = Snap(_mouseCanvas);
            var moved = PointerCanvasMoved;
            if (moved != null)
            {
                moved(this, _mouseCanvas);
            }

            if (_isPanning)
            {
                _panX = _panStartX + (e.X - _panStartMouse.X);
                _panY = _panStartY + (e.Y - _panStartMouse.Y);
                Invalidate();
                return;
            }

            if (_transformHandle >= 0 && _transformOriginals != null)
            {
                ApplyTransform(canvasPoint);
                return;
            }

            if (_dragPoint != null)
            {
                var distance = Distance(canvasPoint, _dragPointOriginal.X, _dragPointOriginal.Y);
                if (!_dragPointMoved && distance * _zoom > DragSlop)
                {
                    RaiseBeforeEdit();
                    _dragPointMoved = true;
                }

                if (_dragPointMoved)
                {
                    var point = Snap(canvasPoint);
                    _dragPoint.X = point.X;
                    _dragPoint.Y = point.Y;
                    Invalidate();
                }

                return;
            }

            if (_dragShapes != null && _dragOriginals != null)
            {
                var dx = canvasPoint.X - _dragStartCanvas.X;
                var dy = canvasPoint.Y - _dragStartCanvas.Y;
                if (!_dragMoved && Math.Sqrt(dx * dx + dy * dy) * _zoom > DragSlop)
                {
                    RaiseBeforeEdit();
                    _dragMoved = true;
                    _pressedClickPending = false;
                }

                if (_dragMoved)
                {
                    ApplyMove(dx, dy);
                }

                return;
            }

            if (_marquee)
            {
                _marqueeEnd = canvasPoint;
                UpdateMarqueeSelection();
                Invalidate();
                return;
            }

            if (_rubberBand)
            {
                _rubberEnd = canvasPoint;
                Invalidate();
                return;
            }

            if (CurrentTool == DrawingTool.Line || CurrentTool == DrawingTool.Bezier)
            {
                Invalidate();
            }
            else if (_mouseInside && CurrentTool == DrawingTool.Select)
            {
                Invalidate();
            }
        }

        private void ApplyMove(float dx, float dy)
        {
            for (var i = 0; i < _dragShapes.Count && i < _dragOriginals.Count; i++)
            {
                var shape = _dragShapes[i];
                var original = _dragOriginals[i];
                for (var p = 0; p < shape.Points.Count && p < original.Points.Count; p++)
                {
                    shape.Points[p].X = original.Points[p].X + dx;
                    shape.Points[p].Y = original.Points[p].Y + dy;
                }

                if (shape.TextFrame.HasValue && original.TextFrame.HasValue)
                {
                    var frame = original.TextFrame.Value;
                    shape.TextFrame = new DrawTextFrame(frame.CenterX + dx, frame.CenterY + dy, frame.Width, frame.Height, frame.Angle);
                }
            }

            Invalidate();
        }

        private void ApplyTransform(PointF canvasPoint)
        {
            if (_transformHandle == RotateHandle)
            {
                var center = GetSelectionCenter(_transformBounds);
                var angle = (float)(Math.Atan2(canvasPoint.Y - center.Y, canvasPoint.X - center.X) * 180 / Math.PI);
                var delta = angle - _transformStartAngle;
                if ((ModifierKeys & Keys.Shift) == Keys.Shift)
                {
                    delta = (float)Math.Round(delta / 15f) * 15f;
                }

                if (!_transformStarted)
                {
                    if (Math.Abs(delta) < 0.25f)
                    {
                        return;
                    }

                    RaiseBeforeEdit();
                    _transformStarted = true;
                }

                _transformLabel = string.Format("{0:0.#}Ã‚Â°", delta);
                var radians = delta * (float)Math.PI / 180f;
                var cos = (float)Math.Cos(radians);
                var sin = (float)Math.Sin(radians);
                Func<float, float, (float X, float Y)> map = (x, y) =>
                {
                    var px = x - center.X;
                    var py = y - center.Y;
                    return (center.X + px * cos - py * sin, center.Y + px * sin + py * cos);
                };
                ApplyMapToOriginals(map);
                Invalidate();
                return;
            }

            var bounds = _transformBounds;
            var start = _transformStartCanvas;
            var dxStart = canvasPoint.X - start.X;
            var dyStart = canvasPoint.Y - start.Y;
            if (!_transformStarted && (Math.Abs(dxStart) * _zoom > DragSlop || Math.Abs(dyStart) * _zoom > DragSlop))
            {
                RaiseBeforeEdit();
                _transformStarted = true;
            }

            if (!_transformStarted)
            {
                return;
            }

            var width = Math.Max(0.01f, bounds.Right - bounds.Left);
            var height = Math.Max(0.01f, bounds.Bottom - bounds.Top);
            float scaleX = 1f;
            float scaleY = 1f;
            float anchorX = bounds.Left;
            float anchorY = bounds.Top;

            switch (_transformHandle)
            {
                case 0: // TL
                    anchorX = bounds.Right;
                    anchorY = bounds.Bottom;
                    scaleX = (anchorX - canvasPoint.X) / width;
                    scaleY = (anchorY - canvasPoint.Y) / height;
                    break;
                case 1: // TC
                    anchorX = bounds.Left;
                    anchorY = bounds.Bottom;
                    scaleY = (anchorY - canvasPoint.Y) / height;
                    break;
                case 2: // TR
                    anchorX = bounds.Left;
                    anchorY = bounds.Bottom;
                    scaleX = (canvasPoint.X - anchorX) / width;
                    scaleY = (anchorY - canvasPoint.Y) / height;
                    break;
                case 3: // MR
                    anchorX = bounds.Left;
                    anchorY = bounds.Top;
                    scaleX = (canvasPoint.X - anchorX) / width;
                    break;
                case 4: // BR
                    anchorX = bounds.Left;
                    anchorY = bounds.Top;
                    scaleX = (canvasPoint.X - anchorX) / width;
                    scaleY = (canvasPoint.Y - anchorY) / height;
                    break;
                case 5: // BC
                    anchorX = bounds.Left;
                    anchorY = bounds.Top;
                    scaleY = (canvasPoint.Y - anchorY) / height;
                    break;
                case 6: // BL
                    anchorX = bounds.Right;
                    anchorY = bounds.Top;
                    scaleX = (anchorX - canvasPoint.X) / width;
                    scaleY = (canvasPoint.Y - anchorY) / height;
                    break;
                case 7: // ML
                    anchorX = bounds.Right;
                    anchorY = bounds.Top;
                    scaleX = (anchorX - canvasPoint.X) / width;
                    break;
            }

            if (scaleX < 0.01f)
            {
                scaleX = 0.01f;
            }

            if (scaleY < 0.01f)
            {
                scaleY = 0.01f;
            }

            if ((ModifierKeys & Keys.Shift) == Keys.Shift && (_transformHandle == 0 || _transformHandle == 2 || _transformHandle == 4 || _transformHandle == 6))
            {
                var uniform = Math.Max(scaleX, scaleY);
                scaleX = uniform;
                scaleY = uniform;
            }

            _transformLabel = string.Format("{0:0.#} Ãƒâ€” {1:0.#}", scaleX, scaleY);
            var sx = scaleX;
            var sy = scaleY;
            var ax = anchorX;
            var ay = anchorY;
            Func<float, float, (float X, float Y)> scaleMap = (x, y) => (ax + (x - ax) * sx, ay + (y - ay) * sy);
            ApplyMapToOriginals(scaleMap);
            Invalidate();
        }

        private void ApplyMapToOriginals(Func<float, float, (float X, float Y)> map)
        {
            var targets = GetTransformTargets();
            for (var i = 0; i < targets.Count && i < _transformOriginals.Count; i++)
            {
                var shape = targets[i];
                var original = _transformOriginals[i];
                for (var p = 0; p < shape.Points.Count && p < original.Points.Count; p++)
                {
                    var mapped = map(original.Points[p].X, original.Points[p].Y);
                    shape.Points[p].X = mapped.X;
                    shape.Points[p].Y = mapped.Y;
                }

                shape.TextFrame = original.TextFrame;
                shape.TransformText(map, false);
            }
        }

        private void UpdateMarqueeSelection()
        {
            var left = Math.Min(_marqueeStart.X, _marqueeEnd.X);
            var top = Math.Min(_marqueeStart.Y, _marqueeEnd.Y);
            var right = Math.Max(_marqueeStart.X, _marqueeEnd.X);
            var bottom = Math.Max(_marqueeStart.Y, _marqueeEnd.Y);
            if (!_marqueeAdditive)
            {
                SelectedShapes.Clear();
            }

            foreach (var shape in Shapes)
            {
                if (shape.Hidden)
                {
                    continue;
                }

                var b = shape.GetBounds();
                if (b.Right >= left && b.Left <= right && b.Bottom >= top && b.Top <= bottom)
                {
                    if (!SelectedShapes.Contains(shape))
                    {
                        SelectedShapes.Add(shape);
                    }
                }
            }

            RaiseSelectionChanged();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            if (_isPanning && e.Button == MouseButtons.Middle)
            {
                _isPanning = false;
                Capture = false;
                return;
            }

            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            var canvasPoint = Snap(_mouseCanvas);

            if (_transformHandle >= 0)
            {
                if (_transformStarted)
                {
                    RaiseDocumentChanged();
                }

                _transformHandle = -1;
                _transformOriginals = null;
                _transformStarted = false;
                _transformLabel = null;
                Capture = false;
                Invalidate();
                return;
            }

            if (_dragPoint != null)
            {
                if (_dragPointMoved)
                {
                    RaiseDocumentChanged();
                }

                _dragPoint = null;
                _dragPointShape = null;
                _dragPointMoved = false;
                Capture = false;
                Invalidate();
                return;
            }

            if (_dragShapes != null)
            {
                if (_dragMoved)
                {
                    RaiseDocumentChanged();
                }

                _dragShapes = null;
                _dragOriginals = null;
                _dragMoved = false;
                _pressedClickPending = false;
                Capture = false;
                Invalidate();
                return;
            }

            if (_marquee)
            {
                _marquee = false;
                Capture = false;
                Invalidate();
                return;
            }

            if (_rubberBand)
            {
                _rubberBand = false;
                Capture = false;
                CreateShapeFromRubberBand(_rubberStart, canvasPoint);
                Invalidate();
                return;
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && (CurrentTool == DrawingTool.Line || CurrentTool == DrawingTool.Bezier) && _activeShape != null)
            {
                CloseShape();
            }
        }

        private void CreateShapeFromRubberBand(PointF start, PointF end)
        {
            if (CurrentTool == DrawingTool.Shape)
            {
                PlaceLibraryShape(start, end);
                return;
            }

            if (CurrentTool == DrawingTool.Text)
            {
                var left = Math.Min(start.X, end.X);
                var top = Math.Min(start.Y, end.Y);
                var width = Math.Abs(end.X - start.X);
                var height = Math.Abs(end.Y - start.Y);
                if (width < 8 || height < 8)
                {
                    width = CanvasWidth * 0.4f;
                    height = CanvasHeight * 0.12f;
                    left = start.X - width / 2f;
                    top = start.Y - height / 2f;
                }

                var layer = GetMaxLayer() + 1;
                var textBox = AssaDrawDocument.MakeRectangle(left, top, width, height, layer, LayerColor);
                textBox.IsTextBox = true;
                textBox.Text = DefaultText;
                textBox.TextColor = LayerColor;
                textBox.FontSize = Math.Max(AssaTextLayout.MinFontSize, (float)Math.Round(CanvasHeight / 16f));
                textBox.OutlineWidth = 2;
                textBox.OutlineColor = Color.Black;
                textBox.SetTextBounds(left, top, left + width, top + height);
                RaiseBeforeEdit();
                Shapes.Add(textBox);
                SelectedShapes.Clear();
                SelectedShapes.Add(textBox);
                _activePoint = null;
                RaiseSelectionChanged();
                RaiseDocumentChanged();
                SetToolInternal(DrawingTool.Select);
                var textHandler = TextEditRequested;
                if (textHandler != null)
                {
                    textHandler(this, textBox);
                }

                var createdTextHandler = ShapeCreated;
                if (createdTextHandler != null)
                {
                    createdTextHandler(this, textBox);
                }

                return;
            }

            var layerForShape = GetLayerForColor(LayerColor);
            DrawShape shape;
            if (CurrentTool == DrawingTool.Rectangle)
            {
                var left = Math.Min(start.X, end.X);
                var top = Math.Min(start.Y, end.Y);
                var width = Math.Abs(end.X - start.X);
                var height = Math.Abs(end.Y - start.Y);
                if (width < 3 || height < 3)
                {
                    width = 100;
                    height = 100;
                    left = start.X;
                    top = start.Y;
                }

                shape = AssaDrawDocument.MakeRectangle(left, top, width, height, layerForShape, LayerColor);
            }
            else if (CurrentTool == DrawingTool.Circle)
            {
                var left = Math.Min(start.X, end.X);
                var top = Math.Min(start.Y, end.Y);
                var width = Math.Abs(end.X - start.X);
                var height = Math.Abs(end.Y - start.Y);
                if (width < 3 || height < 3)
                {
                    width = 100;
                    height = 100;
                    left = start.X;
                    top = start.Y;
                }

                shape = MakeEllipse(left + width / 2f, top + height / 2f, width / 2f, height / 2f, layerForShape, LayerColor);
            }
            else
            {
                return;
            }

            shape.OutlineWidth = NewShapeOutlineWidth;
            shape.OutlineColor = NewShapeOutlineColor;
            RaiseBeforeEdit();
            Shapes.Add(shape);
            SelectedShapes.Clear();
            SelectedShapes.Add(shape);
            _activePoint = null;
            RaiseSelectionChanged();
            RaiseDocumentChanged();
            var handler = ShapeCreated;
            if (handler != null)
            {
                handler(this, shape);
            }
        }

        private static DrawShape MakeEllipse(float cx, float cy, float rx, float ry, int layer, Color color)
        {
            var shape = new DrawShape { Layer = layer, ForeColor = color };
            if (rx < 1f)
            {
                rx = 1f;
            }

            if (ry < 1f)
            {
                ry = 1f;
            }

            const float kappa = 0.5522847498f;
            var ox = rx * kappa;
            var oy = ry * kappa;
            shape.AddPoint(DrawCoordinateType.BezierCurve, cx, cy - ry, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport1, cx + ox, cy - ry, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport2, cx + rx, cy - oy, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurve, cx + rx, cy, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport1, cx + rx, cy + oy, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport2, cx + ox, cy + ry, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurve, cx, cy + ry, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport1, cx - ox, cy + ry, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport2, cx - rx, cy + oy, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurve, cx - rx, cy, DrawSettings.PointColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport1, cx - rx, cy - oy, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurveSupport2, cx - ox, cy - ry, DrawSettings.PointHelperColor);
            shape.AddPoint(DrawCoordinateType.BezierCurve, cx, cy - ry, DrawSettings.PointColor);
            return shape;
        }

        private void PlaceLibraryShape(PointF start, PointF end)
        {
            if (InsertShapeItem == null)
            {
                return;
            }

            var item = InsertShapeItem;
            var width = Math.Abs(end.X - start.X);
            var height = Math.Abs(end.Y - start.Y);
            var x = Math.Min(start.X, end.X);
            var y = Math.Min(start.Y, end.Y);
            if (width < 4 || height < 4)
            {
                width = CanvasWidth / 5f;
                height = width * item.AspectRatio;
                if (height > CanvasHeight / 3f)
                {
                    height = CanvasHeight / 3f;
                    width = item.AspectRatio > 0.001f ? height / item.AspectRatio : CanvasWidth / 5f;
                }

                x = start.X - width / 2f;
                y = start.Y - height / 2f;
            }

            var firstLayer = Shapes.Count == 0 ? 0 : Shapes.Max(s => s.Layer) + 1;
            var groupId = 0;
            var shapes = item.CreateShapes(x, y, width, height, LayerColor, firstLayer);
            if (shapes.Count == 0)
            {
                return;
            }

            if (shapes.Count > 1)
            {
                var maxGroup = 0;
                foreach (var existing in Shapes)
                {
                    if (existing.GroupId > maxGroup)
                    {
                        maxGroup = existing.GroupId;
                    }
                }

                groupId = maxGroup + 1;
            }

            var defaultFontSize = Math.Max(AssaTextLayout.MinFontSize, (float)Math.Round(CanvasHeight / 20f));
            foreach (var shape in shapes)
            {
                shape.TextColor = ContrastColor(shape.ForeColor);
                shape.FontSize = defaultFontSize;
                shape.GroupId = groupId;
                var applies = !item.AnimatedColor.HasValue || shape.ForeColor.ToArgb() == item.AnimatedColor.Value.ToArgb();
                shape.Animation = applies && item.Animation != null ? item.Animation.Clone() : null;
            }

            RaiseBeforeEdit();
            Shapes.AddRange(shapes);
            SelectedShapes.Clear();
            SelectedShapes.AddRange(shapes);
            _activePoint = null;
            RaiseSelectionChanged();
            RaiseDocumentChanged();
            SetToolInternal(DrawingTool.Select);
            var handler = ShapeCreated;
            if (handler != null)
            {
                if (item.TextArea.HasValue)
                {
                    var host = shapes.FirstOrDefault(s => s.HasText || s.TextFrame.HasValue) ?? shapes[0];
                    handler(this, host);
                }
                else
                {
                    handler(this, shapes[0]);
                }
            }
        }

        private static float Distance(PointF a, float bx, float by)
        {
            var dx = a.X - bx;
            var dy = a.Y - by;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            if (_zoom <= 0.001f || _needsFit)
            {
                FitToView();
            }

            var canvasRect = new RectangleF(_panX, _panY, CanvasWidth * _zoom, CanvasHeight * _zoom);

            // Drop shadow
            using (var shadow = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
            {
                g.FillRectangle(shadow, canvasRect.X + 7, canvasRect.Y + 7, canvasRect.Width, canvasRect.Height);
            }

            using (var canvasBrush = new SolidBrush(DrawSettings.BackgroundColor))
            {
                g.FillRectangle(canvasBrush, canvasRect);
            }

            if (BackgroundImage != null)
            {
                DrawBackgroundImage(g, canvasRect);
            }

            if (ShowGrid)
            {
                DrawGrid(g, canvasRect);
            }

            if (PreviewImage != null)
            {
                try
                {
                    g.DrawImage(PreviewImage, canvasRect);
                }
                catch
                {
                    // ignore unreadable preview image
                }
            }

            // Draw shapes: animated preview or editing view
            if (AnimationTime.HasValue)
            {
                DrawAnimatedShapes(g);
            }
            else
            {
                DrawEditingShapes(g);
                DrawActiveShapePreview(g);
                DrawSelectionOverlay(g);
                DrawMarquee(g);
                DrawRubberBandPreview(g);
            }

            using (var borderPen = new Pen(DrawSettings.ScreenSizeColor, 1f))
            {
                g.DrawRectangle(borderPen, canvasRect.X, canvasRect.Y, canvasRect.Width, canvasRect.Height);
            }

            if (_mouseInside && AnimationTime == null && CurrentTool == DrawingTool.Select && _transformHandle < 0)
            {
                // mouse hover cue only; actual cursor set in OnMouseMove could be added later
            }
        }

        private void DrawBackgroundImage(Graphics g, RectangleF canvasRect)
        {
            try
            {
                RectangleF target;
                if (BackgroundStretch)
                {
                    target = canvasRect;
                }
                else
                {
                    var scale = Math.Min(canvasRect.Width / BackgroundImage.Width, canvasRect.Height / BackgroundImage.Height);
                    var w = BackgroundImage.Width * scale;
                    var h = BackgroundImage.Height * scale;
                    target = new RectangleF(canvasRect.X + (canvasRect.Width - w) / 2f, canvasRect.Y + (canvasRect.Height - h) / 2f, w, h);
                }

                if (BackgroundOpacity >= 0.999)
                {
                    g.DrawImage(BackgroundImage, target);
                }
                else
                {
                    using (var attributes = new ImageAttributes())
                    {
                        var matrix = new ColorMatrix();
                        matrix.Matrix33 = (float)Math.Max(0, Math.Min(1, BackgroundOpacity));
                        attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                        g.DrawImage(BackgroundImage, Rectangle.Round(target), 0, 0, BackgroundImage.Width, BackgroundImage.Height, GraphicsUnit.Pixel, attributes);
                    }
                }
            }
            catch
            {
                // ignore unreadable/unsupported background image
            }
        }

        private void DrawGrid(Graphics g, RectangleF canvasRect)
        {
            if (GridSize <= 0)
            {
                return;
            }

            var step = GridSize * _zoom;
            if (step < 4f)
            {
                return;
            }

            using (var pen = new Pen(DrawSettings.GridColor, 1f))
            {
                var x = _panX;
                while (x <= canvasRect.Right + 0.5f)
                {
                    g.DrawLine(pen, (float)x, canvasRect.Top, (float)x, canvasRect.Bottom);
                    x += step;
                }

                var y = _panY;
                while (y <= canvasRect.Bottom + 0.5f)
                {
                    g.DrawLine(pen, canvasRect.Left, (float)y, canvasRect.Right, (float)y);
                    y += step;
                }
            }
        }

        private void DrawAnimatedShapes(Graphics g)
        {
            var time = AnimationTime ?? 0;
            foreach (var layerGroup in Shapes.Where(s => !s.Hidden).GroupBy(s => s.Layer).OrderBy(gr => gr.Key))
            {
                var layerShapes = layerGroup.ToList();
                var styleShape = layerShapes.FirstOrDefault(s => !s.IsEraser && !s.IsTextBox) ?? layerShapes.FirstOrDefault(s => !s.IsEraser);
                var animation = styleShape == null ? null : GetLayerAnimation(layerShapes);
                var state = DrawAnimationState.Rest;
                if (animation != null && styleShape != null)
                {
                    var bounds = GetAnimationBounds(layerShapes, styleShape);
                    var anchor = new PointF((bounds.Left + bounds.Right) / 2f, (bounds.Top + bounds.Bottom) / 2f);
                    state = animation.GetState(time, LineDurationMs, bounds, CanvasWidth, CanvasHeight);
                    var center = ToScreenPoint(anchor);
                    var saved = g.Save();
                    if (state != DrawAnimationState.Rest)
                    {
                        g.TranslateTransform(center.X, center.Y);
                        g.ScaleTransform(Math.Max(0.001f, state.Scale), Math.Max(0.001f, state.Scale));
                        g.RotateTransform(state.Rotation);
                        g.TranslateTransform(-center.X + state.Dx * _zoom, -center.Y + state.Dy * _zoom);
                    }

                    DrawLayer(g, layerShapes, false);
                    g.Restore(saved);
                }
                else
                {
                    var saved = g.Save();
                    DrawLayer(g, layerShapes, false);
                    g.Restore(saved);
                }
            }
        }

        private static DrawAnimation GetLayerAnimation(List<DrawShape> layerShapes)
        {
            foreach (var shape in layerShapes)
            {
                if (shape.Animation != null && !shape.Animation.IsNone)
                {
                    return shape.Animation;
                }
            }

            return null;
        }

        private static (float Left, float Top, float Right, float Bottom) GetAnimationBounds(List<DrawShape> layerShapes, DrawShape styleShape)
        {
            IEnumerable<DrawShape> members;
            if (styleShape.GroupId != 0)
            {
                var groupShapes = new List<DrawShape>();
                foreach (var shape in layerShapes)
                {
                    if (shape.GroupId == styleShape.GroupId && !shape.IsEraser)
                    {
                        groupShapes.Add(shape);
                    }
                }

                members = groupShapes.Count > 0 ? groupShapes : new List<DrawShape> { styleShape };
            }
            else
            {
                members = layerShapes.Where(s => s.Layer == styleShape.Layer && !s.IsEraser).ToList();
            }

            return DrawShape.GetBounds(members);
        }

        private void DrawEditingShapes(Graphics g)
        {
            foreach (var layerGroup in Shapes.Where(s => !s.Hidden).GroupBy(s => s.Layer).OrderBy(gr => gr.Key))
            {
                DrawLayer(g, layerGroup.ToList(), true);
            }

            foreach (var shape in Shapes)
            {
                if (shape.Hidden || shape.Points.Count == 0)
                {
                    continue;
                }

                var isSelected = SelectedShapes.Contains(shape);
                var color = shape.IsEraser && !isSelected ? Color.DarkOrange : isSelected ? Color.FromArgb(0, 170, 255) : DrawSettings.ShapeLineColor;
                var penWidth = isSelected ? 2f : 1.5f;
                using (var path = BuildShapePath(shape, shape.Points.Count > 2))
                using (var pen = new Pen(color, penWidth))
                {
                    pen.LineJoin = LineJoin.Round;
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    if (shape.IsEraser)
                    {
                        pen.DashStyle = DashStyle.Dash;
                    }

                    if (shape.IsTextBox)
                    {
                        using (var textPen = new Pen(isSelected || shape == _activeShape ? Color.FromArgb(0, 170, 255) : Color.FromArgb(150, 200, 200, 200), isSelected ? 1.5f : 1f))
                        {
                            textPen.DashStyle = DashStyle.Dash;
                            g.DrawPath(textPen, path);
                        }
                    }
                    else
                    {
                        g.DrawPath(pen, path);
                    }
                }

                if ((isSelected || shape == _activeShape) && shape.HasText)
                {
                    DrawTextFrameGuide(g, shape);
                }
            }
        }

        private void DrawLayer(Graphics g, List<DrawShape> layer, bool outlineMode)
        {
            var drawShapes = layer.Where(s => !s.IsEraser && !s.IsTextBox && s.Points.Count > 0).ToList();
            if (drawShapes.Count > 0)
            {
                using (var drawPath = new GraphicsPath(FillMode.Winding))
                {
                    foreach (var shape in drawShapes)
                    {
                        AddShapeFigure(drawPath, shape, shape.Points.Count > 2);
                    }

                    var styleShape = drawShapes[0];
                    var eraserShapes = layer.Where(s => s.IsEraser && !s.IsTextBox && s.Points.Count > 0).ToList();
                    if (eraserShapes.Count > 0)
                    {
                        using (var erasePath = new GraphicsPath(FillMode.Winding))
                        {
                            foreach (var eraser in eraserShapes)
                            {
                                AddShapeFigure(erasePath, eraser, eraser.Points.Count > 2);
                            }

                            using (var region = new Region(drawPath))
                            {
                                region.Exclude(erasePath);
                                if (styleShape.OutlineWidth > 0)
                                {
                                    var outlineColor = styleShape.OutlineColor;
                                    using (var pen = new Pen(Color.FromArgb((int)Math.Round(outlineColor.A * 215 / 255.0), outlineColor.R, outlineColor.G, outlineColor.B), Math.Max(1f, styleShape.OutlineWidth * 2f * _zoom)))
                                    {
                                        pen.LineJoin = LineJoin.Round;
                                        g.DrawPath(pen, drawPath);
                                    }
                                }

                                var color = styleShape.ForeColor;
                                using (var brush = new SolidBrush(Color.FromArgb((int)Math.Round(color.A * 215 / 255.0), color.R, color.G, color.B)))
                                {
                                    g.FillRegion(brush, region);
                                }
                            }
                        }
                    }
                    else
                    {
                        if (styleShape.OutlineWidth > 0)
                        {
                            var outlineColor = styleShape.OutlineColor;
                            using (var pen = new Pen(Color.FromArgb((int)Math.Round(outlineColor.A * 215 / 255.0), outlineColor.R, outlineColor.G, outlineColor.B), Math.Max(1f, styleShape.OutlineWidth * 2f * _zoom)))
                            {
                                pen.LineJoin = LineJoin.Round;
                                g.DrawPath(pen, drawPath);
                            }
                        }

                        var color = styleShape.ForeColor;
                        using (var brush = new SolidBrush(Color.FromArgb((int)Math.Round(color.A * 215 / 255.0), color.R, color.G, color.B)))
                        {
                            g.FillPath(brush, drawPath);
                        }
                    }
                }
            }

            foreach (var shape in layer.Where(s => s.HasText && s.Points.Count > 0).OrderBy(s => s.IsTextBox ? 1 : 0))
            {
                DrawShapeText(g, shape);
            }
        }

        private void DrawShapeText(Graphics g, DrawShape shape)
        {
            var b = shape.GetTextBounds();
            var left = b.Left;
            var top = b.Top;
            var right = b.Right;
            var bottom = b.Bottom;
            if (right - left < 1 || bottom - top < 1)
            {
                return;
            }

            var layout = AssaTextLayout.Layout(shape.Text, shape.FontName, shape.FontSize, shape.FontBold, right - left, bottom - top, shape.ShrinkToFit, _measurer);
            var emPixels = layout.EmSize * _zoom;
            if (emPixels < 1)
            {
                return;
            }

            var lineHeight = layout.FontSize * _zoom;
            var center = ToScreenPoint((left + right) / 2f, (top + bottom) / 2f);
            var blockTop = center.Y - lineHeight * layout.Lines.Count / 2f;
            var style = shape.FontBold ? FontStyle.Bold : FontStyle.Regular;
            using (var font = CreatePreviewFont(shape.FontName, emPixels, style))
            using (var brush = new SolidBrush(shape.TextColor))
            using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                format.Alignment = StringAlignment.Near;
                format.LineAlignment = StringAlignment.Near;
                var angle = shape.GetTextFrame().Angle;
                var rotate = Math.Abs(angle) >= 0.01f;
                GraphicsState rotateState = null;
                if (rotate)
                {
                    rotateState = g.Save();
                    g.TranslateTransform(center.X, center.Y);
                    g.RotateTransform(angle);
                    g.TranslateTransform(-center.X, -center.Y);
                }

                for (var i = 0; i < layout.Lines.Count; i++)
                {
                    var line = layout.Lines[i];
                    if (string.IsNullOrEmpty(line))
                    {
                        continue;
                    }

                    var size = g.MeasureString(line, font, new SizeF(100000, 100000), format);
                    var x = center.X - size.Width / 2f;
                    var y = blockTop + i * lineHeight + (lineHeight - size.Height) / 2f;
                    if (shape.IsTextBox && shape.OutlineWidth > 0)
                    {
                        using (var path = new GraphicsPath())
                        {
                            path.AddString(line, font.FontFamily, (int)style, emPixels, new PointF(0, 0), format);
                            var bounds = path.GetBounds();
                            using (var matrix = new Matrix())
                            {
                                matrix.Translate(x - bounds.Left, y - bounds.Top);
                                path.Transform(matrix);
                            }

                            using (var pen = new Pen(shape.OutlineColor, Math.Max(1f, shape.OutlineWidth * 2f * _zoom)))
                            {
                                pen.LineJoin = LineJoin.Round;
                                g.DrawPath(pen, path);
                            }

                            g.FillPath(brush, path);
                        }
                    }
                    else
                    {
                        g.DrawString(line, font, brush, x, y, format);
                    }
                }

                if (rotate && rotateState != null)
                {
                    g.Restore(rotateState);
                }
            }
        }

        private static Font CreatePreviewFont(string fontName, float size, FontStyle style)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(fontName))
                {
                    return new Font(fontName, Math.Max(1f, size), style, GraphicsUnit.Pixel);
                }
            }
            catch
            {
                // fall back to generic sans serif
            }

            return new Font(FontFamily.GenericSansSerif, Math.Max(1f, size), style, GraphicsUnit.Pixel);
        }

        private void DrawTextFrameGuide(Graphics g, DrawShape shape)
        {
            var frame = shape.GetTextFrame();
            var center = ToScreenPoint(frame.CenterX, frame.CenterY);
            var w = frame.Width * _zoom;
            var h = frame.Height * _zoom;
            var state = g.Save();
            if (Math.Abs(frame.Angle) >= 0.01f)
            {
                g.TranslateTransform(center.X, center.Y);
                g.RotateTransform(frame.Angle);
                g.TranslateTransform(-center.X, -center.Y);
            }

            using (var pen = new Pen(Color.FromArgb(150, 160, 170, 190), 1f))
            {
                pen.DashStyle = DashStyle.Dash;
                g.DrawRectangle(pen, center.X - w / 2f, center.Y - h / 2f, w, h);
            }

            g.Restore(state);
        }

        private void DrawActiveShapePreview(Graphics g)
        {
            if (_activeShape == null)
            {
                return;
            }

            using (var path = BuildShapePath(_activeShape, false))
            using (var pen = new Pen(Color.FromArgb(0, 170, 255), 2f))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawPath(pen, path);
            }

            if (CurrentTool == DrawingTool.Line || CurrentTool == DrawingTool.Bezier)
            {
                if (_activeShape.Points.Count > 0)
                {
                    var last = _activeShape.Points[_activeShape.Points.Count - 1];
                    var p1 = ToScreenPoint(last.X, last.Y);
                    var p2 = ToScreenPoint(Snap(_mouseCanvas));
                    using (var pen = new Pen(Color.FromArgb(120, 0, 170, 255), 1f))
                    {
                        pen.DashStyle = DashStyle.Dash;
                        g.DrawLine(pen, p1, p2);
                    }
                }
            }

            DrawShapePoints(g, _activeShape);
        }

        private void DrawSelectionOverlay(Graphics g)
        {
            foreach (var shape in SelectedShapes)
            {
                if (shape.Points.Count > 0 && shape != _activeShape && !shape.IsTextBox)
                {
                    DrawShapePoints(g, shape);
                }
                else if (shape.IsTextBox)
                {
                    DrawShapePoints(g, shape);
                }
            }

            if (_activePoint != null)
            {
                var p = ToScreenPoint(_activePoint.X, _activePoint.Y);
                using (var brush = new SolidBrush(Color.FromArgb(0, 170, 255)))
                using (var pen = new Pen(Color.White, 1.5f))
                {
                    g.FillEllipse(brush, p.X - 6, p.Y - 6, 12, 12);
                    g.DrawEllipse(pen, p.X - 6, p.Y - 6, 12, 12);
                }
            }

            var targets = GetTransformTargets();
            if (targets.Count == 0 || CurrentTool != DrawingTool.Select)
            {
                return;
            }

            var bounds = GetUnionBounds(targets);
            if (bounds.Right - bounds.Left < 0.01f && bounds.Bottom - bounds.Top < 0.01f)
            {
                return;
            }

            var rect = GetSelectionScreenRect(bounds);
            using (var pen = new Pen(Color.FromArgb(0, 170, 255), 1f))
            {
                pen.DashStyle = DashStyle.Dash;
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
            }

            var handles = GetHandleScreenPositions(rect);
            using (var handlePen = new Pen(Color.FromArgb(0, 170, 255), 1.5f))
            using (var handleBrush = new SolidBrush(Color.White))
            {
                g.DrawLine(handlePen, rect.X + rect.Width / 2f, rect.Y, handles[RotateHandle].X, handles[RotateHandle].Y);
                for (var i = 0; i < RotateHandle; i++)
                {
                    g.FillRectangle(handleBrush, handles[i].X - 3.5f, handles[i].Y - 3.5f, 7, 7);
                    g.DrawRectangle(handlePen, handles[i].X - 3.5f, handles[i].Y - 3.5f, 7, 7);
                }

                g.FillEllipse(handleBrush, handles[RotateHandle].X - 5, handles[RotateHandle].Y - 5, 10, 10);
                g.DrawEllipse(handlePen, handles[RotateHandle].X - 5, handles[RotateHandle].Y - 5, 10, 10);
            }

            if (!string.IsNullOrEmpty(_transformLabel) && _transformStarted)
            {
                using (var font = new Font("Segoe UI", 9f))
                using (var brush = new SolidBrush(Color.White))
                using (var back = new SolidBrush(Color.FromArgb(0, 170, 255)))
                using (var format = new StringFormat { Alignment = StringAlignment.Center })
                {
                    var size = g.MeasureString(_transformLabel, font);
                    var x = rect.X + rect.Width / 2f;
                    var y = rect.Bottom + 10;
                    g.FillRectangle(back, x - size.Width / 2f - 6, y - 3, size.Width + 12, size.Height + 6);
                    g.DrawString(_transformLabel, font, brush, new PointF(x, y), format);
                }
            }
        }

        private void DrawShapePoints(Graphics g, DrawShape shape)
        {
            if (shape.IsTextBox)
            {
                var b = shape.GetBounds();
                var corners = new[]
                {
                    ToScreenPoint(b.Left, b.Top),
                    ToScreenPoint(b.Right, b.Top),
                    ToScreenPoint(b.Right, b.Bottom),
                    ToScreenPoint(b.Left, b.Bottom),
                };
                using (var pen = new Pen(Color.FromArgb(0, 170, 255), 1f))
                using (var brush = new SolidBrush(Color.White))
                {
                    foreach (var p in corners)
                    {
                        g.FillRectangle(brush, p.X - 3, p.Y - 3, 6, 6);
                        g.DrawRectangle(pen, p.X - 3, p.Y - 3, 6, 6);
                    }
                }

                return;
            }

            for (var i = 0; i < shape.Points.Count; i++)
            {
                var point = shape.Points[i];
                var p = ToScreenPoint(point.X, point.Y);
                var isControl = point.DrawType == DrawCoordinateType.BezierCurveSupport1 || point.DrawType == DrawCoordinateType.BezierCurveSupport2;
                using (var pen = new Pen(isControl ? DrawSettings.PointHelperColor : DrawSettings.PointColor, 1.5f))
                using (var brush = new SolidBrush(Color.White))
                {
                    if (isControl)
                    {
                        g.FillEllipse(brush, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                        g.DrawEllipse(pen, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                    }
                    else
                    {
                        g.FillRectangle(brush, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                        g.DrawRectangle(pen, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                    }
                }
            }

            // Bezier handle guides
            using (var guidePen = new Pen(Color.FromArgb(120, 160, 170, 190), 1f))
            {
                for (var i = 1; i + 2 < shape.Points.Count; i++)
                {
                    if (shape.Points[i].DrawType == DrawCoordinateType.BezierCurveSupport1)
                    {
                        g.DrawLine(guidePen, ToScreenPoint(shape.Points[i - 1].X, shape.Points[i - 1].Y), ToScreenPoint(shape.Points[i].X, shape.Points[i].Y));
                        g.DrawLine(guidePen, ToScreenPoint(shape.Points[i + 2].X, shape.Points[i + 2].Y), ToScreenPoint(shape.Points[i + 1].X, shape.Points[i + 1].Y));
                        i += 2;
                    }
                }
            }
        }

        private void DrawMarquee(Graphics g)
        {
            if (!_marquee)
            {
                return;
            }

            var p1 = ToScreenPoint(_marqueeStart);
            var p2 = ToScreenPoint(_marqueeEnd);
            var rect = new RectangleF(Math.Min(p1.X, p2.X), Math.Min(p1.Y, p2.Y), Math.Abs(p2.X - p1.X), Math.Abs(p2.Y - p1.Y));
            using (var brush = new SolidBrush(Color.FromArgb(40, 0, 170, 255)))
            using (var pen = new Pen(Color.FromArgb(0, 170, 255), 1f))
            {
                pen.DashStyle = DashStyle.Dash;
                g.FillRectangle(brush, rect);
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
            }
        }

        private void DrawRubberBandPreview(Graphics g)
        {
            if (!_rubberBand)
            {
                return;
            }

            var p1 = ToScreenPoint(_rubberStart);
            var p2 = ToScreenPoint(_rubberEnd);
            var rect = new RectangleF(Math.Min(p1.X, p2.X), Math.Min(p1.Y, p2.Y), Math.Abs(p2.X - p1.X), Math.Abs(p2.Y - p1.Y));
            using (var brush = new SolidBrush(Color.FromArgb(40, 0, 170, 255)))
            using (var pen = new Pen(Color.FromArgb(0, 170, 255), 1.5f))
            {
                pen.DashStyle = DashStyle.Dash;
                g.FillRectangle(brush, rect);
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
            }
        }

        private GraphicsPath BuildShapePath(DrawShape shape, bool isClosed)
        {
            var path = new GraphicsPath(FillMode.Winding);
            AddShapeFigure(path, shape, isClosed);
            return path;
        }

        private void AddShapeFigure(GraphicsPath path, DrawShape shape, bool isClosed)
        {
            if (shape.Points.Count == 0)
            {
                return;
            }

            var first = ToScreenPoint(shape.Points[0].X, shape.Points[0].Y);
            var i = 1;
            while (i < shape.Points.Count)
            {
                var point = shape.Points[i];
                if (point.DrawType == DrawCoordinateType.BezierCurveSupport1 && i + 2 < shape.Points.Count)
                {
                    var c1 = ToScreenPoint(point.X, point.Y);
                    var c2 = ToScreenPoint(shape.Points[i + 1].X, shape.Points[i + 1].Y);
                    var end = ToScreenPoint(shape.Points[i + 2].X, shape.Points[i + 2].Y);
                    path.AddBezier(first, c1, c2, end);
                    first = end;
                    i += 3;
                }
                else
                {
                    var next = ToScreenPoint(point.X, point.Y);
                    path.AddLine(first, next);
                    first = next;
                    i++;
                }
            }

            if (isClosed)
            {
                path.CloseFigure();
            }
        }
    }
}
