using Nikse.SubtitleEdit.Core.Assa.Effects;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;

namespace Nikse.SubtitleEdit.Logic
{
    /// <summary>
    /// Draws a looping, stylised GDI+ approximation of an advanced effect for the gallery
    /// tiles and the no-video preview. Ported from v5 EffectPreviewRenderer, adapted from
    /// Avalonia DrawingContext to System.Drawing for the v4 WinForms UI.
    /// </summary>
    public static class AdvancedEffectPreviewRenderer
    {
        public const double CycleSeconds = 3.6;

        private const string ScrambleChars = "ABCDEFGHJKLMNPQRSTUVWXYZ0123456789#$%&@";
        private const string MatrixChars = "01アイウエオカキクケコサシスセソタチツテト";

        private static readonly Color White = Color.White;
        private static readonly Color Black = Color.Black;
        private static readonly Color OutlineColor = Color.FromArgb(0xE6, 0x10, 0x10, 0x14);
        private static readonly FontFamily PreviewFontFamily = CreatePreviewFontFamily();
        private static readonly Dictionary<string, GlyphInfo> GlyphCache = new Dictionary<string, GlyphInfo>();
        private static readonly Dictionary<string, PreviewTextLayout> LayoutCache = new Dictionary<string, PreviewTextLayout>();
        private static GraphicsPath _heartPath;

        private sealed class GlyphInfo
        {
            public GraphicsPath Path { get; set; }
            public double Width { get; set; }
            public double Height { get; set; }
        }

        private sealed class PreviewGlyph
        {
            public string Text { get; set; }
            public GraphicsPath Path { get; set; }
            public double X { get; set; }
            public double Y { get; set; }
            public double Width { get; set; }
            public double Height { get; set; }
            public int Index { get; set; }
            public int Word { get; set; }
            public int Line { get; set; }
            public int WordInLine { get; set; }
            public int WordsInLine { get; set; }
            public bool IsSpace { get; set; }
        }

        private sealed class PreviewTextLayout
        {
            public List<PreviewGlyph> Glyphs { get; } = new List<PreviewGlyph>();
            public int WordCount { get; set; }
            public int VisibleCount { get; set; }
            public double Width { get; set; }
            public double Height { get; set; }
            public double LineHeight { get; set; }
            public double FontSize { get; set; }
        }

        private sealed class GlyphStyle
        {
            public Color Fill { get; set; }
            public double Opacity { get; set; }
            public double ScaleX { get; set; }
            public double ScaleY { get; set; }
            public double Dx { get; set; }
            public double Dy { get; set; }
            public Color? Glow { get; set; }
            public string Replacement { get; set; }

            public static GlyphStyle Default(Color fill)
            {
                return new GlyphStyle { Fill = fill, Opacity = 1, ScaleX = 1, ScaleY = 1 };
            }

            public GlyphStyle With(Action<GlyphStyle> change)
            {
                var copy = new GlyphStyle
                {
                    Fill = Fill,
                    Opacity = Opacity,
                    ScaleX = ScaleX,
                    ScaleY = ScaleY,
                    Dx = Dx,
                    Dy = Dy,
                    Glow = Glow,
                    Replacement = Replacement,
                };
                change(copy);
                return copy;
            }
        }

        private sealed class WordInfo
        {
            public string Word { get; set; }
            public double Width { get; set; }
        }

        private static FontFamily CreatePreviewFontFamily()
        {
            try
            {
                return new FontFamily("Segoe UI");
            }
            catch
            {
                return FontFamily.GenericSansSerif;
            }
        }

        /// <summary>
        /// A representative moment of the loop for a still (non-animating) tile.
        /// </summary>
        public static double GetPosterTime(EffectPreviewKind kind)
        {
            double p;
            switch (kind)
            {
                case EffectPreviewKind.ScreenFadeIn:
                    p = 0.3;
                    break;
                case EffectPreviewKind.ScreenFadeOut:
                    p = 0.75;
                    break;
                case EffectPreviewKind.TvClose:
                    p = 0.35;
                    break;
                case EffectPreviewKind.Typewriter:
                case EffectPreviewKind.TypewriterHighlight:
                    p = 0.42;
                    break;
                case EffectPreviewKind.Karaoke:
                case EffectPreviewKind.WordPop:
                case EffectPreviewKind.ScrambleReveal:
                    p = 0.45;
                    break;
                case EffectPreviewKind.HighlightBox:
                case EffectPreviewKind.BoldCaptions:
                    p = 0.35;
                    break;
                case EffectPreviewKind.SingleWordPop:
                    p = 0.3;
                    break;
                case EffectPreviewKind.SmoothFill:
                    p = 0.42;
                    break;
                case EffectPreviewKind.BlurInWords:
                    p = 0.32;
                    break;
                case EffectPreviewKind.RollingCaptions:
                    p = 0.7;
                    break;
                case EffectPreviewKind.WordByWord:
                    p = 0.4;
                    break;
                case EffectPreviewKind.SlideInLeft:
                case EffectPreviewKind.SlideInRight:
                case EffectPreviewKind.BounceIn:
                    p = 0.13;
                    break;
                case EffectPreviewKind.WordFlip3D:
                    p = 0.17;
                    break;
                case EffectPreviewKind.CinematicTitle:
                    p = 0.3;
                    break;
                case EffectPreviewKind.StarWarsScroll:
                case EffectPreviewKind.CreditsScroll:
                    p = 0.45;
                    break;
                case EffectPreviewKind.Confetti:
                    p = 0.16;
                    break;
                case EffectPreviewKind.Glitch:
                    p = 0.08;
                    break;
                default:
                    p = 0.6;
                    break;
            }

            return p * CycleSeconds;
        }

