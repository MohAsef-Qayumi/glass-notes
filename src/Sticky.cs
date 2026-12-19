// A floating sticky note on the desktop, tinted with the note's colour.

using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace GlassNotes
{
    class StickyWindow : GlassWindow
    {
        public readonly Note Note;
        TextBox title, body;
        TextBlock meta, delLabel;
        Border paletteRow, pinBtn, delBtn, stripe;
        FrameworkElement toolbar;
        bool suppress, armed;
        readonly DispatcherTimer boundsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        readonly DispatcherTimer armTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        readonly DispatcherTimer metaTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };

        public StickyWindow(Note n) : base(Size(n, true), Size(n, false), 800)
        {
            Note = n;
            Title = n.title.Length > 0 ? n.title : "Note";
            ShowInTaskbar = false;
            Topmost = n.onTop;
            Icon = Ui.Logo;
            Place();
            Card.Child = BuildUi();
            EnableResize(230, 200);
            ApplyNote(true);

            LocationChanged += delegate { boundsTimer.Stop(); boundsTimer.Start(); };
            SizeChanged += delegate { boundsTimer.Stop(); boundsTimer.Start(); };
            boundsTimer.Tick += delegate { boundsTimer.Stop(); SaveBounds(); };
            armTimer.Tick += delegate { Disarm(); };
            metaTimer.Tick += delegate { UpdateMeta(); };
            metaTimer.Start();
            MouseEnter += delegate { toolbar.Opacity = 1; };
            MouseLeave += delegate { toolbar.Opacity = 0.45; };
            PreviewKeyDown += (s, e) =>
            {
                bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
                if (ctrl && e.Key == Key.N) { e.Handled = true; Program.NewSticky(); }
                else if (e.Key == Key.Escape && paletteRow.Visibility == Visibility.Visible) { e.Handled = true; paletteRow.Visibility = Visibility.Collapsed; }
            };
            Store.Changed += OnStoreChanged;
            Closed += delegate
            {
                Store.Changed -= OnStoreChanged;
                metaTimer.Stop();
                Program.Stickies.Remove(n.id);
                if (Store.Find(n.id) == null) return; // deleted
                SaveBounds();
                // when the app quits, `open` stays true so the sticky comes back next time
                if (!Program.Quitting) { n.open = false; Store.Notify(this, "notes"); }
                Native.TrimMemory();
            };
        }

        static double Size(Note n, bool width)
        {
            var b = n.bounds;
            if (width) return b != null && b.width >= 230 && b.width < 2000 ? b.width : 300;
            return b != null && b.height >= 200 && b.height < 2000 ? b.height : 330;
        }

        void Place()
        {
            var b = Note.bounds;
            double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
            double vr = vl + SystemParameters.VirtualScreenWidth, vb = vt + SystemParameters.VirtualScreenHeight;
            if (b != null && b.x < vr - 60 && b.x + b.width > vl + 60 && b.y >= vt - 10 && b.y < vb - 60)
            {
                Left = b.x - Shadow;
                Top = b.y - Shadow;
                return;
            }
            var wa = SystemParameters.WorkArea;
            int k = Program.Stickies.Count % 8;
            Left = wa.Right - Width - 16 - k * 30;
            Top = wa.Top + 20 + k * 30;
        }

        void SaveBounds()
        {
            if (WindowState != WindowState.Normal) return;
            Note.bounds = new Bounds { x = Left + Shadow, y = Top + Shadow, width = CardWidth, height = CardHeight };
            Store.Save();
        }

        // ------------------------------------------------------------ layout
        UIElement BuildUi()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });

            stripe = new Border { Height = 3, CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(26, 0, 26, 0) };
            root.Children.Add(stripe);

            // toolbar
            var bar = new DockPanel { Margin = new Thickness(7, 6, 7, 0), LastChildFill = false, Opacity = 0.45 };
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(Ui.IconButton(G.Add, "New sticky (Ctrl+N)", Program.NewSticky, 30, 12));
            left.Children.Add(Ui.IconButton(G.Color, "Color", () =>
            {
                paletteRow.Visibility = paletteRow.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                if (paletteRow.Visibility == Visibility.Visible) Ui.FadeIn(paletteRow, 180);
            }, 30, 12));
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            pinBtn = Ui.IconButton(G.Pin, "Keep on top of other windows", TogglePin, 30, 12);
            right.Children.Add(pinBtn);
            right.Children.Add(Ui.IconButton(G.Apps, "Open Glass Notes", () => Program.Hub.ShowHub(), 30, 12));
            right.Children.Add(Ui.IconButton(G.Close, "Close (the note is kept)", Close, 30, 10, true));
            DockPanel.SetDock(left, Dock.Left);
            DockPanel.SetDock(right, Dock.Right);
            bar.Children.Add(left);
            bar.Children.Add(right);
            toolbar = bar;
            root.Children.Add(bar);

            paletteRow = new Border { Padding = new Thickness(14, 0, 14, 8), Visibility = Visibility.Collapsed };
            Grid.SetRow(paletteRow, 1);
            root.Children.Add(paletteRow);

            title = Ui.PlainBox(17);
            title.FontWeight = FontWeights.SemiBold;
            title.FontFamily = Ui.DisplayFont;
            var titleHost = Ui.WithPlaceholder(title, "Title");
            titleHost.Margin = new Thickness(16, 0, 16, 4);
            Grid.SetRow(titleHost, 2);
            root.Children.Add(titleHost);

            body = Ui.PlainBox(14);
            body.AcceptsReturn = true;
            body.TextWrapping = TextWrapping.Wrap;
            body.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            body.Foreground = Ui.Rgba(235, 255, 255, 255);
            var bodyHost = Ui.WithPlaceholder(body, "Take a note…");
            bodyHost.Margin = new Thickness(16, 2, 10, 0);
            Grid.SetRow(bodyHost, 3);
            root.Children.Add(bodyHost);

            title.TextChanged += delegate
            {
                if (suppress) return;
                Note.title = title.Text;
                Title = Note.title.Length > 0 ? Note.title : "Note";
                Edited();
            };
            body.TextChanged += delegate { if (suppress) return; Note.body = body.Text; Edited(); };
            title.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; body.Focus(); } };

            // footer
            var foot = new DockPanel { Margin = new Thickness(16, 0, 26, 6) };
            delLabel = new TextBlock { Text = "Delete?", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 0, 0, 1), Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
            var delRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            delRow.Children.Add(Ui.Glyph(G.Delete, 12, Ui.Dim));
            delRow.Children.Add(delLabel);
            delBtn = new Border
            {
                Child = delRow, Height = 26, MinWidth = 28, Padding = new Thickness(7, 0, 7, 0), CornerRadius = new CornerRadius(8),
                Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = "Delete note", VerticalAlignment = VerticalAlignment.Center
            };
            delBtn.MouseEnter += delegate { if (!armed) delBtn.Background = Ui.Hover; };
            delBtn.MouseLeave += delegate { if (!armed) delBtn.Background = Brushes.Transparent; };
            delBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            delBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; DeleteClicked(); };
            DockPanel.SetDock(delBtn, Dock.Right);
            meta = new TextBlock { FontSize = 11, Foreground = Ui.Rgba(140, 255, 255, 255), VerticalAlignment = VerticalAlignment.Center };
            foot.Children.Add(delBtn);
            foot.Children.Add(meta);
            Grid.SetRow(foot, 4);
            root.Children.Add(foot);
            return root;
        }

        // ------------------------------------------------------------ behaviour
        void Edited()
        {
            Note.updatedAt = Store.Now();
            UpdateMeta();
            Store.Notify(this, "note:" + Note.id);
        }

        void UpdateMeta()
        {
            int words = Regex.Matches(Note.body ?? "", @"\S+").Count;
            meta.Text = words + (words == 1 ? " word" : " words") + "  ·  " + Store.Ago(Note.updatedAt);
        }

        void TogglePin()
        {
            Note.onTop = !Note.onTop;
            Store.Notify(this, "notes");
            ApplyNote(false);
        }

        void PickColor(string name)
        {
            Note.color = name;
            Store.Notify(this, "notes");
            ApplyNote(false);
            paletteRow.Visibility = Visibility.Collapsed;
        }

        void DeleteClicked()
        {
            if (armed) { Store.DeleteNote(Note); Close(); return; }
            armed = true;
            delBtn.Background = Ui.Danger;
            ((TextBlock)((StackPanel)delBtn.Child).Children[0]).Foreground = Ui.White;
            delLabel.Visibility = Visibility.Visible;
            armTimer.Start();
        }

        void Disarm()
        {
            armTimer.Stop();
            armed = false;
            delBtn.Background = Brushes.Transparent;
            ((TextBlock)((StackPanel)delBtn.Child).Children[0]).Foreground = Ui.Dim;
            delLabel.Visibility = Visibility.Collapsed;
        }

        void ApplyNote(bool force)
        {
            var c = Ui.NoteColor(Note.color);
            Tint.Children.Clear();
            AddAcrylicTint(140);
            // the note's colour washes in from the top, like a tinted Windows surface
            var tint = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.3, 1) };
            tint.GradientStops.Add(new GradientStop(Ui.C(62, c), 0));
            tint.GradientStops.Add(new GradientStop(Ui.C(24, c), 0.55));
            tint.GradientStops.Add(new GradientStop(Ui.C(12, c), 1));
            AddTint(tint);
            stripe.Background = Ui.Solid(c);
            stripe.Effect = Ui.Glow(c, 12, 0.9);

            suppress = true;
            if (force || !title.IsKeyboardFocused) { if (title.Text != Note.title) title.Text = Note.title; }
            if (force || !body.IsKeyboardFocused) { if (body.Text != Note.body) body.Text = Note.body; }
            suppress = false;
            Title = Note.title.Length > 0 ? Note.title : "Note";

            Topmost = Note.onTop;
            Ui.SetButton(pinBtn, Note.onTop ? (Brush)Ui.White : null, Note.onTop ? G.Pinned : G.Pin);
            pinBtn.ToolTip = Note.onTop ? "Stop keeping on top" : "Keep on top of other windows";
            paletteRow.Child = Ui.Swatches(Note.color, PickColor);
            UpdateMeta();
        }

        void OnStoreChanged(object source, string what)
        {
            if (source == this) return;
            if (Store.Find(Note.id) == null) { Close(); return; }
            if (what == "notes" || what == "note:" + Note.id) ApplyNote(false);
        }

        public void FocusText()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (Note.title.Length == 0 && Note.body.Length == 0) title.Focus();
                else { body.Focus(); body.CaretIndex = body.Text.Length; }
            }), DispatcherPriority.Loaded);
        }
    }
}
