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
    /// Animated single-effect preview. Shows a still poster frame while not playing and
    /// animates while playing (used for the no-video preview and gallery tiles).
    /// </summary>
    public sealed class AdvancedEffectPreviewControl : Control
    {
        private readonly Timer _timer;
        private readonly Stopwatch _clock = new Stopwatch();
        private IAdvancedEffectDisplay _effect;
        private string _previewText = "Subtitle Edit";
        private bool _isPlaying;

        public AdvancedEffectPreviewControl()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(18, 18, 18);

            _timer = new Timer { Interval = 33 };
            _timer.Tick += (sender, args) =>
            {
                if (_isPlaying)
                {
                    Invalidate();
                }
            };
        }

        public IAdvancedEffectDisplay Effect
        {
            get => _effect;
            set
            {
                if (ReferenceEquals(_effect, value))
                {
                    return;
                }

                _effect = value;
                if (_isPlaying)
                {
                    _clock.Restart();
                }

                Invalidate();
            }
        }

        public string PreviewText
        {
            get => _previewText;
            set
            {
                if (_previewText == value)
                {
                    return;
                }

                _previewText = value ?? string.Empty;
                Invalidate();
            }
        }

        public bool IsPlaying
        {
            get => _isPlaying;
            set
            {
                if (_isPlaying == value)
                {
                    return;
                }

                _isPlaying = value;
                if (_isPlaying)
                {
                    _clock.Restart();
                    _timer.Start();
                }
                else
                {
                    _timer.Stop();
                }

                Invalidate();
            }
        }

        public void RefreshPreview()
        {
            if (_isPlaying)
            {
                _clock.Restart();
            }

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_effect == null)
            {
                e.Graphics.Clear(BackColor);
                return;
            }

            var kind = AdvancedEffectCatalog.GetPreviewKind(_effect);
            var time = _isPlaying
                ? _clock.Elapsed.TotalSeconds
                : AdvancedEffectPreviewRenderer.GetPosterTime(kind);
            AdvancedEffectPreviewRenderer.Render(e.Graphics, ClientRectangle, _effect, time, _previewText);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                _timer.Stop();
            }
            else if (_isPlaying)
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
