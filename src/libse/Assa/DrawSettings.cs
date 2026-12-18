using System.Drawing;

namespace Nikse.SubtitleEdit.Core.Assa
{
    /// <summary>
    /// Static settings for the ASSA Draw feature. Colors use System.Drawing.Color so the shared
    /// core remains independent of Avalonia/WinForms rendering.
    /// </summary>
    public static class DrawSettings
    {
        public static Color BackgroundColor { get; set; } = Color.FromArgb(40, 40, 40);
        public static Color ScreenSizeColor { get; set; } = Color.FromArgb(100, 100, 255);
        public static Color PointColor { get; set; } = Color.FromArgb(255, 100, 100);
        public static Color PointHelperColor { get; set; } = Color.FromArgb(100, 255, 100);
        public static Color ActiveShapeLineColor { get; set; } = Color.FromArgb(255, 200, 50);
        public static Color ShapeLineColor { get; set; } = Color.FromArgb(200, 200, 200);
        public static Color GridColor { get; set; } = Color.FromArgb(34, 255, 255, 255);
        public static bool ShowGrid { get; set; } = true;
        public static bool ShowPreview { get; set; }
        public static int GridSize { get; set; } = 20;
        public static bool SnapToGrid { get; set; } = false;
    }
}
