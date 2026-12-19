// The frosted-glass window, using the same technique as Linguix: what is behind the window is
// captured, blurred, slightly saturated and refreshed a few times per second, so it looks the
// same with or without Windows transparency effects / energy saver.

using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using D = System.Drawing;

namespace GlassNotes
{
    class GlassWindow : Window
    {
        protected const double Shadow = 22;   // room around the card for the drop shadow
        protected const double Radius = 18;
        protected readonly Border Card;       // put the window's content in here
        protected readonly Grid Tint = new Grid();
        readonly Grid layers;
        readonly ImageBrush glassBrush = new ImageBrush { Stretch = Stretch.Fill };
        readonly DispatcherTimer refresh;
        double minCardW, minCardH;

        public GlassWindow(double cardW, double cardH, int refreshMs)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = cardW + Shadow * 2;
            Height = cardH + Shadow * 2;
            FontFamily = Ui.TextFont;
            Foreground = Ui.White;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            var radius = new CornerRadius(Radius);
            var shadow = new Border
            {
                CornerRadius = radius, Background = Ui.Rgba(255, 10, 12, 18),
                Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 7, Direction = 270, Opacity = 0.45, Color = Colors.Black }
            };
            var glass = new Border { CornerRadius = radius, Background = glassBrush };

            // Windows-11-style edge: a thin, even hairline, a touch brighter at the top
            var rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(70, 255, 255, 255), 0));
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(34, 255, 255, 255), 0.25));
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(28, 255, 255, 255), 1));
            var shineLayer = new Border { CornerRadius = radius, Background = Noise(), BorderBrush = rim, BorderThickness = new Thickness(1), IsHitTestVisible = false };

            Card = new Border { CornerRadius = radius, Background = Brushes.Transparent };

            // when only the glass changes, re-use the already drawn shadow and content instead of redrawing them
            shadow.CacheMode = new BitmapCache();
            Card.CacheMode = new BitmapCache();
            Tint.CacheMode = new BitmapCache();

            layers = new Grid { Margin = new Thickness(Shadow) };
            layers.Children.Add(shadow);
            layers.Children.Add(glass);
            layers.Children.Add(Tint);
            layers.Children.Add(shineLayer);
            layers.Children.Add(Card);
            Content = layers;

            // keep this window out of screen captures, so the live backdrop never contains the window itself
            SourceInitialized += delegate
            {
                if (!Program.Capturable) Native.SetWindowDisplayAffinity(new WindowInteropHelper(this).Handle, 0x11);
            };
            refresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(refreshMs) };
            refresh.Tick += delegate { CaptureBackdrop(false); };
            // refresh the glass less often while the window is in the background
            Activated += delegate { refresh.Interval = TimeSpan.FromMilliseconds(refreshMs); CaptureBackdrop(false); };
            Deactivated += delegate { refresh.Interval = TimeSpan.FromMilliseconds(Math.Max(refreshMs * 3, 1500)); };
            IsVisibleChanged += delegate
            {
                if (IsVisible) { CaptureBackdrop(true); refresh.Start(); }
                else { refresh.Stop(); glassBrush.ImageSource = null; }
            };
            // follow the window while it is dragged or resized
            LocationChanged += delegate { CaptureBackdrop(false); };
            SizeChanged += delegate { CaptureBackdrop(false); };

            // drag the window by any empty part of the card (not buttons or text boxes)
            Card.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2) return;
                for (var d = e.OriginalSource as DependencyObject; d != null && d != Card;
                     d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
                {
                    var fe = d as FrameworkElement;
                    if (d is TextBoxBase || (fe != null && fe.Cursor == Cursors.Hand)) return;
                }
                try { DragMove(); } catch { }
                OnDragEnd();
            };
        }

        protected virtual void OnDragEnd() { }

        protected void AddTint(Brush b) { Tint.Children.Add(new Border { CornerRadius = new CornerRadius(Radius), Background = b }); }

        /// <summary>The neutral dark-grey layer Windows puts over its acrylic menus.</summary>
        protected void AddAcrylicTint(byte strength)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            g.GradientStops.Add(new GradientStop(Color.FromArgb(strength, 44, 44, 48), 0));
            g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Min(255, strength + 14), 32, 32, 36), 1));
            g.Freeze();
            AddTint(g);
        }

        // fine grain, like the noise texture in Windows acrylic (keeps the blur from looking plasticky)
        static ImageBrush noise;
        static Brush Noise()
        {
            if (noise != null) return noise;
            const int s = 128;
            var px = new byte[s * s * 4];
            var rnd = new Random(7);
            for (int i = 0; i < px.Length; i += 4)
            {
                byte v = (byte)rnd.Next(256);
                const int a = 11;                      // ~4% opacity, premultiplied
                byte p = (byte)(v * a / 255);
                px[i] = p; px[i + 1] = p; px[i + 2] = p; px[i + 3] = (byte)a;
            }
            var bmp = BitmapSource.Create(s, s, 96, 96, PixelFormats.Pbgra32, null, px, s * 4);
            bmp.Freeze();
            noise = new ImageBrush(bmp)
            {
                TileMode = TileMode.Tile, Stretch = Stretch.None,
                Viewport = new Rect(0, 0, s, s), ViewportUnits = BrushMappingMode.Absolute
            };
            noise.Freeze();
            return noise;
        }

        protected double CardWidth { get { return (ActualWidth > 0 ? ActualWidth : Width) - Shadow * 2; } }
        protected double CardHeight { get { return (ActualHeight > 0 ? ActualHeight : Height) - Shadow * 2; } }

        static ControlTemplate gripTemplate;

        /// <summary>Adds a resize handle in the bottom-right corner.</summary>
        protected void EnableResize(double minW, double minH)
        {
            minCardW = minW;
            minCardH = minH;
            if (gripTemplate == null)
                gripTemplate = (ControlTemplate)XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Thumb'>" +
                    "<Grid Background='Transparent'><Path Data='M15,8 L8,15 M15,12 L12,15' Stroke='#60FFFFFF' StrokeThickness='1.4' " +
                    "StrokeStartLineCap='Round' StrokeEndLineCap='Round'/></Grid></ControlTemplate>");
            var grip = new Thumb
            {
                Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Cursor = Cursors.SizeNWSE, Template = gripTemplate, Margin = new Thickness(0, 0, 2, 2), ToolTip = "Drag to resize"
            };
            grip.DragDelta += (s, e) =>
            {
                Width = Math.Max(minCardW + Shadow * 2, Width + e.HorizontalChange);
                Height = Math.Max(minCardH + Shadow * 2, Height + e.VerticalChange);
            };
            grip.DragCompleted += delegate { OnDragEnd(); };
            layers.Children.Add(grip);
        }

        Matrix ToDevice()
        {
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null) return src.CompositionTarget.TransformToDevice;
            var h = new WindowInteropHelper(this).EnsureHandle();
            return HwndSource.FromHwnd(h).CompositionTarget.TransformToDevice;
        }

        /// <summary>Paints the glass now (call before Show so the first frame already looks right).</summary>
        protected void CaptureBackdrop(bool force)
        {
            if (!force && (!IsVisible || WindowState == WindowState.Minimized)) return;
            try
            {
                var m = ToDevice();
                int px = (int)Math.Round((Left + Shadow) * m.M11), py = (int)Math.Round((Top + Shadow) * m.M22);
                int pw = Math.Max(1, (int)Math.Round(CardWidth * m.M11)), ph = Math.Max(1, (int)Math.Round(CardHeight * m.M22));
                var img = Frost(px, py, pw, ph, ref lastHash);
                if (img != null) glassBrush.ImageSource = img; // null = nothing behind changed: no redraw needed
            }
            catch { }
        }

        long lastHash;

        // screen pixels -> blurred, more colourful bitmap.
        // Windows shrinks the screen area straight into a tiny bitmap (HALFTONE averages the pixels),
        // so no full-size copy is ever made. Returns null when the backdrop hasn't changed.
        static BitmapSource Frost(int x, int y, int w, int h, ref long lastHash)
        {
            // ~32 px per sample: shapes and text dissolve completely, only soft colour remains (like Windows acrylic)
            int sw = Math.Max(3, w / 32), sh = Math.Max(3, h / 32);
            using (var small = new D.Bitmap(sw, sh, D.Imaging.PixelFormat.Format32bppRgb))
            {
                using (var g = D.Graphics.FromImage(small))
                {
                    IntPtr dst = g.GetHdc(), screen = Native.GetDC(IntPtr.Zero);
                    try
                    {
                        Native.SetStretchBltMode(dst, 4); // HALFTONE
                        Native.StretchBlt(dst, 0, 0, sw, sh, screen, x, y, w, h, 0x00CC0020);
                    }
                    finally
                    {
                        Native.ReleaseDC(IntPtr.Zero, screen);
                        g.ReleaseHdc(dst);
                    }
                }

                long hash = Hash(small) ^ ((long)w << 40) ^ ((long)h << 20);
                if (hash == lastHash) return null;
                lastHash = hash;

                // blur = tiny image, then smooth upscaling in two steps spreads it out without blocky edges
                int iw = Math.Max(4, w / 10), ih = Math.Max(4, h / 10);
                int mw = Math.Max(4, w / 4), mh = Math.Max(4, h / 4);
                using (var inter = new D.Bitmap(iw, ih))
                using (var mid = new D.Bitmap(mw, mh))
                {
                    using (var g = D.Graphics.FromImage(inter))
                    {
                        g.InterpolationMode = D.Drawing2D.InterpolationMode.HighQualityBicubic;
                        var attrs = new D.Imaging.ImageAttributes();
                        attrs.SetColorMatrix(Saturate(1.35f, 1.0f));
                        attrs.SetWrapMode(D.Drawing2D.WrapMode.TileFlipXY);
                        g.DrawImage(small, new D.Rectangle(0, 0, iw, ih), 0, 0, sw, sh, D.GraphicsUnit.Pixel, attrs);
                    }
                    using (var g = D.Graphics.FromImage(mid))
                    {
                        g.InterpolationMode = D.Drawing2D.InterpolationMode.HighQualityBicubic;
                        var attrs = new D.Imaging.ImageAttributes();
                        attrs.SetWrapMode(D.Drawing2D.WrapMode.TileFlipXY);
                        g.DrawImage(inter, new D.Rectangle(0, 0, mw, mh), 0, 0, iw, ih, D.GraphicsUnit.Pixel, attrs);
                    }
                    return Native.ToBitmapSource(mid);
                }
            }
        }

        static long Hash(D.Bitmap bmp)
        {
            var data = bmp.LockBits(new D.Rectangle(0, 0, bmp.Width, bmp.Height), D.Imaging.ImageLockMode.ReadOnly, D.Imaging.PixelFormat.Format32bppRgb);
            try
            {
                var bytes = new byte[data.Stride * bmp.Height];
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                long h = 1469598103934665603;
                for (int i = 0; i < bytes.Length; i++) h = (h ^ bytes[i]) * 1099511628211;
                return h;
            }
            finally { bmp.UnlockBits(data); }
        }

        static D.Imaging.ColorMatrix Saturate(float s, float bright)
        {
            const float lr = 0.3086f, lg = 0.6094f, lb = 0.0820f;
            float a = (1 - s) * lr, b = (1 - s) * lg, c = (1 - s) * lb;
            return new D.Imaging.ColorMatrix(new[]
            {
                new[] { (a + s) * bright, a * bright, a * bright, 0, 0 },
                new[] { b * bright, (b + s) * bright, b * bright, 0, 0 },
                new[] { c * bright, c * bright, (c + s) * bright, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { 0, 0, 0, 0, 1 }
            });
        }

        protected void FadeIn()
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        }

        /// <summary>Renders the window (glass included) to a PNG. Used by --shot.</summary>
        public void SaveToPng(string file)
        {
            UpdateLayout();
            var m = ToDevice();
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(ActualWidth * m.M11), (int)Math.Ceiling(ActualHeight * m.M22),
                96 * m.M11, 96 * m.M22, PixelFormats.Pbgra32);
            rtb.Render(layers);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(file)) enc.Save(f);
        }
    }
}
