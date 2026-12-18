using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Assa;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Tests.Assa
{
    [TestClass]
    public class AssaDrawCanvasTest
    {
        private static void RunSta(Action action)
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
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
                throw new Exception("STA test failed", error);
            }
        }

        private static void MouseDown(AssaDrawCanvas canvas, PointF canvasPoint)
        {
            var screen = canvas.ToScreenPoint(canvasPoint);
            var method = typeof(AssaDrawCanvas).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic);
            method.Invoke(canvas, new object[] { new MouseEventArgs(MouseButtons.Left, 1, (int)Math.Round(screen.X), (int)Math.Round(screen.Y), 0) });
        }

        private static void MouseMove(AssaDrawCanvas canvas, PointF canvasPoint)
        {
            var screen = canvas.ToScreenPoint(canvasPoint);
            var method = typeof(AssaDrawCanvas).GetMethod("OnMouseMove", BindingFlags.Instance | BindingFlags.NonPublic);
            method.Invoke(canvas, new object[] { new MouseEventArgs(MouseButtons.Left, 0, (int)Math.Round(screen.X), (int)Math.Round(screen.Y), 0) });
        }

        private static void MouseUp(AssaDrawCanvas canvas, PointF canvasPoint)
        {
            var screen = canvas.ToScreenPoint(canvasPoint);
            var method = typeof(AssaDrawCanvas).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic);
            method.Invoke(canvas, new object[] { new MouseEventArgs(MouseButtons.Left, 1, (int)Math.Round(screen.X), (int)Math.Round(screen.Y), 0) });
        }

        private static AssaDrawCanvas MakeCanvas()
        {
            var canvas = new AssaDrawCanvas
            {
                CanvasWidth = 1000,
                CanvasHeight = 1000,
                Size = new Size(600, 600),
                CurrentTool = DrawingTool.Line,
                LayerColor = Color.White,
                CurrentLayer = 0,
            };
            canvas.CreateControl();
            canvas.FitToView();
            return canvas;
        }

        [TestMethod]
        public void LineTool_ClickPointsAndClose_CreatesShape()
        {
            RunSta(() =>
            {
                using (var canvas = MakeCanvas())
                {
                    MouseDown(canvas, new PointF(100, 100));
                    MouseDown(canvas, new PointF(300, 100));
                    MouseDown(canvas, new PointF(300, 300));
                    Assert.AreEqual(0, canvas.Shapes.Count);
                    Assert.IsNotNull(canvas.ActiveShape);
                    canvas.CloseShape();
                    Assert.AreEqual(1, canvas.Shapes.Count);
                    Assert.AreEqual(3, canvas.Shapes[0].Points.Count);
                    Assert.AreEqual(1, canvas.SelectedShapes.Count);
                }
            });
        }

        [TestMethod]
        public void RemoveLastDrawnPoint_RemovesBezierTripletAndPoint()
        {
            RunSta(() =>
            {
                using (var canvas = MakeCanvas())
                {
                    canvas.CurrentTool = DrawingTool.Line;
                    MouseDown(canvas, new PointF(10, 10));
                    MouseDown(canvas, new PointF(100, 10));
                    MouseDown(canvas, new PointF(100, 100));
                    Assert.AreEqual(3, canvas.ActiveShape.Points.Count);
                    canvas.RemoveLastDrawnPoint();
                    Assert.AreEqual(2, canvas.ActiveShape.Points.Count);
                    canvas.RemoveLastDrawnPoint();
                    canvas.RemoveLastDrawnPoint();
                    Assert.IsNull(canvas.ActiveShape);

                    canvas.CurrentTool = DrawingTool.Bezier;
                    MouseDown(canvas, new PointF(10, 10));
                    MouseDown(canvas, new PointF(100, 100));
                    Assert.AreEqual(4, canvas.ActiveShape.Points.Count);
                    canvas.RemoveLastDrawnPoint();
                    Assert.AreEqual(1, canvas.ActiveShape.Points.Count);
                }
            });
        }

        [TestMethod]
        public void RectangleAndCircleTools_Drag_CreateShapes()
        {
            RunSta(() =>
            {
                using (var canvas = MakeCanvas())
                {
                    canvas.CurrentTool = DrawingTool.Rectangle;
                    MouseDown(canvas, new PointF(50, 50));
                    MouseMove(canvas, new PointF(250, 200));
                    MouseUp(canvas, new PointF(250, 200));
                    Assert.AreEqual(1, canvas.Shapes.Count);
                    Assert.AreEqual(4, canvas.Shapes[0].Points.Count);
                    var bounds = canvas.Shapes[0].GetBounds();
                    Assert.AreEqual(50, bounds.Left, 1);
                    Assert.AreEqual(250, bounds.Right, 2);

                    canvas.CurrentTool = DrawingTool.Circle;
                    MouseDown(canvas, new PointF(400, 300));
                    MouseMove(canvas, new PointF(600, 500));
                    MouseUp(canvas, new PointF(600, 500));
                    Assert.AreEqual(2, canvas.Shapes.Count);
                    Assert.IsTrue(canvas.Shapes[1].Points.Count >= 13);
                }
            });
        }

        [TestMethod]
        public void ShapeLibraryAndTextTools_CreateShapes()
        {
            RunSta(() =>
            {
                using (var canvas = MakeCanvas())
                {
                    canvas.InsertShapeItem = ShapeLibrary.BuiltIn.First(x => x.Name == "DrawShapeRoundBubble");
                    canvas.CurrentTool = DrawingTool.Shape;
                    MouseDown(canvas, new PointF(100, 100));
                    MouseMove(canvas, new PointF(500, 400));
                    MouseUp(canvas, new PointF(500, 400));
                    Assert.IsTrue(canvas.Shapes.Count >= 1);
                    Assert.IsTrue(canvas.Shapes.Any(s => s.TextFrame.HasValue));
                    if (canvas.Shapes.Count > 1)
                    {
                        Assert.IsTrue(canvas.Shapes[0].GroupId > 0);
                    }

                    var requested = false;
                    canvas.TextEditRequested += (s, e) => requested = true;
                    canvas.CurrentTool = DrawingTool.Text;
                    MouseDown(canvas, new PointF(100, 600));
                    MouseMove(canvas, new PointF(400, 700));
                    MouseUp(canvas, new PointF(400, 700));
                    var textBox = canvas.Shapes.First(s => s.IsTextBox);
                    Assert.AreEqual("Text", textBox.Text);
                    Assert.AreEqual(100, textBox.GetBounds().Left, 1);
                    Assert.AreEqual(400, textBox.GetBounds().Right, 1);
                    Assert.IsTrue(requested);
                }
            });
        }

        [TestMethod]
        public void SelectTool_MovesAndScalesShape_WithBeforeEditEvent()
        {
            RunSta(() =>
            {
                using (var canvas = MakeCanvas())
                {
                    var shape = AssaDrawDocument.MakeRectangle(100, 100, 200, 100, 0, Color.Red);
                    canvas.Shapes.Add(shape);
                    canvas.CurrentTool = DrawingTool.Select;

                    var beforeEdits = 0;
                    var documentChanges = 0;
                    canvas.BeforeEdit += (s, e) => beforeEdits++;
                    canvas.DocumentChanged += (s, e) => documentChanges++;

                    MouseDown(canvas, new PointF(200, 150));
                    MouseMove(canvas, new PointF(260, 190));
                    MouseUp(canvas, new PointF(260, 190));
                    Assert.AreEqual(1, beforeEdits);
                    Assert.AreEqual(1, documentChanges);
                    Assert.AreEqual(160, shape.GetBounds().Left, 3);
                    Assert.AreEqual(140, shape.GetBounds().Top, 3);

                    // Drag the bottom-right handle to scale.
                    var bounds = shape.GetBounds();
                    MouseDown(canvas, new PointF(bounds.Right, bounds.Bottom));
                    MouseMove(canvas, new PointF(bounds.Right + 100, bounds.Bottom + 50));
                    MouseUp(canvas, new PointF(bounds.Right + 100, bounds.Bottom + 50));
                    Assert.AreEqual(2, beforeEdits);
                    Assert.AreEqual(2, documentChanges);
                    Assert.IsTrue(shape.GetBounds().Right > bounds.Right + 50);
                }
            });
        }

        [TestMethod]
        public void TextTool_Click_CreatesDefaultTextBoxAndSwitchesToSelect()
        {
            RunSta(() =>
            {
                using (var canvas = MakeCanvas())
                {
                    canvas.DefaultText = "Caption";
                    var requested = false;
                    canvas.TextEditRequested += (sender, shape) => requested = true;
                    canvas.CurrentTool = DrawingTool.Text;
                    MouseDown(canvas, new PointF(500, 500));
                    MouseUp(canvas, new PointF(500, 500));
                    Assert.AreEqual(1, canvas.Shapes.Count);
                    var textBox = canvas.Shapes[0];
                    Assert.IsTrue(textBox.IsTextBox);
                    Assert.AreEqual("Caption", textBox.Text);
                    Assert.AreEqual(0, textBox.Layer);
                    Assert.AreEqual(2, textBox.OutlineWidth, 0.01f);
                    Assert.AreEqual(1000 / 16f, textBox.FontSize, 1f);
                    Assert.AreEqual(DrawingTool.Select, canvas.CurrentTool);
                    Assert.IsTrue(requested);
                    var bounds = textBox.GetBounds();
                    Assert.AreEqual(400, bounds.Right - bounds.Left, 1);
                    Assert.AreEqual(120, bounds.Bottom - bounds.Top, 1);
                }
            });
        }

        [TestMethod]
        public void ShapeLibrary_AnimatedClipArt_AssignsAnimation()
        {
            RunSta(() =>
            {
                using (var canvas = MakeCanvas())
                {
                    var item = ShapeLibrary.BuiltIn.First(i => i.Animation != null && i.Animation.Loop != DrawLoopEffect.None);
                    canvas.InsertShapeItem = item;
                    canvas.CurrentTool = DrawingTool.Shape;
                    MouseDown(canvas, new PointF(100, 100));
                    MouseMove(canvas, new PointF(500, 500));
                    MouseUp(canvas, new PointF(500, 500));
                    Assert.IsTrue(canvas.Shapes.Count > 0);
                    Assert.IsTrue(canvas.Shapes.Any(s => s.Animation != null));
                    if (item.AnimatedColor.HasValue)
                    {
                        Assert.IsTrue(canvas.Shapes.Any(s => s.ForeColor.ToArgb() == item.AnimatedColor.Value.ToArgb() && s.Animation != null));
                    }

                    Assert.AreEqual(DrawingTool.Select, canvas.CurrentTool);
                }
            });
        }

        [TestMethod]
        public void NewShapes_UseColorLayerAndNewLayerOverride()
        {
            RunSta(() =>
            {
                using (var canvas = MakeCanvas())
                {
                    canvas.CurrentTool = DrawingTool.Rectangle;
                    canvas.LayerColor = Color.Red;
                    MouseDown(canvas, new PointF(10, 10));
                    MouseMove(canvas, new PointF(100, 100));
                    MouseUp(canvas, new PointF(100, 100));
                    Assert.AreEqual(0, canvas.Shapes[0].Layer);

                    // Same color joins the same layer/line.
                    MouseDown(canvas, new PointF(200, 10));
                    MouseMove(canvas, new PointF(300, 100));
                    MouseUp(canvas, new PointF(300, 100));
                    Assert.AreEqual(0, canvas.Shapes[1].Layer);

                    // A different color goes on a new layer; New layer forces the next layer.
                    canvas.LayerColor = Color.Blue;
                    MouseDown(canvas, new PointF(400, 10));
                    MouseMove(canvas, new PointF(500, 100));
                    MouseUp(canvas, new PointF(500, 100));
                    Assert.AreEqual(1, canvas.Shapes[2].Layer);

                    canvas.CurrentLayer = 5;
                    canvas.LayerColor = Color.Green;
                    MouseDown(canvas, new PointF(10, 300));
                    MouseMove(canvas, new PointF(100, 400));
                    MouseUp(canvas, new PointF(100, 400));
                    Assert.AreEqual(5, canvas.Shapes[3].Layer);
                }
            });
        }

        [TestMethod]
        public void Canvas_PaintDoesNotInvalidateInEndlessLoop()
        {
            RunSta(() =>
            {
                using (var host = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), Size = new Size(500, 400), ShowInTaskbar = false })
                using (var canvas = MakeCanvas())
                {
                    canvas.Dock = DockStyle.Fill;
                    host.Controls.Add(canvas);
                    var paints = 0;
                    canvas.Paint += (sender, args) => paints++;
                    host.Show();
                    var watch = Stopwatch.StartNew();
                    while (watch.ElapsedMilliseconds < 400)
                    {
                        Application.DoEvents();
                        Thread.Sleep(5);
                    }

                    host.Close();
                    Assert.IsTrue(paints < 20, "Canvas repainted " + paints + " times in 400ms; OnPaint should not queue another fit/paint every frame.");
                }
            });
        }

        [TestMethod]
        public void Canvas_RendersEditingAndAnimationFrames()
        {
            RunSta(() =>
            {
                using (var canvas = MakeCanvas())
                {
                    var shape = AssaDrawDocument.MakeRectangle(100, 100, 200, 100, 0, Color.Red);
                    shape.OutlineWidth = 2;
                    shape.Animation = new DrawAnimation { In = DrawAnimationEffect.Fade, Loop = DrawLoopEffect.Pulse, LoopMs = 1000 };
                    canvas.Shapes.Add(shape);
                    canvas.LineDurationMs = 2000;
                    canvas.SelectAll();
                    using (var bitmap = new Bitmap(canvas.Width, canvas.Height))
                    {
                        canvas.DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
                        canvas.AnimationTime = 500;
                        canvas.DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
                        canvas.AnimationTime = null;
                        canvas.DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
                    }
                }
            });
        }
    }
}
