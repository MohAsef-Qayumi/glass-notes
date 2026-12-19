// Shared look: colours, fonts, icon glyphs and small reusable controls.

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using D = System.Drawing;

namespace GlassNotes
{
    // Segoe Fluent Icons / Segoe MDL2 Assets glyphs (both ship with Windows)
    static class G
    {
        public const string Add = "", Close = "", Minimize = "", Search = "",
            Star = "", StarFill = "", Color = "", Popout = "", Delete = "",
            Pin = "", Pinned = "", Check = "", Note = "", Goals = "",
            Bolt = "", Apps = "", Sparkle = "";
    }

    static class Ui
    {
        public static SolidColorBrush Rgba(byte a, byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        public static SolidColorBrush Solid(Color c)
        {
            var br = new SolidColorBrush(c);
            br.Freeze();
            return br;
        }

        public static Color C(byte a, Color c) { return Color.FromArgb(a, c.R, c.G, c.B); }

        public static Color Lighten(Color c, double k)
        {
            return Color.FromRgb((byte)(c.R + (255 - c.R) * k), (byte)(c.G + (255 - c.G) * k), (byte)(c.B + (255 - c.B) * k));
        }

        public static readonly Color Lilac = Color.FromRgb(192, 132, 252);
        public static readonly Color Indigo = Color.FromRgb(129, 140, 248);
        public static readonly Color Cyan = Color.FromRgb(34, 211, 238);
        public static readonly Color Rose = Color.FromRgb(251, 113, 133);

        public static readonly SolidColorBrush White = Rgba(255, 246, 247, 252);
        public static readonly SolidColorBrush Dim = Rgba(205, 232, 236, 250);
        public static readonly SolidColorBrush Faint = Rgba(130, 226, 230, 245);
        public static readonly SolidColorBrush Panel = Rgba(20, 255, 255, 255);
        public static readonly SolidColorBrush Hover = Rgba(38, 255, 255, 255);
        public static readonly SolidColorBrush Stroke = Rgba(36, 255, 255, 255);
        public static readonly SolidColorBrush StrokeHi = Rgba(70, 255, 255, 255);
        public static readonly SolidColorBrush Danger = Rgba(255, 232, 17, 35);
        public static readonly SolidColorBrush Ink = Rgba(255, 14, 12, 32);
        public static readonly SolidColorBrush Selection = Rgba(255, 150, 110, 250);
        public static readonly SolidColorBrush Orange = Rgba(255, 251, 146, 60);
        public static readonly SolidColorBrush Amber = Rgba(255, 251, 191, 36);
        public static readonly SolidColorBrush AccentText = Rgba(255, 205, 190, 255);
        public static readonly LinearGradientBrush Grad = MakeGrad(Lilac, Indigo, Cyan);
        public static readonly LinearGradientBrush GradHover = MakeGrad(Lighten(Lilac, .2), Lighten(Indigo, .2), Lighten(Cyan, .2));

        public static readonly FontFamily TextFont = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        static LinearGradientBrush MakeGrad(Color a, Color b, Color c)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            g.GradientStops.Add(new GradientStop(a, 0));
            g.GradientStops.Add(new GradientStop(b, 0.45));
            g.GradientStops.Add(new GradientStop(c, 1));
            g.Freeze();
            return g;
        }

        public static readonly string[] ColorNames = { "amber", "rose", "mint", "sky", "lilac", "slate" };

        public static Color NoteColor(string name)
        {
            switch (name)
            {
                case "amber": return Color.FromRgb(251, 191, 36);
                case "rose": return Rose;
                case "mint": return Color.FromRgb(52, 211, 153);
                case "sky": return Color.FromRgb(56, 189, 248);
                case "slate": return Color.FromRgb(148, 163, 184);
                default: return Lilac;
            }
        }

        public static DropShadowEffect Glow(Color c, double blur, double opacity)
        {
            return new DropShadowEffect { Color = c, BlurRadius = blur, ShadowDepth = 0, Opacity = opacity };
        }

        // ------------------------------------------------------------ logo (embedded in the exe)
        static BitmapSource logo;
        public static BitmapSource Logo
        {
            get
            {
                if (logo == null)
                {
                    using (var s = typeof(Ui).Assembly.GetManifestResourceStream("GlassNotes.logo.png"))
                    {
                        var bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.StreamSource = s;
                        bi.DecodePixelWidth = 64;
                        bi.EndInit();
                        bi.Freeze();
                        logo = bi;
                    }
                }
                return logo;
            }
        }

