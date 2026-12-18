using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms.Assa;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Tests.Assa
{
    [TestClass]
    public class AssaDrawFormTest
    {
        private static T Field<T>(object instance, string name) where T : class
        {
            var field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Missing field " + name);
            return field.GetValue(instance) as T;
        }

        private static void Call(object instance, string method, params object[] args)
        {
            var info = instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(info, "Missing method " + method);
            info.Invoke(instance, args ?? new object[0]);
        }

        [TestMethod]
        public void Form_EditsPropertiesAnimationUndoRedoAndOk()
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var subtitle = new Subtitle { Header = AdvancedSubStationAlpha.DefaultHeader };
                    using (var form = new AssaDraw(subtitle, 2500))
                    {
                        Assert.AreSame(form.Document.Shapes, form.Canvas.Shapes);
                        var shape = AssaDrawDocument.MakeRectangle(100, 100, 200, 100, 0, Color.Red);
                        form.Document.Shapes.Add(shape);
                        form.Canvas.SelectShapes(new[] { shape });

                        var outlineWidth = Field<NumericUpDown>(form, "_numericOutlineWidth");
                        var textBox = Field<TextBox>(form, "_textBoxText");
                        var comboIn = Field<ComboBox>(form, "_comboAnimIn");
                        var comboLoop = Field<ComboBox>(form, "_comboAnimLoop");
                        var numericLayer = Field<NumericUpDown>(form, "_numericLayer");

                        outlineWidth.Value = 5;
                        Assert.AreEqual(5f, shape.OutlineWidth, 0.01f);
                        Call(form, "Undo");
                        Assert.AreEqual(0f, form.Document.Shapes[0].OutlineWidth, 0.01f);
                        Call(form, "Redo");
                        Assert.AreEqual(5f, form.Document.Shapes[0].OutlineWidth, 0.01f);
                        shape = form.Document.Shapes[0];

                        form.Canvas.SelectShapes(new[] { shape });
                        textBox.Text = "Hello";
                        Assert.AreEqual("Hello", shape.Text);

                        // Select Fade in and Pulse loop.
                        for (var i = 0; i < comboIn.Items.Count; i++)
                        {
                            if (comboIn.Items[i].ToString() == "Fade")
                            {
                                comboIn.SelectedIndex = i;
                                break;
                            }
                        }

                        for (var i = 0; i < comboLoop.Items.Count; i++)
                        {
                            if (comboLoop.Items[i].ToString() == "Pulse")
                            {
                                comboLoop.SelectedIndex = i;
                                break;
                            }
                        }

                        Assert.IsNotNull(shape.Animation);
                        Assert.AreEqual(DrawAnimationEffect.Fade, shape.Animation.In);
                        Assert.AreEqual(DrawLoopEffect.Pulse, shape.Animation.Loop);

                        numericLayer.Value = 2;
                        Assert.AreEqual(2, shape.Layer);

                        var second = AssaDrawDocument.MakeRectangle(400, 100, 100, 100, 2, Color.Blue);
                        form.Document.Shapes.Add(second);
                        form.Canvas.SelectShapes(new[] { shape, second });
                        Call(form, "GroupSelection");
                        Assert.AreEqual(shape.GroupId, second.GroupId);
                        Assert.IsTrue(shape.GroupId > 0);
                        Call(form, "UngroupSelection");
                        Assert.AreEqual(0, shape.GroupId);
                        Assert.AreEqual(0, second.GroupId);

                        // Headless render of the form as well.
                        using (var bitmap = new Bitmap(form.Width, form.Height))
                        {
                            form.CreateControl();
                            form.DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
                        }

                        Call(form, "ButtonOkClick", null, EventArgs.Empty);
                        Assert.IsNotNull(form.UpdatedSubtitle);
                        Assert.IsTrue(form.UpdatedSubtitle.Paragraphs.Count >= 2);
                        StringAssert.Contains(form.AssaDrawingCode, "\\p1}");
                        StringAssert.Contains(form.UpdatedSubtitle.Header, "AssaDraw");
                        Assert.AreEqual(DialogResult.OK, form.DialogResult);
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
                throw new Exception("AssaDraw form test failed", error);
            }
        }

        [TestMethod]
        public void Form_LoadsAndRemovesUserShapeLibrary()
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                var file = Path.Combine(Path.GetTempPath(), "assadraw_form_shapes_" + Guid.NewGuid().ToString("N") + ".xml");
                try
                {
                    var template = AssaDrawDocument.MakeRectangle(0, 0, 100, 80, 0, Color.Orange);
                    AssaDrawShapeStore.Add("Saved shape", new[] { template }, file);
                    var subtitle = new Subtitle { Header = AdvancedSubStationAlpha.DefaultHeader };
                    using (var form = new AssaDraw(subtitle, 2000, null, null, 0, file))
                    {
                        var combo = Field<ComboBox>(form, "_comboCategory");
                        var list = Field<ListBox>(form, "_listShapes");
                        var category = combo.Items.Cast<object>().OfType<object>()
                            .Select(o => o as object)
                            .ToList();
                        var myShapesIndex = -1;
                        for (var i = 0; i < combo.Items.Count; i++)
                        {
                            var text = combo.Items[i].ToString();
                            if (text == "My shapes" || text.Contains("My shapes"))
                            {
                                myShapesIndex = i;
                                break;
                            }
                        }

                        Assert.IsTrue(myShapesIndex >= 0, "My shapes category should be present");
                        combo.SelectedIndex = myShapesIndex;
                        Assert.AreEqual(1, list.Items.Count);
                        Assert.AreEqual("Saved shape", list.Items[0].ToString());
                        list.SelectedIndex = 0;
                        Call(form, "RemoveSelectedLibraryShape");
                        Assert.AreEqual(0, AssaDrawShapeStore.Load(file).Count);
                        var myShapesStillPresent = false;
                        for (var i = 0; i < combo.Items.Count; i++)
                        {
                            if (combo.Items[i].ToString().Contains("My shapes"))
                            {
                                myShapesStillPresent = true;
                                break;
                            }
                        }

                        Assert.IsFalse(myShapesStillPresent);
                    }
                }
                catch (Exception exception)
                {
                    error = exception;
                }
                finally
                {
                    if (File.Exists(file))
                    {
                        File.Delete(file);
                    }
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null)
            {
                throw new Exception("AssaDraw user shape library test failed", error);
            }
        }

        [TestMethod]
        public void Form_PointEditingAndCurveConversion()
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var subtitle = new Subtitle { Header = AdvancedSubStationAlpha.DefaultHeader };
                    using (var form = new AssaDraw(subtitle, 2000))
                    {
                        var shape = AssaDrawDocument.MakeRectangle(100, 100, 200, 100, 0, Color.Red);
                        form.Document.Shapes.Add(shape);
                        Call(form, "RefreshTree");
                        form.Canvas.SelectPoint(shape.Points[0]);
                        var pointX = Field<NumericUpDown>(form, "_numericPointX");
                        var pointGroup = Field<GroupBox>(form, "_groupPoint");
                        Assert.IsTrue(pointGroup.Enabled);
                        pointX.Value = 125;
                        Assert.AreEqual(125, shape.Points[0].X, 1);

                        var tree = Field<TreeView>(form, "_treeShapes");
                        Assert.IsTrue(tree.Nodes[0].Nodes[0].Nodes.Count >= 4);
                        Call(form, "RefreshTree");
                        form.Canvas.SelectPoint(shape.Points[1]);
                        Call(form, "ConvertPointToCurve", shape.Points[1]);
                        Assert.IsTrue(shape.Points.Count > 4);
                        var convertedEnd = shape.Points[3];
                        Call(form, "ConvertPointToLine", convertedEnd);
                        Assert.AreEqual(4, shape.Points.Count);
                        Call(form, "DeletePoint", shape.Points[3]);
                        Assert.AreEqual(3, shape.Points.Count);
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
                throw new Exception("AssaDraw point editing test failed", error);
            }
        }

        [TestMethod]
        public void Form_LoadsDocumentShapesAndSynchronizesCanvas()
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var subtitle = new Subtitle { Header = AdvancedSubStationAlpha.DefaultHeader };
                    using (var form = new AssaDraw(subtitle, 2000))
                    {
                        var document = form.Document;
                        document.CanvasWidth = 1280;
                        document.CanvasHeight = 720;
                        var shape = AssaDrawDocument.MakeRectangle(50, 60, 100, 80, 1, Color.Yellow);
                        document.Shapes.Add(shape);

                        var canvasWidth = Field<NumericUpDown>(form, "_numericCanvasWidth");
                        var canvasHeight = Field<NumericUpDown>(form, "_numericCanvasHeight");
                        Assert.AreEqual(1920m, canvasWidth.Value);
                        Assert.AreEqual(1080m, canvasHeight.Value);

                        form.Canvas.SelectShapes(new[] { shape });
                        Call(form, "RefreshTree");
                        var tree = Field<TreeView>(form, "_treeShapes");
                        Assert.AreEqual(1, document.Shapes.Count);
                        Assert.AreEqual(1, tree.Nodes.Count);
                        Assert.AreEqual(1, tree.Nodes[0].Nodes.Count);
                        Assert.IsTrue(form.Canvas.SelectedShapes.Contains(shape));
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
                throw new Exception("AssaDraw form load test failed", error);
            }
        }
    }
}