        public static void Render(Graphics g, RectangleF bounds, IAdvancedEffectDisplay effect, double time, string text)
        {
            if (bounds.Width < 4 || bounds.Height < 4)
            {
                return;
            }

            var oldSmoothing = g.SmoothingMode;
            var oldPixelOffset = g.PixelOffsetMode;
            var oldInterpolation = g.InterpolationMode;
            var oldClip = g.Clip;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SetClip(bounds, CombineMode.Intersect);

                var kind = AdvancedEffectCatalog.GetPreviewKind(effect);
                var t = time % CycleSeconds;
                if (t < 0)
                {
                    t += CycleSeconds;
                }

                var p = t / CycleSeconds;
                DrawBackground(g, bounds, kind, time);

                var small = bounds.Height < 120;
                var fontSize = Clamp(Math.Min(bounds.Height * (small ? 0.19 : 0.11), bounds.Width * (small ? 0.1 : 0.06)), 8, 64);
                var maxLines = bounds.Height > 150 ? 3 : 2;
                if (kind == EffectPreviewKind.LowerThird || kind == EffectPreviewKind.CreditsScroll)
                {
                    fontSize *= 0.8;
                }

                text = text ?? "Subtitle Edit";
                if (ShouldUpperCase(effect))
                {
                    text = text.ToUpper(CultureInfo.CurrentCulture);
                }

                var layout = GetLayout(text, fontSize, bounds.Width * 0.86, maxLines);
                if (layout.Glyphs.Count == 0)
                {
                    return;
                }

                var origin = new PointF(
                    (float)(bounds.X + (bounds.Width - layout.Width) / 2),
                    (float)(bounds.Bottom - layout.Height - bounds.Height * 0.1));

                switch (kind)
                {
                    case EffectPreviewKind.ScreenFadeIn:
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(White));
                        FillRect(g, bounds, Black, 1 - EaseOutCubic(Clamp01(p / 0.6)));
                        break;
                    case EffectPreviewKind.ScreenFadeOut:
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(White));
                        FillRect(g, bounds, Black, EaseInCubic(Clamp01((p - 0.35) / 0.55)));
                        break;
                    case EffectPreviewKind.TvClose:
                        DrawTvClose(g, bounds, layout, origin, p);
                        break;
                    case EffectPreviewKind.FadeInOut:
                    {
                        var opacity = Math.Min(Clamp01(p / 0.2), Clamp01((1 - p) / 0.2));
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(White).With(s => s.Opacity = opacity));
                        break;
                    }
                    case EffectPreviewKind.SlideInLeft:
                    case EffectPreviewKind.SlideInRight:
                    {
                        var direction = kind == EffectPreviewKind.SlideInLeft ? -1 : 1;
                        var into = EaseOutCubic(Clamp01(p / 0.25));
                        var away = EaseInCubic(Clamp01((p - 0.8) / 0.18));
                        var dx = direction * ((1 - into) + away) * (bounds.Width * 0.5 + layout.Width / 2);
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(White).With(s => s.Dx = dx));
                        break;
                    }
                    case EffectPreviewKind.BounceIn:
                        DrawText(g, layout, origin, glyph =>
                        {
                            var local = Clamp01((p - glyph.Index * 0.03) / 0.2);
                            var s = EaseOutBack(local, 2.6);
                            return GlyphStyle.Default(White).With(style =>
                            {
                                style.ScaleX = s;
                                style.ScaleY = s;
                                style.Opacity = local > 0 ? 1 : 0;
                            });
                        });
                        break;
                    case EffectPreviewKind.ZoomIn:
                    case EffectPreviewKind.ZoomOut:
                    {
                        var e = EaseInOutSine(p);
                        var s = kind == EffectPreviewKind.ZoomIn ? 1 + 0.12 * e : 1.12 - 0.12 * e;
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(White), true, 1, s);
                        break;
                    }
                    case EffectPreviewKind.Typewriter:
                    case EffectPreviewKind.TypewriterHighlight:
                    {
                        var visible = Clamp01(p / 0.7) * layout.VisibleCount;
                        var highlight = kind == EffectPreviewKind.TypewriterHighlight;
                        var yellow = Rgb(0xFF, 0xE0, 0x5A);
                        DrawText(g, layout, origin, glyph =>
                        {
                            if (glyph.Index >= visible)
                            {
                                return GlyphStyle.Default(White).With(s => s.Opacity = 0);
                            }

                            var isCurrent = highlight && glyph.Index >= visible - 1 && p < 0.72;
                            return isCurrent
                                ? GlyphStyle.Default(yellow).With(s =>
                                {
                                    s.Glow = Rgb(0xFF, 0xC4, 0x00);
                                    s.ScaleX = 1.15;
                                    s.ScaleY = 1.15;
                                })
                                : GlyphStyle.Default(White);
                        });
                        break;
                    }
                    case EffectPreviewKind.WordByWord:
                    {
                        var progress = Clamp01(p / 0.7) * layout.WordCount;
                        DrawText(g, layout, origin, glyph =>
                        {
                            var local = Clamp01((progress - glyph.Word) * 2.5);
                            return GlyphStyle.Default(White).With(s =>
                            {
                                s.Opacity = local;
                                s.Dy = (1 - EaseOutCubic(local)) * layout.FontSize * 0.35;
                            });
                        });
                        break;
                    }
                    case EffectPreviewKind.Karaoke:
                    {
                        var karaoke = effect as AdvancedEffectKaraoke;
                        var rightToLeft = karaoke != null && karaoke.RightToLeft;
                        var progress = Clamp01(p / 0.8) * layout.VisibleCount;
                        var sung = Rgb(0xFF, 0xD6, 0x0A);
                        var unsung = Rgb(0xF2, 0xF2, 0xF2);
                        DrawText(g, layout, origin, glyph =>
                        {
                            var index = rightToLeft ? layout.VisibleCount - 1 - glyph.Index : glyph.Index;
                            return GlyphStyle.Default(index < progress ? sung : unsung);
                        });
                        break;
                    }
                    case EffectPreviewKind.WordPop:
                        DrawWordPop(g, layout, origin, p, effect as AdvancedEffectFancyKaraoke);
                        break;
                    case EffectPreviewKind.HighlightBox:
                        DrawHighlightBox(g, layout, origin, p, effect as AdvancedEffectHighlightBox);
                        break;
                    case EffectPreviewKind.SingleWordPop:
                        DrawSingleWordPop(g, bounds, text, fontSize, p, effect as AdvancedEffectSingleWordPop);
                        break;
                    case EffectPreviewKind.BoldCaptions:
                        DrawBoldCaptions(g, layout, origin, p, effect as AdvancedEffectBoldCaptions);
                        break;
                    case EffectPreviewKind.SmoothFill:
                        DrawSmoothFill(g, layout, origin, p, effect as AdvancedEffectSmoothFill);
                        break;
                    case EffectPreviewKind.BlurInWords:
                        DrawBlurInWords(g, layout, origin, p, effect as AdvancedEffectBlurInWords);
                        break;
                    case EffectPreviewKind.RollingCaptions:
                        DrawRollingCaptions(g, bounds, text, fontSize, p);
                        break;
                    case EffectPreviewKind.ScrambleReveal:
                    {
                        var reveal = Clamp01(p / 0.7) * layout.VisibleCount;
                        var frame = (int)(time * 14);
                        var green = Rgb(0x7C, 0xFF, 0xB2);
                        DrawText(g, layout, origin, glyph =>
                        {
                            if (glyph.Index < reveal)
                            {
                                return GlyphStyle.Default(White);
                            }

                            var c = ScrambleChars[(frame * 31 + glyph.Index * 17) % ScrambleChars.Length];
                            return GlyphStyle.Default(green).With(s =>
                            {
                                s.Replacement = c.ToString();
                                s.Opacity = 0.85;
                            });
                        });
                        break;
                    }
                    case EffectPreviewKind.WordFlip3D:
                        DrawText(g, layout, origin, glyph =>
                        {
                            var local = Clamp01((p - glyph.Word * 0.12) / 0.16);
                            return GlyphStyle.Default(White).With(s =>
                            {
                                s.ScaleY = EaseOutBack(local, 2.2);
                                s.ScaleX = 0.85 + 0.15 * local;
                                s.Opacity = local > 0 ? 1 : 0;
                            });
                        });
                        break;
                    case EffectPreviewKind.WordSpacing:
                    {
                        var extra = layout.FontSize * 0.3 * EaseInOutSine(Clamp01(p / 0.45));
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(White).With(s =>
                        {
                            s.Dx = (glyph.WordInLine - (glyph.WordsInLine - 1) / 2.0) * extra;
                        }));
                        break;
                    }
                    case EffectPreviewKind.RainbowPulse:
                        DrawText(g, layout, origin, glyph =>
                        {
                            var hue = (time * 0.35 + glyph.Index * 0.07) % 1.0;
                            var s = 1 + 0.07 * Math.Sin(time * 5 + glyph.Index * 0.6);
                            return GlyphStyle.Default(FromHsv(hue, 0.75, 1)).With(style =>
                            {
                                style.ScaleX = s;
                                style.ScaleY = s;
                            });
                        });
                        break;
                    case EffectPreviewKind.Wave:
                    case EffectPreviewKind.WaveBlue:
                    {
                        var blue = kind == EffectPreviewKind.WaveBlue;
                        DrawText(g, layout, origin, glyph =>
                        {
                            var wave = Math.Sin(time * 5 - glyph.Index * 0.55);
                            var fill = blue
                                ? Lerp(Rgb(0x3A, 0x7B, 0xFF), Rgb(0x5C, 0xF2, 0xFF), (wave + 1) / 2)
                                : White;
                            return GlyphStyle.Default(fill).With(s => s.Dy = -wave * layout.FontSize * 0.22);
                        });
                        break;
                    }
                    case EffectPreviewKind.Glitch:
                        DrawGlitch(g, bounds, layout, origin, time);
                        break;
                    case EffectPreviewKind.NeonBurst:
                    {
                        var pop = p < 0.25 ? EaseOutBack(p / 0.25, 3) : 1;
                        var s = 0.6 + 0.4 * pop;
                        var pulse = 0.5 + 0.5 * Math.Sin(time * 6);
                        var glow = Lerp(Rgb(0xFF, 0x2B, 0xD6), Rgb(0x2B, 0xE4, 0xFF), pulse);
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(Rgb(0xFF, 0xF0, 0xFF)).With(style =>
                        {
                            style.Glow = glow;
                        }), true, 1, s);
                        break;
                    }
                    case EffectPreviewKind.AudioPulse:
                    {
                        var beat = Math.Pow(Math.Max(0, Math.Sin(time * Math.PI * 2 * 1.4)), 4);
                        var s = 1 + 0.12 * beat;
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(White).With(style =>
                        {
                            if (beat > 0.1)
                            {
                                style.Glow = Color.FromArgb((int)(255 * beat), 0x30, 0xE0, 0xFF);
                            }
                        }), true, 1, s);
                        break;
                    }
                    case EffectPreviewKind.Matrix:
                    {
                        DrawMatrixRain(g, bounds, time, layout.FontSize * 0.7);
                        var visible = Clamp01(p / 0.6) * layout.VisibleCount;
                        var green = Rgb(0xC8, 0xFF, 0xD0);
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(green).With(s =>
                        {
                            s.Opacity = glyph.Index < visible ? 1 : 0;
                            s.Glow = Rgb(0x00, 0xFF, 0x46);
                        }));
                        break;
                    }
                    case EffectPreviewKind.OldMovie:
                    {
                        var frame = (int)(time * 12);
                        var flicker = 0.85 + 0.15 * Hash(frame, 3);
                        var cream = Rgb(0xF4, 0xE6, 0xC8);
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(cream).With(s => s.Opacity = flicker));
                        DrawOldMovieOverlay(g, bounds, frame);
                        break;
                    }
                    case EffectPreviewKind.CinematicTitle:
                        DrawCinematicTitle(g, bounds, layout, p);
                        break;
                    case EffectPreviewKind.LowerThird:
                        DrawLowerThird(g, bounds, layout, p, effect as AdvancedEffectLowerThird);
                        break;
                    case EffectPreviewKind.StarWarsScroll:
                        DrawStarWars(g, bounds, layout, p);
                        break;
                    case EffectPreviewKind.CreditsScroll:
                    {
                        var travel = bounds.Height + layout.Height;
                        var y = bounds.Bottom - p * travel;
                        DrawText(g, layout, new PointF(origin.X, (float)y), glyph => GlyphStyle.Default(White));
                        break;
                    }
                    default:
                        DrawText(g, layout, origin, glyph => GlyphStyle.Default(White));
                        DrawSceneForeground(g, bounds, kind, time, effect);
                        break;
                }
            }
            finally
            {
                g.Clip = oldClip;
                g.SmoothingMode = oldSmoothing;
                g.PixelOffsetMode = oldPixelOffset;
                g.InterpolationMode = oldInterpolation;
            }
        }

        private static bool ShouldUpperCase(IAdvancedEffectDisplay effect)
        {
            var highlight = effect as AdvancedEffectHighlightBox;
            if (highlight != null)
            {
                return highlight.UpperCase;
            }

            var singleWord = effect as AdvancedEffectSingleWordPop;
            if (singleWord != null)
            {
                return singleWord.UpperCase;
            }

            var bold = effect as AdvancedEffectBoldCaptions;
            if (bold != null)
            {
                return bold.UpperCase;
            }

            var smooth = effect as AdvancedEffectSmoothFill;
            if (smooth != null)
            {
                return smooth.UpperCase;
            }

            var blur = effect as AdvancedEffectBlurInWords;
            if (blur != null)
            {
                return blur.UpperCase;
            }

            return false;
        }

        private static void DrawBackground(Graphics g, RectangleF bounds, EffectPreviewKind kind, double time)
        {
            Color top;
            Color bottom;
            switch (kind)
            {
                case EffectPreviewKind.Matrix:
                    top = Rgb(0x01, 0x0B, 0x04);
                    bottom = Rgb(0x00, 0x14, 0x06);
                    break;
                case EffectPreviewKind.OldMovie:
                    top = Rgb(0x6B, 0x4E, 0x31);
                    bottom = Rgb(0x2E, 0x20, 0x12);
                    break;
                case EffectPreviewKind.Starfield:
                case EffectPreviewKind.StarWarsScroll:
                    top = Rgb(0x02, 0x03, 0x0A);
                    bottom = Rgb(0x08, 0x0A, 0x1C);
                    break;
                case EffectPreviewKind.Snow:
                    top = Rgb(0x1D, 0x2B, 0x45);
                    bottom = Rgb(0x3E, 0x52, 0x70);
                    break;
                case EffectPreviewKind.Rain:
                    top = Rgb(0x14, 0x1C, 0x26);
                    bottom = Rgb(0x27, 0x33, 0x40);
                    break;
                case EffectPreviewKind.Fireflies:
                    top = Rgb(0x08, 0x14, 0x12);
                    bottom = Rgb(0x14, 0x2A, 0x1E);
                    break;
                case EffectPreviewKind.Hearts:
                    top = Rgb(0x3A, 0x10, 0x2A);
                    bottom = Rgb(0x6A, 0x1F, 0x45);
                    break;
                case EffectPreviewKind.Confetti:
                    top = Rgb(0x1C, 0x14, 0x3A);
                    bottom = Rgb(0x38, 0x22, 0x5E);
                    break;
                default:
                    top = Rgb(0x24, 0x2C, 0x48);
                    bottom = Rgb(0x0D, 0x10, 0x1C);
                    break;
            }

            using (var brush = new LinearGradientBrush(bounds, top, bottom, LinearGradientMode.Vertical))
            {
                g.FillRectangle(brush, bounds);
            }

            if (kind == EffectPreviewKind.Starfield)
            {
                DrawStarfield(g, bounds, time);
            }
            else if (kind == EffectPreviewKind.StarWarsScroll)
            {
                DrawStaticStars(g, bounds, 60);
            }
            else if (kind == EffectPreviewKind.Rain)
            {
                DrawRain(g, bounds, time);
            }
            else if (kind != EffectPreviewKind.Matrix && kind != EffectPreviewKind.OldMovie &&
                     kind != EffectPreviewKind.Snow && kind != EffectPreviewKind.Fireflies &&
                     kind != EffectPreviewKind.Hearts && kind != EffectPreviewKind.Confetti)
            {
                // a soft "scene" - a sun glow and a horizon - so it reads as video, not as a flat card
                var glowRect = new RectangleF(
                    (float)(bounds.X + bounds.Width * 0.15),
                    (float)(bounds.Y - bounds.Height * 0.3),
                    (float)(bounds.Width * 1.2),
                    (float)(bounds.Height * 1.2));
                FillRadialEllipse(g, glowRect, Color.FromArgb(0x55, 0xFF, 0x9A, 0x6B), Color.FromArgb(0x00, 0xFF, 0x9A, 0x6B));

                using (var path = new GraphicsPath())
                {
                    path.StartFigure();
                    path.AddLine(bounds.Left, bounds.Bottom, bounds.Left, (float)(bounds.Top + bounds.Height * 0.72));
                    path.AddBezier(
                        bounds.Left, (float)(bounds.Top + bounds.Height * 0.72),
                        (float)(bounds.Left + bounds.Width * 0.3), (float)(bounds.Top + bounds.Height * 0.6),
                        (float)(bounds.Left + bounds.Width * 0.6), (float)(bounds.Top + bounds.Height * 0.82),
                        bounds.Right, (float)(bounds.Top + bounds.Height * 0.66));
                    path.AddLine(bounds.Right, (float)(bounds.Top + bounds.Height * 0.66), bounds.Right, bounds.Bottom);
                    path.CloseFigure();
                    using (var brush = new SolidBrush(Color.FromArgb(0x70, 0x05, 0x07, 0x10)))
                    {
                        g.FillPath(brush, path);
                    }
                }
            }
        }

        private static void DrawSceneForeground(Graphics g, RectangleF bounds, EffectPreviewKind kind, double time, IAdvancedEffectDisplay effect)
        {
            var area = bounds.Width * bounds.Height;
            var density = Clamp(area / (128.0 * 72.0), 1, 12);
            if (kind == EffectPreviewKind.Snow)
            {
                var snow = effect as AdvancedEffectSnow;
                var flakeFactor = snow == null ? 1 : Clamp(snow.FlakeCount / 200.0, 0.3, 4);
                var count = (int)(30 * Math.Sqrt(density) * flakeFactor);
                for (var i = 0; i < count; i++)
                {
                    var depth = 0.4 + 0.6 * Hash(i, 2);
                    var y = Wrap(Hash(i, 1) + time * 0.08 * depth, -0.05, 1.05);
                    var x = Hash(i, 0) + Math.Sin(time * 1.2 + i) * 0.02;
                    var r = (float)Math.Max(0.8, bounds.Height * 0.012 * depth);
                    using (var brush = new SolidBrush(Color.FromArgb((int)(255 * (0.35 + 0.55 * depth)), 255, 255, 255)))
                    {
                        g.FillEllipse(brush,
                            (float)(bounds.X + x * bounds.Width) - r,
                            (float)(bounds.Y + y * bounds.Height) - r,
                            r * 2, r * 2);
                    }
                }
            }
            else if (kind == EffectPreviewKind.Fireflies)
            {
                var count = (int)(12 * Math.Sqrt(density));
                for (var i = 0; i < count; i++)
                {
                    var x = Hash(i, 0) + Math.Sin(time * 0.6 + i * 1.7) * 0.05;
                    var y = Hash(i, 1) + Math.Cos(time * 0.5 + i * 2.3) * 0.05;
                    var pulse = 0.35 + 0.65 * Math.Pow(Math.Abs(Math.Sin(time * 1.5 + i)), 2);
                    var cx = (float)(bounds.X + Wrap(x, 0, 1) * bounds.Width);
                    var cy = (float)(bounds.Y + Wrap(y, 0, 1) * bounds.Height * 0.8);
                    var r = (float)(bounds.Height * 0.05);
                    using (var glow = new GraphicsPath())
                    {
                        glow.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                        using (var brush = new PathGradientBrush(glow))
                        {
                            brush.CenterPoint = new PointF(cx, cy);
                            brush.CenterColor = Color.FromArgb((int)(230 * pulse), 0xFF, 0xE0, 0x6A);
                            brush.SurroundColors = new[] { Color.FromArgb(0, 0xFF, 0xA0, 0x10) };
                            g.FillPath(brush, glow);
                        }
                    }
                }
            }
            else if (kind == EffectPreviewKind.Confetti)
            {
                DrawConfetti(g, bounds, time, density);
            }
            else if (kind == EffectPreviewKind.Hearts)
            {
                DrawHearts(g, bounds, time, density);
            }
        }

        private static void DrawStarfield(Graphics g, RectangleF bounds, double time)
        {
            var centerX = bounds.X + bounds.Width / 2;
            var centerY = bounds.Y + bounds.Height / 2;
            var maxR = Math.Sqrt(bounds.Width * bounds.Width + bounds.Height * bounds.Height) / 2;
            var count = (int)Clamp(bounds.Width * bounds.Height / 150, 40, 400);
            for (var i = 0; i < count; i++)
            {
                var angle = Hash(i, 0) * Math.PI * 2;
                var phase = Wrap(Hash(i, 1) + time * 0.25, 0, 1);
                var d = phase * phase * maxR;
                var d0 = Math.Max(0, d - maxR * 0.06 * phase);
                var cos = Math.Cos(angle);
                var sin = Math.Sin(angle);
                var alpha = (int)(255 * Math.Min(1, phase * 1.6));
                using (var pen = new Pen(Color.FromArgb(alpha, 255, 255, 255), (float)Math.Max(0.6, phase * 2.2)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen,
                        (float)(centerX + cos * d0), (float)(centerY + sin * d0),
                        (float)(centerX + cos * d), (float)(centerY + sin * d));
                }
            }
        }

        private static void DrawStaticStars(Graphics g, RectangleF bounds, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var r = (float)(0.5 + Hash(i, 2) * 0.9);
                var alpha = (int)(255 * (0.3 + 0.6 * Hash(i, 3)));
                using (var brush = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                {
                    g.FillEllipse(brush,
                        (float)(bounds.X + Hash(i, 0) * bounds.Width) - r,
                        (float)(bounds.Y + Hash(i, 1) * bounds.Height) - r,
                        r * 2, r * 2);
                }
            }
        }

        private static void DrawRain(Graphics g, RectangleF bounds, double time)
        {
            var count = (int)Clamp(bounds.Width * bounds.Height / 300, 30, 300);
            for (var i = 0; i < count; i++)
            {
                var depth = 0.3 + 0.7 * Hash(i, 2);
                var y = Wrap(Hash(i, 1) + time * 1.1 * depth, -0.1, 1.1);
                var x = Hash(i, 0);
                var length = bounds.Height * 0.08 * depth;
                var sx = (float)(bounds.X + x * bounds.Width);
                var sy = (float)(bounds.Y + y * bounds.Height);
                var alpha = (int)(255 * (0.25 + 0.45 * depth));
                using (var pen = new Pen(Color.FromArgb(alpha, 0xAE, 0xC8, 0xE8), (float)Math.Max(0.6, depth * 1.4)))
                {
                    g.DrawLine(pen, sx, sy, (float)(sx - length * 0.15), (float)(sy + length));
                }
            }
        }

        private static void DrawMatrixRain(Graphics g, RectangleF bounds, double time, double size)
        {
            size = Math.Max(5, size);
            var columns = (int)(bounds.Width / (size * 0.9));
            const int trail = 7;
            for (var c = 0; c < columns; c++)
            {
                var speed = 0.25 + 0.35 * Hash(c, 1);
                var head = Wrap(Hash(c, 0) + time * speed, 0, 1.4) * bounds.Height;
                for (var k = 0; k < trail; k++)
                {
                    var y = head - k * size * 1.05;
                    if (y < bounds.Top - size || y > bounds.Bottom)
                    {
                        continue;
                    }

                    var ch = MatrixChars[(int)(Hash(c * 31 + k, (int)(time * 6)) * MatrixChars.Length) % MatrixChars.Length].ToString();
                    var glyph = GetGlyph(ch, size);
                    if (glyph.Path == null || glyph.Path.PointCount == 0)
                    {
                        continue;
                    }

                    var color = k == 0 ? Rgb(0xD8, 0xFF, 0xE0) : Rgb(0x00, 0xE0, 0x41);
                    var alpha = (int)(255 * 0.85 * (1 - k / (double)trail));
                    using (var brush = new SolidBrush(Color.FromArgb(alpha, color)))
                    {
                        var state = g.Save();
                        try
                        {
                            g.TranslateTransform((float)(bounds.X + c * size * 0.9 + size * 0.2), (float)y);
                            g.FillPath(brush, glyph.Path);
                        }
                        finally
                        {
                            g.Restore(state);
                        }
                    }
                }
            }
        }

        private static void DrawConfetti(Graphics g, RectangleF bounds, double time, double density)
        {
            var t = time % CycleSeconds;
            var count = (int)(36 * Math.Sqrt(density));
            var palette = new[]
            {
                Rgb(0xFF, 0x4D, 0x6D), Rgb(0xFF, 0xC4, 0x3D), Rgb(0x3D, 0xD6, 0xFF),
                Rgb(0x7C, 0xFF, 0x6B), Rgb(0xB3, 0x6B, 0xFF),
            };
            var gravity = bounds.Height * 0.9;
            var w = (float)Math.Max(2, bounds.Height * 0.035);
            for (var i = 0; i < count; i++)
            {
                var fromLeft = i % 2 == 0;
                var angle = (fromLeft ? -70 : -110) + (Hash(i, 0) - 0.5) * 50;
                var speed = bounds.Height * (0.9 + Hash(i, 1) * 0.8);
                var rad = angle * Math.PI / 180;
                var x = (fromLeft ? bounds.Left : bounds.Right) + Math.Cos(rad) * speed * t;
                var y = bounds.Bottom + Math.Sin(rad) * speed * t + 0.5 * gravity * t * t;
                if (y > bounds.Bottom + 10)
                {
                    continue;
                }

                var spin = t * (4 + Hash(i, 2) * 6) + i;
                var scaleY = (float)(Math.Abs(Math.Cos(spin * 1.3)) + 0.15);
                using (var path = new GraphicsPath())
                {
                    path.AddRectangle(new RectangleF(0, 0, w, w / 2));
                    using (var matrix = new Matrix())
                    {
                        matrix.Translate(-w / 2, -w / 4, MatrixOrder.Append);
                        matrix.Scale(1, scaleY, MatrixOrder.Append);
                        matrix.Rotate((float)(spin * 180 / Math.PI), MatrixOrder.Append);
                        matrix.Translate((float)x, (float)y, MatrixOrder.Append);
                        path.Transform(matrix);
                    }

                    using (var brush = new SolidBrush(palette[i % palette.Length]))
                    {
                        g.FillPath(brush, path);
                    }
                }
            }
        }

        private static void DrawHearts(Graphics g, RectangleF bounds, double time, double density)
        {
            var heart = GetHeartPath();
            var count = (int)(14 * Math.Sqrt(density));
            for (var i = 0; i < count; i++)
            {
                var depth = 0.5 + 0.5 * Hash(i, 2);
                var y = Wrap(Hash(i, 1) + time * 0.09 * depth, -0.1, 1.1);
                var x = Hash(i, 0) + Math.Sin(time + i) * 0.03;
                var size = (float)(bounds.Height * 0.08 * depth);
                var color = i % 3 == 0 ? Rgb(0xFF, 0x8F, 0xB8) : i % 3 == 1 ? Rgb(0xFF, 0x3D, 0x6E) : Rgb(0xE0, 0x1E, 0x55);
                using (var path = (GraphicsPath)heart.Clone())
                {
                    using (var matrix = new Matrix())
                    {
                        matrix.Translate(-0.5f, -0.5f, MatrixOrder.Append);
                        matrix.Rotate((float)(Math.Sin(time * 1.5 + i) * 0.4 * 180 / Math.PI), MatrixOrder.Append);
                        matrix.Scale(size, size, MatrixOrder.Append);
                        matrix.Translate((float)(bounds.X + x * bounds.Width), (float)(bounds.Y + y * bounds.Height), MatrixOrder.Append);
                        path.Transform(matrix);
                    }

                    using (var brush = new SolidBrush(Color.FromArgb(217, color)))
                    {
                        g.FillPath(brush, path);
                    }
                }
            }
        }

        private static GraphicsPath GetHeartPath()
        {
            if (_heartPath != null)
            {
                return _heartPath;
            }

            var path = new GraphicsPath();
            path.StartFigure();
            path.AddBezier(0.5f, 0.95f, 0.1f, 0.65f, -0.05f, 0.35f, 0.2f, 0.15f);
            path.AddBezier(0.2f, 0.15f, 0.35f, 0.03f, 0.48f, 0.12f, 0.5f, 0.25f);
            path.AddBezier(0.5f, 0.25f, 0.52f, 0.12f, 0.65f, 0.03f, 0.8f, 0.15f);
            path.AddBezier(0.8f, 0.15f, 1.05f, 0.35f, 0.9f, 0.65f, 0.5f, 0.95f);
            path.CloseFigure();
            _heartPath = path;
            return path;
        }

        private static void DrawOldMovieOverlay(Graphics g, RectangleF bounds, int frame)
        {
            for (var i = 0; i < 2; i++)
            {
                if (Hash(frame, 10 + i) < 0.55)
                {
                    var x = (float)(bounds.X + Hash(frame, 20 + i) * bounds.Width);
                    using (var pen = new Pen(Color.FromArgb(115, 0xF0, 0xE6, 0xD2), 1f))
                    {
                        g.DrawLine(pen, x, bounds.Top, x + 2, bounds.Bottom);
                    }
                }
            }

            for (var i = 0; i < 6; i++)
            {
                var r = (float)Math.Max(0.7, Hash(frame * 7 + i, 4) * bounds.Height * 0.012);
                using (var brush = new SolidBrush(Color.FromArgb(153, 0, 0, 0)))
                {
                    g.FillEllipse(brush,
                        (float)(bounds.X + Hash(frame * 7 + i, 5) * bounds.Width) - r,
                        (float)(bounds.Y + Hash(frame * 7 + i, 6) * bounds.Height) - r,
                        r * 2, r * 2);
                }
            }

            FillRadialRect(g, bounds, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0xD0, 0x10, 0x08, 0x02), 0.55f);
        }

        private static void DrawTvClose(Graphics g, RectangleF bounds, PreviewTextLayout layout, PointF origin, double p)
        {
            DrawText(g, layout, origin, glyph => GlyphStyle.Default(White));
            if (p > 0.62)
            {
                FillRect(g, bounds, Black, 1);
                return;
            }

            var q = EaseInCubic(Clamp01(p / 0.6));
            FillRect(g, bounds, White, q * 0.9);
            var bar = (float)(q * bounds.Height / 2);
            using (var brush = new SolidBrush(Black))
            {
                g.FillRectangle(brush, bounds.X, bounds.Y, bounds.Width, bar);
                g.FillRectangle(brush, bounds.X, bounds.Bottom - bar, bounds.Width, bar);
            }
        }

        private static void DrawWordPop(Graphics g, PreviewTextLayout layout, PointF origin, double p, AdvancedEffectFancyKaraoke effect)
        {
            var activeColor = effect == null ? White : effect.ActiveWordColor;
            var inactiveColor = effect == null ? Color.FromArgb(0xEE, 0xEE, 0xEE, 0xEE) : effect.InactiveWordColor;
            Color? glow = null;
            if (effect == null || effect.ApplyGlow)
            {
                glow = effect == null ? Rgb(0xFF, 0xDD, 0x00) : (Color?)effect.GlowColor;
            }

            var active = Math.Min(layout.WordCount - 1, (int)(Clamp01(p / 0.9) * layout.WordCount));
            var local = Clamp01(p / 0.9 * layout.WordCount - active);
            var pop = 1 + 0.18 * EaseOutBack(Clamp01(local * 4), 2.5) - 0.06 * Clamp01(local * 4 - 1);
            var inactiveBrush = Rgb(inactiveColor.R, inactiveColor.G, inactiveColor.B);
            var inactiveOpacity = Math.Max(0.35, inactiveColor.A / 255.0 * 0.7);
            DrawText(g, layout, origin, glyph => glyph.Word == active
                ? GlyphStyle.Default(activeColor).With(s =>
                {
                    s.ScaleX = pop;
                    s.ScaleY = pop;
                    s.Glow = glow;
                })
                : GlyphStyle.Default(inactiveBrush).With(s => s.Opacity = inactiveOpacity));
        }

        private static void GetActiveWord(PreviewTextLayout layout, double p, out int active, out double seconds)
        {
            var progress = Clamp01(p / 0.9) * layout.WordCount;
            active = Math.Min(layout.WordCount - 1, (int)progress);
            seconds = (progress - active) * CycleSeconds * 0.9 / layout.WordCount;
        }

        private static RectangleF GetWordBounds(PreviewTextLayout layout, int word)
        {
            double left = double.MaxValue, right = double.MinValue, top = 0, height = 0;
            foreach (var glyph in layout.Glyphs)
            {
                if (glyph.Word == word && !glyph.IsSpace)
                {
                    left = Math.Min(left, glyph.X);
                    right = Math.Max(right, glyph.X + glyph.Width);
                    top = glyph.Y;
                    height = glyph.Height;
                }
            }

            return left > right ? RectangleF.Empty : new RectangleF((float)left, (float)top, (float)(right - left), (float)height);
        }

        private static double ScaledWordShift(PreviewGlyph glyph, int active, int activeLine, double wordLeft, double wordRight, double scale)
        {
            if (glyph.Line != activeLine)
            {
                return 0;
            }

            var extra = (scale - 1) * (wordRight - wordLeft) / 2;
            if (glyph.Word < active)
            {
                return -extra;
            }

            return glyph.Word > active ? extra : (glyph.X + glyph.Width / 2 - (wordLeft + wordRight) / 2) * (scale - 1);
        }

        private static int GetWordLine(PreviewTextLayout layout, int word)
        {
            foreach (var glyph in layout.Glyphs)
            {
                if (glyph.Word == word && !glyph.IsSpace)
                {
                    return glyph.Line;
                }
            }

            return 0;
        }

        private static double WordPopScale(double secondsIntoWord, double from = 1.12)
        {
            return secondsIntoWord >= 0.12 ? 1 : from + (1 - from) * EaseOutCubic(secondsIntoWord / 0.12);
        }

        private static void DrawHighlightBox(Graphics g, PreviewTextLayout layout, PointF origin, double p, AdvancedEffectHighlightBox effect)
        {
            var boxColor = effect == null ? Rgb(0x7C, 0x3A, 0xED) : effect.BoxColor;
            var activeColor = effect == null ? White : effect.ActiveTextColor;
            int active;
            double seconds;
            GetActiveWord(layout, p, out active, out seconds);
            var word = GetWordBounds(layout, active);
            var s = WordPopScale(seconds, 1.1);
            var centerX = (float)(origin.X + (word.Left + word.Right) / 2);
            var centerY = (float)(origin.Y + word.Top + word.Height / 2);
            var pad = layout.FontSize * 0.16;
            var line = GetWordLine(layout, active);

            var box = new RectangleF(
                (float)(origin.X + word.Left - pad),
                (float)(origin.Y + word.Top + word.Height * 0.08),
                (float)(word.Width + pad * 2),
                (float)(word.Height * 0.92));
            using (var path = RoundedRectPath(box, (float)(layout.FontSize * 0.06)))
            using (var matrix = ScaleAboutMatrix(centerX, centerY, s, s))
            {
                path.Transform(matrix);
                using (var brush = new SolidBrush(boxColor))
                {
                    g.FillPath(brush, path);
                }
            }

            var wordLeft = (double)word.Left;
            var wordRight = (double)word.Right;
            DrawText(g, layout, origin, glyph => glyph.Word == active
                ? GlyphStyle.Default(activeColor).With(style =>
                {
                    style.ScaleX = s;
                    style.ScaleY = s;
                    style.Dx = ScaledWordShift(glyph, active, line, wordLeft, wordRight, s);
                })
                : GlyphStyle.Default(White).With(style => style.Dx = ScaledWordShift(glyph, active, line, wordLeft, wordRight, s)));
        }

        private static void DrawSingleWordPop(Graphics g, RectangleF bounds, string text, double fontSize, double p, AdvancedEffectSingleWordPop effect)
        {
            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return;
            }

            var progress = Clamp01(p / 0.9) * words.Length;
            var active = Math.Min(words.Length - 1, (int)progress);
            var seconds = (progress - active) * CycleSeconds * 0.9 / words.Length;
            var size = Clamp((effect == null ? 150 : effect.TextSizePercent) / 100.0, 0.5, 2.2);
            var layout = GetLayout(words[active], fontSize * size, bounds.Width * 0.9, 1);
            var origin = new PointF(
                (float)(bounds.X + (bounds.Width - layout.Width) / 2),
                (float)(bounds.Bottom - layout.Height - bounds.Height * 0.1));
            var s = seconds < 0.09
                ? 0.55 + (1.12 - 0.55) * EaseOutCubic(seconds / 0.09)
                : WordPopScale(seconds - 0.09);
            var fill = effect == null ? White : effect.TextColor;
            DrawText(g, layout, origin, glyph => GlyphStyle.Default(fill), true, 1, s);
        }

        private static void DrawBoldCaptions(Graphics g, PreviewTextLayout layout, PointF origin, double p, AdvancedEffectBoldCaptions effect)
        {
            var highlight = effect == null ? Rgb(0xFF, 0xD6, 0x0A) : effect.HighlightColor;
            int active;
            double seconds;
            GetActiveWord(layout, p, out active, out seconds);
            var word = GetWordBounds(layout, active);
            var line = GetWordLine(layout, active);
            var s = 1.15 * WordPopScale(seconds, 1.09);
            var wordLeft = (double)word.Left;
            var wordRight = (double)word.Right;
            DrawText(g, layout, origin, glyph => glyph.Word == active
                ? GlyphStyle.Default(highlight).With(style =>
                {
                    style.ScaleX = s;
                    style.ScaleY = s;
                    style.Dx = ScaledWordShift(glyph, active, line, wordLeft, wordRight, s);
                })
                : GlyphStyle.Default(White).With(style => style.Dx = ScaledWordShift(glyph, active, line, wordLeft, wordRight, s)), true, 1.6);
        }

        private static void DrawSmoothFill(Graphics g, PreviewTextLayout layout, PointF origin, double p, AdvancedEffectSmoothFill effect)
        {
            var fill = effect == null ? Rgb(0xFF, 0xD6, 0x0A) : effect.FillColor;
            var baseColor = effect == null ? White : effect.BaseColor;
            var progress = Clamp01(p / 0.9) * layout.WordCount;
            var active = Math.Min(layout.WordCount - 1, (int)progress);
            var fraction = progress - active;
            DrawText(g, layout, origin, glyph => GlyphStyle.Default(glyph.Word < active ? fill : baseColor));

            var word = GetWordBounds(layout, active);
            var clip = new RectangleF(
                (float)(origin.X + word.Left - layout.FontSize * 0.2),
                (float)(origin.Y + word.Top - layout.FontSize * 0.2),
                (float)(word.Width * fraction + layout.FontSize * 0.2),
                (float)(word.Height + layout.FontSize * 0.4));
            var state = g.Save();
            try
            {
                g.SetClip(clip, CombineMode.Intersect);
                DrawText(g, layout, origin, glyph => GlyphStyle.Default(fill).With(s => s.Opacity = glyph.Word == active ? 1 : 0));
            }
            finally
            {
                g.Restore(state);
            }
        }

        private static void DrawBlurInWords(Graphics g, PreviewTextLayout layout, PointF origin, double p, AdvancedEffectBlurInWords effect)
        {
            var rise = effect == null || effect.Rise;
            var seconds = p * CycleSeconds;
            var perWord = CycleSeconds * 0.8 / layout.WordCount;
            DrawText(g, layout, origin, glyph =>
            {
                var local = seconds - glyph.Word * perWord;
                if (local <= 0)
                {
                    return GlyphStyle.Default(White).With(s => s.Opacity = 0);
                }

                var reveal = Clamp01(local / 0.25);
                var sy = !rise ? 1 : local < 0.25 ? 0.4 + (1.12 - 0.4) * EaseOutCubic(reveal) : WordPopScale(local - 0.25);
                return GlyphStyle.Default(White).With(s =>
                {
                    s.Opacity = reveal;
                    s.ScaleY = sy;
                    s.Dy = (1 - sy) * glyph.Height * 0.25;
                    if (reveal < 1)
                    {
                        s.Glow = Color.FromArgb((int)(200 * (1 - reveal)), 255, 255, 255);
                    }
                });
            });
        }

        private static void DrawRollingCaptions(Graphics g, RectangleF bounds, string text, double fontSize, double p)
        {
            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return;
            }

            var half = Math.Max(1, (words.Length + 1) / 2);
            var first = GetLayout(string.Join(" ", words.Take(half)), fontSize, bounds.Width * 0.9, 1);
            var second = GetLayout(words.Length > half ? string.Join(" ", words.Skip(half)) : string.Join(" ", words), fontSize, bounds.Width * 0.9, 1);
            var bottom = bounds.Bottom - bounds.Height * 0.1;
            var slide = first.LineHeight * 0.8;

            var firstIn = EaseOutCubic(Clamp01(p / 0.08));
            var secondIn = EaseOutCubic(Clamp01((p - 0.45) / 0.08));
            var fadeOut = Clamp01((1 - p) / 0.06);
            var firstY = bottom - first.Height + (1 - firstIn) * slide - secondIn * second.LineHeight;
            var firstOpacity = Math.Min(firstIn, 1 - 0.45 * secondIn) * fadeOut;
            DrawText(g, first, new PointF((float)(bounds.X + (bounds.Width - first.Width) / 2), (float)firstY),
                glyph => GlyphStyle.Default(White).With(s => s.Opacity = firstOpacity));
            if (p >= 0.45)
            {
                var secondY = bottom - second.Height + (1 - secondIn) * slide;
                DrawText(g, second, new PointF((float)(bounds.X + (bounds.Width - second.Width) / 2), (float)secondY),
                    glyph => GlyphStyle.Default(White).With(s => s.Opacity = secondIn * fadeOut));
            }
        }

        private static void DrawGlitch(Graphics g, RectangleF bounds, PreviewTextLayout layout, PointF origin, double time)
        {
            var frame = (int)(time * 12);
            var glitching = Hash(frame, 1) < 0.4;
            var offset = glitching ? layout.FontSize * (0.06 + 0.1 * Hash(frame, 2)) : layout.FontSize * 0.02;
            var red = Rgb(0xFF, 0x20, 0x50);
            var cyan = Rgb(0x20, 0xF0, 0xFF);
            DrawText(g, layout, origin, glyph => GlyphStyle.Default(red).With(s =>
            {
                s.Dx = -offset;
                s.Opacity = 0.75;
            }), false);
            DrawText(g, layout, origin, glyph => GlyphStyle.Default(cyan).With(s =>
            {
                s.Dx = offset;
                s.Opacity = 0.75;
            }), false);
            DrawText(g, layout, origin, glyph => GlyphStyle.Default(White).With(s =>
            {
                s.Dx = glitching && Hash(frame * 13 + glyph.Line, 3) < 0.5
                    ? (Hash(frame, glyph.Line + 5) - 0.5) * layout.FontSize * 0.5
                    : 0;
            }));

            if (glitching && Hash(frame, 4) < 0.4)
            {
                var y = (float)(bounds.Y + Hash(frame, 6) * bounds.Height);
                FillRect(g, new RectangleF(bounds.X, y, bounds.Width, (float)(bounds.Height * 0.04)), White, 0.5);
            }

            if (Hash(frame, 7) < 0.06)
            {
                FillRect(g, bounds, White, 0.35);
            }
        }

        private static void DrawCinematicTitle(Graphics g, RectangleF bounds, PreviewTextLayout layout, double p)
        {
            var bar = (float)(bounds.Height * 0.12);
            var origin = new PointF(
                (float)(bounds.X + (bounds.Width - layout.Width) / 2),
                (float)(bounds.Y + (bounds.Height - layout.Height) / 2));
            var e = EaseOutCubic(Clamp01(p / 0.65));
            var opacity = Math.Min(Clamp01(p / 0.35), Clamp01((1 - p) / 0.12));
            var tracking = layout.FontSize * 0.45 * (1 - e);
            var gold = Rgb(0xF6, 0xEB, 0xD0);
            DrawText(g, layout, origin, glyph => GlyphStyle.Default(gold).With(s =>
            {
                s.Dx = (glyph.Index - (layout.VisibleCount - 1) / 2.0) * tracking;
                s.Opacity = opacity;
                if (e < 0.95)
                {
                    s.Glow = Color.FromArgb((int)(160 * (1 - e)), 0xFF, 0xF4, 0xDC);
                }
            }), false);
            using (var brush = new SolidBrush(Black))
            {
                g.FillRectangle(brush, bounds.X, bounds.Y, bounds.Width, bar);
                g.FillRectangle(brush, bounds.X, bounds.Bottom - bar, bounds.Width, bar);
            }
        }

        private static void DrawLowerThird(Graphics g, RectangleF bounds, PreviewTextLayout layout, double p, AdvancedEffectLowerThird effect)
        {
            var accent = effect == null ? Rgb(0x00, 0xB4, 0xFF) : effect.AccentColor;
            var x = bounds.X + bounds.Width * 0.06;
            var y = bounds.Bottom - bounds.Height * 0.14 - layout.Height;
            var barIn = EaseOutCubic(Clamp01(p / 0.18));
            var panelIn = EaseOutCubic(Clamp01((p - 0.1) / 0.25));
            var textIn = Clamp01((p - 0.2) / 0.2);
            var outFade = Clamp01((1 - p) / 0.1);
            var pad = layout.FontSize * 0.4;
            var barWidth = Math.Max(2, layout.FontSize * 0.22);
            var panelWidth = (layout.Width + pad * 2) * panelIn;

            using (var panelBrush = new SolidBrush(Color.FromArgb((int)(0xB8 * outFade), 0x0C, 0x10, 0x18)))
            {
                g.FillRectangle(panelBrush,
                    (float)(x + barWidth), (float)(y - pad), (float)panelWidth, (float)(layout.Height + pad * 2));
            }

            using (var barBrush = new SolidBrush(Color.FromArgb((int)(255 * outFade), accent)))
            {
                g.FillRectangle(barBrush,
                    (float)(x - (1 - barIn) * bounds.Width * 0.2), (float)(y - pad), (float)barWidth, (float)(layout.Height + pad * 2));
            }

            var state = g.Save();
            try
            {
                g.SetClip(new RectangleF((float)(x + barWidth), bounds.Y, (float)panelWidth, bounds.Height), CombineMode.Intersect);
                DrawText(g, layout, new PointF((float)(x + barWidth + pad), (float)y), glyph => GlyphStyle.Default(White).With(s =>
                {
                    s.Opacity = textIn * outFade;
                    s.Dx = (1 - textIn) * -layout.FontSize;
                }), false);
            }
            finally
            {
                g.Restore(state);
            }
        }

        private static void DrawStarWars(Graphics g, RectangleF bounds, PreviewTextLayout layout, double p)
        {
            var yellow = Rgb(0xFF, 0xE8, 0x1F);
            var centerX = bounds.X + bounds.Width / 2;
            var top = bounds.Bottom - p * (bounds.Height + layout.Height) * 1.1;
            var textOrigin = new PointF((float)(centerX - layout.Width / 2), (float)top);
            DrawText(g, layout, textOrigin, glyph =>
            {
                var y = top + glyph.Y + glyph.Height / 2;
                var depth = Clamp01((y - bounds.Y) / bounds.Height);
                var s = 0.25 + 0.85 * depth;
                var glyphCenterX = textOrigin.X + glyph.X + glyph.Width / 2;
                return GlyphStyle.Default(yellow).With(style =>
                {
                    style.ScaleX = s;
                    style.ScaleY = s;
                    style.Dx = (glyphCenterX - centerX) * (s - 1);
                    style.Opacity = Clamp01(depth * 2.5);
                });
            }, false);
        }

        private static void DrawText(Graphics g, PreviewTextLayout layout, PointF origin, Func<PreviewGlyph, GlyphStyle> styleFor, bool outline = true, double outlineScale = 1, double globalScale = 1)
        {
            var outlineWidth = (float)Math.Max(1, layout.FontSize * 0.12 * outlineScale);
            var layoutCenterX = origin.X + layout.Width / 2;
            var layoutCenterY = origin.Y + layout.Height / 2;

            foreach (var glyph in layout.Glyphs)
            {
                if (glyph.IsSpace)
                {
                    continue;
                }

                var style = styleFor(glyph);
                if (style.Opacity <= 0.01 || Math.Abs(style.ScaleX) < 0.01 || Math.Abs(style.ScaleY) < 0.01)
                {
                    continue;
                }

                var path = glyph.Path;
                var width = glyph.Width;
                if (style.Replacement != null)
                {
                    var replacement = GetGlyph(style.Replacement, layout.FontSize);
                    path = replacement.Path;
                    width = replacement.Width;
                }

                if (path == null || path.PointCount == 0)
                {
                    continue;
                }

                var centerX = origin.X + glyph.X + glyph.Width / 2 + style.Dx;
                var centerY = origin.Y + glyph.Y + glyph.Height / 2 + style.Dy;
                if (Math.Abs(globalScale - 1) > 0.0001)
                {
                    centerX = layoutCenterX + (centerX - layoutCenterX) * globalScale;
                    centerY = layoutCenterY + (centerY - layoutCenterY) * globalScale;
                }

                var scaleX = style.ScaleX * globalScale;
                var scaleY = style.ScaleY * globalScale;
                var opacity = Math.Min(1, style.Opacity);

                using (var matrix = new Matrix())
                {
                    matrix.Translate((float)(-glyph.Width / 2 + (glyph.Width - width) / 2), (float)(-glyph.Height / 2), MatrixOrder.Append);
                    matrix.Scale((float)scaleX, (float)scaleY, MatrixOrder.Append);
                    matrix.Translate((float)centerX, (float)centerY, MatrixOrder.Append);

                    var state = g.Save();
                    try
                    {
                        g.Transform = matrix;

                        if (style.Glow.HasValue)
                        {
                            var glow = style.Glow.Value;
                            for (var k = 0; k < 3; k++)
                            {
                                var alpha = (int)Math.Min(255, glow.A * 0.16 * opacity);
                                if (alpha > 0)
                                {
                                    using (var pen = new Pen(Color.FromArgb(alpha, glow.R, glow.G, glow.B), (float)(layout.FontSize * (0.28 - k * 0.08))))
                                    {
                                        pen.LineJoin = LineJoin.Round;
                                        g.DrawPath(pen, path);
                                    }
                                }
                            }
                        }

                        if (outline)
                        {
                            using (var pen = new Pen(Color.FromArgb((int)(OutlineColor.A * opacity), OutlineColor.R, OutlineColor.G, OutlineColor.B), outlineWidth))
                            {
                                pen.LineJoin = LineJoin.Round;
                                g.DrawPath(pen, path);
                            }
                        }

                        var fillAlpha = (int)Math.Min(255, style.Fill.A * opacity);
                        if (fillAlpha > 0)
                        {
                            using (var brush = new SolidBrush(Color.FromArgb(fillAlpha, style.Fill.R, style.Fill.G, style.Fill.B)))
                            {
                                g.FillPath(brush, path);
                            }
                        }
                    }
                    finally
                    {
                        g.Restore(state);
                    }
                }
            }
        }

        private static PreviewTextLayout GetLayout(string text, double fontSize, double maxWidth, int maxLines)
        {
            fontSize = Math.Round(fontSize * 2) / 2;
            maxWidth = Math.Round(maxWidth);
            var key = text + "|" + fontSize.ToString("0.##", CultureInfo.InvariantCulture) + "|" +
                      maxWidth.ToString("0.##", CultureInfo.InvariantCulture) + "|" + maxLines.ToString(CultureInfo.InvariantCulture);
            PreviewTextLayout cached;
            if (LayoutCache.TryGetValue(key, out cached))
            {
                return cached;
            }

            if (LayoutCache.Count > 200)
            {
                LayoutCache.Clear();
            }

            var layout = BuildLayout(text, fontSize, maxWidth, maxLines);
            LayoutCache[key] = layout;
            return layout;
        }

        private static PreviewTextLayout BuildLayout(string text, double fontSize, double maxWidth, int maxLines)
        {
            var layout = new PreviewTextLayout { FontSize = fontSize };
            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var spaceWidth = GetGlyph(" ", fontSize).Width;
            var lineHeight = GetGlyph("Hg", fontSize).Height * 1.0;
            layout.LineHeight = lineHeight;

            var lines = new List<List<WordInfo>>();
            var current = new List<WordInfo>();
            var currentWidth = 0.0;
            foreach (var word in words)
            {
                var info = new WordInfo { Word = word, Width = MeasureWord(word, fontSize) };
                var needed = current.Count == 0 ? info.Width : currentWidth + spaceWidth + info.Width;
                if (current.Count > 0 && needed > maxWidth)
                {
                    lines.Add(current);
                    current = new List<WordInfo>();
                    needed = info.Width;
                }

                current.Add(info);
                currentWidth = needed;
            }

            if (current.Count > 0)
            {
                lines.Add(current);
            }

            if (lines.Count == 0)
            {
                lines.Add(new List<WordInfo>());
            }

            if (lines.Count > maxLines)
            {
                lines.RemoveRange(maxLines, lines.Count - maxLines);
                var last = lines[lines.Count - 1];
                if (last.Count > 0)
                {
                    var ellipsisWord = last[last.Count - 1].Word + "…";
                    last[last.Count - 1] = new WordInfo { Word = ellipsisWord, Width = MeasureWord(ellipsisWord, fontSize) };
                }
            }

            var index = 0;
            var wordIndex = 0;
            var maxLineWidth = 0.0;
            var lineWidths = new List<double>();
            foreach (var line in lines)
            {
                var width = 0.0;
                for (var i = 0; i < line.Count; i++)
                {
                    width += line[i].Width + (i > 0 ? spaceWidth : 0);
                }

                lineWidths.Add(width);
                maxLineWidth = Math.Max(maxLineWidth, width);
            }

            for (var lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                var line = lines[lineIndex];
                var x = (maxLineWidth - lineWidths[lineIndex]) / 2;
                var y = lineIndex * lineHeight;
                for (var w = 0; w < line.Count; w++)
                {
                    if (w > 0)
                    {
                        layout.Glyphs.Add(new PreviewGlyph
                        {
                            Text = " ", X = x, Y = y, Width = spaceWidth, Height = lineHeight,
                            Index = -1, Word = wordIndex, IsSpace = true, Line = lineIndex,
                        });
                        x += spaceWidth;
                    }

                    var enumerator = StringInfo.GetTextElementEnumerator(line[w].Word);
                    while (enumerator.MoveNext())
                    {
                        var element = enumerator.GetTextElement();
                        var glyph = GetGlyph(element, fontSize);
                        layout.Glyphs.Add(new PreviewGlyph
                        {
                            Text = element,
                            Path = glyph.Path,
                            X = x,
                            Y = y,
                            Width = glyph.Width,
                            Height = lineHeight,
                            Index = index++,
                            Word = wordIndex,
                            Line = lineIndex,
                            WordInLine = w,
                            WordsInLine = line.Count,
                        });
                        x += glyph.Width;
                    }

                    wordIndex++;
                }
            }

            layout.WordCount = Math.Max(1, wordIndex);
            layout.VisibleCount = Math.Max(1, index);
            layout.Width = maxLineWidth;
            layout.Height = lines.Count * lineHeight;
            return layout;
        }

        private static double MeasureWord(string word, double fontSize)
        {
            var width = 0.0;
            var enumerator = StringInfo.GetTextElementEnumerator(word);
            while (enumerator.MoveNext())
            {
                width += GetGlyph(enumerator.GetTextElement(), fontSize).Width;
            }

            return width;
        }

        private static GlyphInfo GetGlyph(string text, double fontSize)
        {
            var key = text + "|" + fontSize.ToString("0.##", CultureInfo.InvariantCulture);
            GlyphInfo cached;
            if (GlyphCache.TryGetValue(key, out cached))
            {
                return cached;
            }

            if (GlyphCache.Count > 4000)
            {
                GlyphCache.Clear();
            }

            double width;
            if (text == " ")
            {
                width = fontSize * 0.276;
            }
            else
            {
                using (var bitmap = new Bitmap(1, 1))
                using (var measureGraphics = Graphics.FromImage(bitmap))
                using (var font = new Font(PreviewFontFamily, (float)fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
                {
                    format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                    width = measureGraphics.MeasureString(text, font, 10000, format).Width;
                }
            }

            GraphicsPath path = null;
            if (!string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    path = new GraphicsPath();
                    path.AddString(text, PreviewFontFamily, (int)FontStyle.Bold, (float)fontSize, new PointF(0, 0), StringFormat.GenericTypographic);
                }
                catch
                {
                    path = null;
                }
            }

            var result = new GlyphInfo { Path = path, Width = width, Height = fontSize * 1.33 };
            GlyphCache[key] = result;
            return result;
        }

        private static void FillRect(Graphics g, RectangleF rect, Color color, double opacity)
        {
            if (opacity > 0.005)
            {
                var alpha = (int)(Math.Min(1, opacity) * 255);
                using (var brush = new SolidBrush(Color.FromArgb(alpha, color.R, color.G, color.B)))
                {
                    g.FillRectangle(brush, rect);
                }
            }
        }

        private static void FillRadialEllipse(Graphics g, RectangleF rect, Color centerColor, Color edgeColor)
        {
            if (rect.Width <= 1 || rect.Height <= 1)
            {
                return;
            }

            using (var path = new GraphicsPath())
            {
                path.AddEllipse(rect);
                using (var brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = centerColor;
                    brush.SurroundColors = new[] { edgeColor };
                    g.FillPath(brush, path);
                }
            }
        }

        private static void FillRadialRect(Graphics g, RectangleF rect, Color centerColor, Color edgeColor, float focus)
        {
            using (var path = new GraphicsPath())
            {
                path.AddRectangle(rect);
                using (var brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = centerColor;
                    brush.SurroundColors = new[] { edgeColor };
                    brush.FocusScales = new PointF(focus, focus);
                    g.FillPath(brush, path);
                }
            }
        }

        private static GraphicsPath RoundedRectPath(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            var diameter = radius * 2;
            if (diameter <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Matrix ScaleAboutMatrix(float centerX, float centerY, double sx, double sy)
        {
            var matrix = new Matrix();
            matrix.Translate(-centerX, -centerY, MatrixOrder.Append);
            matrix.Scale((float)sx, (float)sy, MatrixOrder.Append);
            matrix.Translate(centerX, centerY, MatrixOrder.Append);
            return matrix;
        }

        private static Color Rgb(byte r, byte g, byte b)
        {
            return Color.FromArgb(255, r, g, b);
        }

        private static double Hash(int i, int salt)
        {
            unchecked
            {
                var h = (uint)(i * 374761393 + salt * 668265263);
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }

        private static double Wrap(double value, double min, double max)
        {
            var range = max - min;
            var v = (value - min) % range;
            return (v < 0 ? v + range : v) + min;
        }

        private static double Clamp(double value, double min, double max)
        {
            return value < min ? min : value > max ? max : value;
        }

        private static double Clamp01(double value)
        {
            return value < 0 ? 0 : value > 1 ? 1 : value;
        }

        private static double EaseOutCubic(double x)
        {
            return 1 - Math.Pow(1 - x, 3);
        }

        private static double EaseInCubic(double x)
        {
            return x * x * x;
        }

        private static double EaseInOutSine(double x)
        {
            return -(Math.Cos(Math.PI * x) - 1) / 2;
        }

        private static double EaseOutBack(double x, double overshoot = 1.70158)
        {
            var c3 = overshoot + 1;
            return 1 + c3 * Math.Pow(x - 1, 3) + overshoot * Math.Pow(x - 1, 2);
        }

        private static Color Lerp(Color a, Color b, double t)
        {
            return Color.FromArgb(
                (byte)(a.A + (b.A - a.A) * t),
                (byte)(a.R + (b.R - a.R) * t),
                (byte)(a.G + (b.G - a.G) * t),
                (byte)(a.B + (b.B - a.B) * t));
        }

        private static Color FromHsv(double h, double s, double v)
        {
            var i = (int)(h * 6) % 6;
            var f = h * 6 - Math.Floor(h * 6);
            var p = v * (1 - s);
            var q = v * (1 - f * s);
            var t = v * (1 - (1 - f) * s);
            double r;
            double g;
            double b;
            switch (i)
            {
                case 0:
                    r = v; g = t; b = p;
                    break;
                case 1:
                    r = q; g = v; b = p;
                    break;
                case 2:
                    r = p; g = v; b = t;
                    break;
                case 3:
                    r = p; g = q; b = v;
                    break;
                case 4:
                    r = t; g = p; b = v;
                    break;
                default:
                    r = v; g = p; b = q;
                    break;
            }

            return Rgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
        }
    }
}