        // tray icon at the exact size Windows wants (sharp on any display scaling)
        public static D.Icon TrayIcon()
        {
            int size = System.Windows.Forms.SystemInformation.SmallIconSize.Width;
            using (var s = typeof(Ui).Assembly.GetManifestResourceStream("GlassNotes.logo.png"))
            using (var src = new D.Bitmap(s))
            using (var bmp = new D.Bitmap(size, size))
            {
                using (var g = D.Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = D.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = D.Drawing2D.PixelOffsetMode.HighQuality;
                    g.DrawImage(src, 0, 0, size, size);
                }
                IntPtr h = bmp.GetHicon();
                var icon = (D.Icon)D.Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return icon;
            }
        }

        // ------------------------------------------------------------ controls
        public static TextBlock Glyph(string glyph, double size, Brush fg)
        {
            return new TextBlock
            {
                Text = glyph, FontFamily = IconFont, FontSize = size, Foreground = fg,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static Border IconButton(string glyph, string tip, Action onClick, double size = 30, double glyphSize = 13, bool danger = false)
        {
            var t = Glyph(glyph, glyphSize, Dim);
            var b = new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(9), Background = Brushes.Transparent,
                Child = t, Cursor = Cursors.Hand, ToolTip = tip
            };
            b.MouseEnter += delegate { b.Background = danger ? (Brush)Danger : Hover; t.Foreground = White; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; t.Foreground = (b.Tag as Brush) ?? Dim; };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        /// <summary>Changes an IconButton's resting colour (and optionally its glyph).</summary>
        public static void SetButton(Border iconButton, Brush rest, string glyph = null)
        {
            iconButton.Tag = rest;
            var t = (TextBlock)iconButton.Child;
            if (!iconButton.IsMouseOver) t.Foreground = rest ?? Dim;
            if (glyph != null) t.Text = glyph;
        }

        public static Border Pill(string glyph, string label, string tip, Action onClick, bool primary)
        {
            Brush fg = primary ? (Brush)Ink : White;
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            if (glyph != null)
                row.Children.Add(new TextBlock
                {
                    Text = glyph, FontFamily = IconFont, FontSize = 12, Foreground = fg, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 1, label.Length > 0 ? 8 : 0, 0)
                });
            if (label.Length > 0)
                row.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = fg, VerticalAlignment = VerticalAlignment.Center });
            Brush idle = primary ? (Brush)Grad : Panel, hover = primary ? (Brush)GradHover : Hover;
            var b = new Border
            {
                Child = row, Background = idle, CornerRadius = new CornerRadius(11),
                BorderBrush = primary ? (Brush)Rgba(110, 255, 255, 255) : Stroke, BorderThickness = new Thickness(1),
                Padding = new Thickness(15, 0, 15, 0), Height = 36, Cursor = Cursors.Hand, ToolTip = tip
            };
            if (primary) b.Effect = new DropShadowEffect { Color = Indigo, BlurRadius = 18, ShadowDepth = 3, Direction = 270, Opacity = 0.45 };
            b.MouseEnter += delegate { b.Background = hover; };
            b.MouseLeave += delegate { b.Background = idle; };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        public static TextBox PlainBox(double size)
        {
            return new TextBox
            {
                FontSize = size, FontFamily = TextFont, Foreground = White, CaretBrush = White, Background = Brushes.Transparent,
                BorderThickness = new Thickness(0), Padding = new Thickness(0), SelectionBrush = Selection, SelectionOpacity = 0.45
            };
        }

        /// <summary>Puts a grey hint behind an empty text box. Configure the box first.</summary>
        public static Grid WithPlaceholder(TextBox box, string text, out TextBlock hint)
        {
            var ph = new TextBlock
            {
                Text = text, Foreground = Faint, FontSize = box.FontSize, FontFamily = box.FontFamily, FontWeight = box.FontWeight,
                IsHitTestVisible = false, Margin = new Thickness(2, 0, 0, 0),
                VerticalAlignment = box.AcceptsReturn ? VerticalAlignment.Top : VerticalAlignment.Center
            };
            Action sync = () => ph.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            box.TextChanged += delegate { sync(); };
            sync();
            var g = new Grid();
            g.Children.Add(box);
            g.Children.Add(ph);
            hint = ph;
            return g;
        }

        public static Grid WithPlaceholder(TextBox box, string text)
        {
            TextBlock unused;
            return WithPlaceholder(box, text, out unused);
        }

