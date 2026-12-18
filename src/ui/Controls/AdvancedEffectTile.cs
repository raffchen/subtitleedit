using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace Nikse.SubtitleEdit.Controls
{
    /// <summary>
    /// Gallery tile: animated effect preview (only while hovered or selected), border and
    /// wrapped effect name. Click or Space/Enter selects the effect.
    /// </summary>
    public sealed class AdvancedEffectTile : Control
    {
        public const int TileWidth = 138;
        public const int TileHeight = 112;
        private const int PreviewWidth = 136;
        private const int PreviewHeight = 76;

        public event EventHandler Activated;

        private readonly Timer _timer;
        private readonly Stopwatch _clock = new Stopwatch();
        private bool _hovered;
        private bool _isSelected;

        public IAdvancedEffectDisplay Effect { get; }
        public string EffectName { get; set; }

        public AdvancedEffectTile(IAdvancedEffectDisplay effect, string effectName)
        {
            Effect = effect;
            EffectName = effectName ?? string.Empty;
            Size = new Size(TileWidth, TileHeight);
            Margin = new Padding(3);
            Cursor = Cursors.Hand;
            TabStop = true;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = SystemColors.Control;
            AccessibleName = EffectName;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);

            _timer = new Timer { Interval = 33 };
            _timer.Tick += (sender, args) =>
            {
                if (_hovered || _isSelected)
                {
                    Invalidate();
                }
            };
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value)
                {
                    return;
                }

                _isSelected = value;
                UpdateAnimation();
                Invalidate();
            }
        }

        public void Activate()
        {
            Activated?.Invoke(this, EventArgs.Empty);
        }

        private bool ShouldAnimate => _hovered || _isSelected;

        private void UpdateAnimation()
        {
            if (ShouldAnimate)
            {
                _clock.Restart();
                _timer.Start();
            }
            else
            {
                _timer.Stop();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);

            var previewRect = new Rectangle(1, 1, PreviewWidth, PreviewHeight);
            var kind = AdvancedEffectCatalog.GetPreviewKind(Effect);
            var time = ShouldAnimate
                ? _clock.Elapsed.TotalSeconds
                : AdvancedEffectPreviewRenderer.GetPosterTime(kind);
            AdvancedEffectPreviewRenderer.Render(g, previewRect, Effect, time, "Subtitle Edit");

            Color borderColor;
            float borderWidth;
            if (_isSelected)
            {
                borderColor = Color.FromArgb(0, 120, 215);
                borderWidth = 2f;
            }
            else if (_hovered)
            {
                borderColor = Color.FromArgb(160, 160, 160);
                borderWidth = 1.5f;
            }
            else
            {
                borderColor = Color.FromArgb(80, 80, 80);
                borderWidth = 1f;
            }

            using (var pen = new Pen(borderColor, borderWidth))
            {
                g.DrawRectangle(pen, 1, 1, PreviewWidth, PreviewHeight);
            }

            var nameRect = new Rectangle(2, PreviewHeight + 4, TileWidth - 4, TileHeight - PreviewHeight - 5);
            TextRenderer.DrawText(g, EffectName, Font, nameRect, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            UpdateAnimation();
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            UpdateAnimation();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                Activate();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                Activate();
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                _timer.Stop();
            }
            else if (ShouldAnimate)
            {
                _timer.Start();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