        /// <summary>Lets the mouse wheel scroll the page when a text box has nothing left to scroll.</summary>
        public static void PassWheel(TextBox tb, Func<ScrollViewer> outer)
        {
            tb.PreviewMouseWheel += (s, e) =>
            {
                bool canScroll = tb.ExtentHeight > tb.ViewportHeight + 1;
                bool atTop = tb.VerticalOffset <= 0, atBottom = tb.VerticalOffset + tb.ViewportHeight >= tb.ExtentHeight - 1;
                if (canScroll && !(e.Delta > 0 && atTop) && !(e.Delta < 0 && atBottom)) return;
                e.Handled = true;
                var sv = outer();
                if (sv != null) sv.ScrollToVerticalOffset(sv.VerticalOffset - e.Delta / 2.0);
            };
        }

        public static StackPanel Swatches(string current, Action<string> pick)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var name in ColorNames)
            {
                var n = name;
                var c = NoteColor(n);
                var fill = new RadialGradientBrush { GradientOrigin = new Point(0.3, 0.28), Center = new Point(0.4, 0.4), RadiusX = 0.75, RadiusY = 0.75 };
                fill.GradientStops.Add(new GradientStop(Lighten(c, 0.55), 0));
                fill.GradientStops.Add(new GradientStop(c, 0.65));
                var dot = new Ellipse { Width = 20, Height = 20, Fill = fill, Stroke = Rgba(90, 255, 255, 255), StrokeThickness = 1 };
                var ring = new Ellipse { Width = 28, Height = 28, Stroke = n == current ? (Brush)Solid(c) : Brushes.Transparent, StrokeThickness = 2 };
                var scale = new ScaleTransform(1, 1);
                var g = new Grid
                {
                    Width = 30, Height = 30, Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 3, 0),
                    ToolTip = char.ToUpper(n[0]) + n.Substring(1), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = scale
                };
                g.Children.Add(ring);
                g.Children.Add(dot);
                g.MouseEnter += delegate { scale.ScaleX = scale.ScaleY = 1.12; };
                g.MouseLeave += delegate { scale.ScaleX = scale.ScaleY = 1; };
                g.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                g.MouseLeftButtonUp += (s, e) => { e.Handled = true; pick(n); };
                row.Children.Add(g);
            }
            return row;
        }

        public static Grid DashedBox(string title, string text)
        {
            var g = new Grid();
            g.Children.Add(new Rectangle
            {
                RadiusX = 16, RadiusY = 16, Stroke = Rgba(70, 255, 255, 255), StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 5, 4 }
            });
            var st = new StackPanel { Margin = new Thickness(20, title != null ? 40 : 18, 20, title != null ? 40 : 18), HorizontalAlignment = HorizontalAlignment.Center };
            if (title != null)
            {
                var ic = Glyph(G.Sparkle, 26, AccentText);
                ic.Effect = Glow(Lilac, 16, 0.8);
                ic.Margin = new Thickness(0, 0, 0, 10);
                st.Children.Add(ic);
                st.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = White, HorizontalAlignment = HorizontalAlignment.Center });
            }
            st.Children.Add(new TextBlock
            {
                Text = text, FontSize = 13, Foreground = title != null ? (Brush)Dim : Faint, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center, Margin = new Thickness(0, title != null ? 4 : 0, 0, 0)
            });
            g.Children.Add(st);
            return g;
        }

        public static Border Kbd(string key)
        {
            return new Border
            {
                Child = new TextBlock { Text = key, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Dim },
                Background = Rgba(18, 255, 255, 255), BorderBrush = Stroke, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(0, 0, 4, 0)
            };
        }

        public static void FadeIn(UIElement e, double ms)
        {
            var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            e.BeginAnimation(UIElement.OpacityProperty, a);
        }

        public static void Pop(FrameworkElement e)
        {
            var st = new ScaleTransform(0.6, 0.6);
            e.RenderTransformOrigin = new Point(0.5, 0.5);
            e.RenderTransform = st;
            var a = new DoubleAnimation(0.6, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = new BackEase { Amplitude = 0.6, EasingMode = EasingMode.EaseOut } };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        // ------------------------------------------------------------ app-wide styles
        public static void LoadStyles(Application app)
        {
            const string xaml =
@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='8'/>
    <Setter Property='MinWidth' Value='8'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Track x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border CornerRadius='3' Background='#3CFFFFFF' Margin='1,2'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='ToolTip'>
    <Setter Property='Background' Value='#F21C1B30'/>
    <Setter Property='Foreground' Value='#FFF4F5FB'/>
    <Setter Property='BorderBrush' Value='#40FFFFFF'/>
    <Setter Property='Padding' Value='8,4'/>
    <Setter Property='FontSize' Value='12'/>
  </Style>
  <Style TargetType='TextBox'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  </Style>
</ResourceDictionary>";
            app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(xaml));
        }
    }
}
