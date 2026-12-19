// The main window: today's progress, notes board, goals, tray icon and global shortcuts.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace GlassNotes
{
    class CardView
    {
        public Note Note;
        public Border Root;
        public TextBox Title, Body;
        public TextBlock Meta;
    }

    class NavButton
    {
        public readonly Border Root;
        public readonly TextBlock Count;
        readonly Border bar;
        readonly TextBlock icon, label;
        bool active;

        public NavButton(string glyph, string text, Action click)
        {
            icon = Ui.Glyph(glyph, 15, Ui.Dim);
            icon.Margin = new Thickness(14, 0, 12, 0);
            label = new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeights.Medium, Foreground = Ui.Dim, VerticalAlignment = VerticalAlignment.Center };
            Count = new TextBlock { FontSize = 11, Foreground = Ui.Dim, VerticalAlignment = VerticalAlignment.Center };
            var pill = new Border
            {
                Child = Count, CornerRadius = new CornerRadius(9), Background = Ui.Rgba(24, 255, 255, 255),
                Padding = new Thickness(8, 1, 8, 2), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0)
            };
            var dp = new DockPanel();
            DockPanel.SetDock(icon, Dock.Left);
            DockPanel.SetDock(pill, Dock.Right);
            dp.Children.Add(icon);
            dp.Children.Add(pill);
            dp.Children.Add(label);
            bar = new Border
            {
                Width = 3, CornerRadius = new CornerRadius(2), Background = Ui.Grad, Margin = new Thickness(-1, 12, 0, 12),
                HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Hidden
            };
            var g = new Grid();
            g.Children.Add(dp);
            g.Children.Add(bar);
            Root = new Border
            {
                Child = g, Height = 42, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 4, 0, 0), Cursor = Cursors.Hand,
                Background = Brushes.Transparent, BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent
            };
            Root.MouseEnter += delegate { if (!active) Root.Background = Ui.Rgba(12, 255, 255, 255); };
            Root.MouseLeave += delegate { if (!active) Root.Background = Brushes.Transparent; };
            Root.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            Root.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
        }

        public bool Active
        {
            set
            {
                active = value;
                bar.Visibility = value ? Visibility.Visible : Visibility.Hidden;
                Root.Background = value ? (Brush)Ui.Rgba(28, 255, 255, 255) : Brushes.Transparent;
                Root.BorderBrush = value ? (Brush)Ui.Stroke : Brushes.Transparent;
                icon.Foreground = label.Foreground = value ? Ui.White : Ui.Dim;
            }
        }
    }

    class HubWindow : GlassWindow
    {
        const int HotkeySticky = 1, HotkeyHub = 2;
        IntPtr hwnd;
        WF.NotifyIcon tray;

        string view = "notes", query = "", goalKind = "daily", bounceId;
        bool suppress;
        TextBox search, goalInput;
        TextBlock searchHint;
        WrapPanel grid;
        ContentControl notesEmpty;
        ScrollViewer notesScroll;
        StackPanel habitsList, onceList;
        Grid notesView, goalsView;
        TextBlock greet, dateText, todaySub, ringLabel;
        Path ringArc;
        Ellipse ringFull;
        Border todayCard, segDaily, segOnce, toast;
        TextBlock toastText;
        Action toastUndo;
        NavButton navNotes, navGoals;
        Popup palette;
        readonly DispatcherTimer toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        readonly Dictionary<string, CardView> cards = new Dictionary<string, CardView>();
        readonly HashSet<string> seen = new HashSet<string>();
        string lastDay = Store.DayKey(DateTime.Today);

        public HubWindow() : base(1040, 680, 500)
        {
            Title = "Glass Notes";
            ShowInTaskbar = true;
            Icon = Ui.Logo;

            // neutral Windows-11 acrylic, with just a breath of colour in the corner behind the logo
            AddAcrylicTint(150);
            AddTint(Glow(Ui.Lilac, 22, 0, 0, 0.45, 0.6));

            Card.Child = BuildUi();
            EnableResize(800, 540);

            var wa = SystemParameters.WorkArea;
            Left = wa.Left + (wa.Width - Width) / 2;
            Top = wa.Top + (wa.Height - Height) / 2;

            Store.Changed += OnStoreChanged;
            PreviewKeyDown += OnKey;
            toastTimer.Tick += delegate { toastTimer.Stop(); toast.Visibility = Visibility.Collapsed; };
            var minute = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            minute.Tick += delegate
            {
                RenderToday();
                var d = Store.DayKey(DateTime.Today);
                if (d != lastDay) { lastDay = d; RenderGoals(); }
                foreach (var cv in cards.Values) cv.Meta.Text = Store.Ago(cv.Note.updatedAt);
            };
            minute.Start();

            foreach (var n in Store.Data.notes) seen.Add(n.id); // no pop-in animation on first paint
            RenderNotes();
            RenderGoals();
            RenderToday();
            SwitchView("notes");
        }

        static RadialGradientBrush Glow(Color c, byte a, double x, double y, double rx, double ry)
        {
            var b = new RadialGradientBrush { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = rx, RadiusY = ry };
            b.GradientStops.Add(new GradientStop(Ui.C(a, c), 0));
            b.GradientStops.Add(new GradientStop(Ui.C(0, c), 1));
            b.Freeze();
            return b;
        }

        // ------------------------------------------------------------ layout
        UIElement BuildUi()
        {
            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(58) });
            root.RowDefinitions.Add(new RowDefinition());

            // brand
            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(22, 2, 0, 0) };
            brand.Children.Add(new Image { Source = Ui.Logo, Width = 24, Height = 24, Margin = new Thickness(0, 0, 10, 0), Effect = Ui.Glow(Ui.Lilac, 14, 0.6) });
            brand.Children.Add(new TextBlock { Text = "Glass Notes", FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            root.Children.Add(brand);

            // search
            search = Ui.PlainBox(13);
            search.VerticalAlignment = VerticalAlignment.Center;
            var sdp = new DockPanel();
            var sg = Ui.Glyph(G.Search, 12.5, Ui.Faint);
            sg.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(sg, Dock.Left);
            sdp.Children.Add(sg);
            sdp.Children.Add(Ui.WithPlaceholder(search, "Search notes…", out searchHint));
            var searchBox = new Border
            {
                Child = sdp, Width = 420, Height = 36, CornerRadius = new CornerRadius(11), Background = Ui.Panel,
                BorderBrush = Ui.Stroke, BorderThickness = new Thickness(1), Padding = new Thickness(12, 0, 12, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 4, 0, 0), Cursor = Cursors.IBeam
            };
            searchBox.MouseLeftButtonDown += (s, e) => { search.Focus(); e.Handled = true; };
            search.GotKeyboardFocus += delegate { searchBox.BorderBrush = Ui.Rgba(160, 192, 132, 252); searchBox.Background = Ui.Rgba(30, 255, 255, 255); };
            search.LostKeyboardFocus += delegate { searchBox.BorderBrush = Ui.Stroke; searchBox.Background = Ui.Panel; };
            search.TextChanged += delegate
            {
                query = search.Text.Trim().ToLowerInvariant();
                RenderNotes();
                RenderGoals();
            };
            Grid.SetColumn(searchBox, 1);
            root.Children.Add(searchBox);

            // window buttons
            var wc = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 12, 0) };
            wc.Children.Add(Ui.IconButton(G.Minimize, "Minimize", () => WindowState = WindowState.Minimized, 34, 10));
            wc.Children.Add(Ui.IconButton(G.Close, "Close to tray (keeps running)", HideHub, 34, 10, true));
            Grid.SetColumn(wc, 1);
            root.Children.Add(wc);

            // sidebar
            var side = new DockPanel { Margin = new Thickness(18, 6, 12, 20), LastChildFill = false };
            todayCard = BuildToday();
            DockPanel.SetDock(todayCard, Dock.Top);
            side.Children.Add(todayCard);
            navNotes = new NavButton(G.Note, "Notes", () => SwitchView("notes"));
            navNotes.Root.Margin = new Thickness(0, 18, 0, 0);
            navGoals = new NavButton(G.Goals, "Goals", () => SwitchView("goals"));
            DockPanel.SetDock(navNotes.Root, Dock.Top);
            DockPanel.SetDock(navGoals.Root, Dock.Top);
            side.Children.Add(navNotes.Root);
            side.Children.Add(navGoals.Root);
            var hints = new StackPanel();
            hints.Children.Add(Hint(new[] { "Ctrl", "Alt", "N" }, "New sticky, anywhere"));
            hints.Children.Add(Hint(new[] { "Ctrl", "Alt", "G" }, "Open this window"));
            DockPanel.SetDock(hints, Dock.Bottom);
            side.Children.Add(hints);
            Grid.SetRow(side, 1);
            root.Children.Add(side);

            // content
            var content = new Grid { Margin = new Thickness(14, 2, 10, 14), Background = Brushes.Transparent };
            content.MouseLeftButtonDown += (s, e) => { e.Handled = true; }; // drag the window by the title bar / sidebar only
            notesView = BuildNotesView();
            goalsView = BuildGoalsView();
            content.Children.Add(notesView);
            content.Children.Add(goalsView);
            content.Children.Add(BuildToast());
            Grid.SetRow(content, 1);
            Grid.SetColumn(content, 1);
            root.Children.Add(content);
            return root;
        }

        static UIElement Hint(string[] keys, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 8, 0, 0) };
            foreach (var k in keys) sp.Children.Add(Ui.Kbd(k));
            sp.Children.Add(new TextBlock { Text = text, FontSize = 11.5, Foreground = Ui.Faint, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }

        Border BuildToday()
        {
            var ringBrush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(62, 62), MappingMode = BrushMappingMode.Absolute };
            ringBrush.GradientStops.Add(new GradientStop(Color.FromRgb(216, 160, 255), 0));
            ringBrush.GradientStops.Add(new GradientStop(Ui.Cyan, 1));
            var ring = new Grid { Width = 62, Height = 62, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            ring.Children.Add(new Ellipse { Stroke = Ui.Rgba(28, 255, 255, 255), StrokeThickness = 6, Margin = new Thickness(3) });
            ringFull = new Ellipse { Stroke = ringBrush, StrokeThickness = 6, Margin = new Thickness(3), Visibility = Visibility.Collapsed };
            ringArc = new Path { Stroke = ringBrush, StrokeThickness = 6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            ringLabel = new TextBlock { FontSize = 13, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            ring.Children.Add(ringFull);
            ring.Children.Add(ringArc);
            ring.Children.Add(ringLabel);

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            greet = new TextBlock { FontSize = 12, Foreground = Ui.Dim };
            dateText = new TextBlock { FontSize = 16, FontWeight = FontWeights.SemiBold, FontFamily = Ui.DisplayFont, TextWrapping = TextWrapping.Wrap };
            todaySub = new TextBlock { FontSize = 11.5, Foreground = Ui.Faint, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap };
            text.Children.Add(greet);
            text.Children.Add(dateText);
            text.Children.Add(todaySub);

            var dp = new DockPanel();
            DockPanel.SetDock(ring, Dock.Left);
            dp.Children.Add(ring);
            dp.Children.Add(text);
            return new Border
            {
                Child = dp, CornerRadius = new CornerRadius(16), Background = Ui.Panel, BorderBrush = Ui.Stroke,
                BorderThickness = new Thickness(1), Padding = new Thickness(14)
            };
        }

        static UIElement Header(string title, string lead)
        {
            var sp = new StackPanel { Margin = new Thickness(2, 6, 0, 20) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 30, FontWeight = FontWeights.Bold, FontFamily = Ui.DisplayFont });
            sp.Children.Add(new TextBlock { Text = lead, FontSize = 13, Foreground = Ui.Dim, Margin = new Thickness(1, 4, 0, 0) });
            return sp;
        }

        Grid BuildNotesView()
        {
            var v = new Grid();
            v.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            v.RowDefinitions.Add(new RowDefinition());
            v.Children.Add(Header("Notes", "Thoughts, lists and reminders. Pop any of them onto your desktop."));
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 18, 22) };
            actions.Children.Add(Ui.Pill(G.Popout, "New sticky", "A new sticky on your desktop (Ctrl+Alt+N)", Program.NewSticky, false));
            var nn = Ui.Pill(G.Add, "New note", "New note (Ctrl+N)", NewNote, true);
            nn.Margin = new Thickness(10, 0, 0, 0);
            actions.Children.Add(nn);
            v.Children.Add(actions);

            grid = new WrapPanel();
            notesEmpty = new ContentControl { Margin = new Thickness(0, 0, 14, 0) };
            var stack = new StackPanel();
            stack.Children.Add(grid);
            stack.Children.Add(notesEmpty);
            notesScroll = new ScrollViewer
            {
                Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 4, 4, 0)
            };
            Grid.SetRow(notesScroll, 1);
            v.Children.Add(notesScroll);
            return v;
        }

        Grid BuildGoalsView()
        {
            var v = new Grid { Visibility = Visibility.Collapsed };
            v.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            v.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            v.RowDefinitions.Add(new RowDefinition());
            v.Children.Add(Header("Goals", "Build daily habits and tick off the bigger things."));

            goalInput = Ui.PlainBox(14);
            goalInput.VerticalAlignment = VerticalAlignment.Center;
            goalInput.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; AddGoal(); } };
            segDaily = SegButton("Daily habit", "daily");
            segOnce = SegButton("One-time goal", "once");
            var segRow = new StackPanel { Orientation = Orientation.Horizontal };
            segRow.Children.Add(segDaily);
            segRow.Children.Add(segOnce);
            var seg = new Border
            {
                Child = segRow, CornerRadius = new CornerRadius(10), Background = Ui.Rgba(60, 0, 0, 0), BorderBrush = Ui.Stroke,
                BorderThickness = new Thickness(1), Padding = new Thickness(3), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0)
            };
            var add = Ui.Pill(null, "Add", "Add (Enter)", AddGoal, true);
            var plus = Ui.Glyph(G.Add, 13, Ui.Faint);
            plus.Margin = new Thickness(0, 0, 12, 0);
            var bar = new DockPanel();
            DockPanel.SetDock(plus, Dock.Left);
            DockPanel.SetDock(add, Dock.Right);
            DockPanel.SetDock(seg, Dock.Right);
            bar.Children.Add(plus);
            bar.Children.Add(add);
            bar.Children.Add(seg);
            bar.Children.Add(Ui.WithPlaceholder(goalInput, "Add a habit or goal…"));
            var barBox = new Border
            {
                Child = bar, CornerRadius = new CornerRadius(14), Background = Ui.Panel, BorderBrush = Ui.Stroke, BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 6, 6, 6), Margin = new Thickness(0, 0, 16, 24), Cursor = Cursors.IBeam
            };
            barBox.MouseLeftButtonDown += (s, e) => { goalInput.Focus(); e.Handled = true; };
            goalInput.GotKeyboardFocus += delegate { barBox.BorderBrush = Ui.Rgba(140, 192, 132, 252); };
            goalInput.LostKeyboardFocus += delegate { barBox.BorderBrush = Ui.Stroke; };
            Grid.SetRow(barBox, 1);
            v.Children.Add(barBox);
            SetGoalKind("daily");

            var cols = new Grid { Margin = new Thickness(0, 0, 12, 0) };
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            habitsList = new StackPanel();
            onceList = new StackPanel();
            var left = new StackPanel { Margin = new Thickness(0, 0, 22, 0) };
            left.Children.Add(SectionHeader("DAILY HABITS", "last 7 days  ·  double-click to rename"));
            left.Children.Add(habitsList);
            var right = new StackPanel();
            right.Children.Add(SectionHeader("GOALS", null));
            right.Children.Add(onceList);
            Grid.SetColumn(right, 1);
            cols.Children.Add(left);
            cols.Children.Add(right);
            var sv = new ScrollViewer { Content = cols, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Grid.SetRow(sv, 2);
            v.Children.Add(sv);
            return v;
        }

        static UIElement SectionHeader(string title, string hint)
        {
            var dp = new DockPanel { Margin = new Thickness(4, 0, 4, 12) };
            if (hint != null)
            {
                var h = new TextBlock { Text = hint, FontSize = 11.5, Foreground = Ui.Faint, VerticalAlignment = VerticalAlignment.Bottom };
                DockPanel.SetDock(h, Dock.Right);
                dp.Children.Add(h);
            }
            dp.Children.Add(new TextBlock { Text = title, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Ui.Dim });
            return dp;
        }

        Border SegButton(string label, string kind)
        {
            var b = new Border
            {
                Child = new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.Medium },
                CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 5, 12, 6), Cursor = Cursors.Hand
            };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; SetGoalKind(kind); goalInput.Focus(); };
            return b;
        }

        void SetGoalKind(string kind)
        {
            goalKind = kind;
            foreach (var b in new[] { segDaily, segOnce })
            {
                bool on = (b == segDaily) == (kind == "daily");
                b.Background = on ? (Brush)Ui.Rgba(40, 255, 255, 255) : Brushes.Transparent;
                ((TextBlock)b.Child).Foreground = on ? Ui.White : Ui.Dim;
            }
        }

        Border BuildToast()
        {
            toastText = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            var undo = new Border
            {
                Child = new TextBlock { Text = "Undo", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Ui.AccentText },
                Padding = new Thickness(12, 5, 12, 6), CornerRadius = new CornerRadius(9), Cursor = Cursors.Hand, Background = Brushes.Transparent
            };
            undo.MouseEnter += delegate { undo.Background = Ui.Hover; };
            undo.MouseLeave += delegate { undo.Background = Brushes.Transparent; };
            undo.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                toast.Visibility = Visibility.Collapsed;
                if (toastUndo != null) { var u = toastUndo; toastUndo = null; u(); }
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(toastText);
            sp.Children.Add(undo);
            toast = new Border
            {
                Child = sp, CornerRadius = new CornerRadius(14), Background = Ui.Rgba(235, 30, 28, 52), BorderBrush = Ui.StrokeHi,
                BorderThickness = new Thickness(1), Padding = new Thickness(18, 6, 6, 6), HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Direction = 270, Opacity = 0.5 }
            };
            return toast;
        }

        void ShowToast(string message, Action undo)
        {
            toastText.Text = message;
            toastUndo = undo;
            toast.Visibility = Visibility.Visible;
            Ui.FadeIn(toast, 200);
            toastTimer.Stop();
            toastTimer.Start();
        }

        // ------------------------------------------------------------ view switching
        public void SwitchView(string v)
        {
            view = v;
            notesView.Visibility = v == "notes" ? Visibility.Visible : Visibility.Collapsed;
            goalsView.Visibility = v == "goals" ? Visibility.Visible : Visibility.Collapsed;
            navNotes.Active = v == "notes";
            navGoals.Active = v == "goals";
            searchHint.Text = v == "notes" ? "Search notes…" : "Search goals…";
            Ui.FadeIn(v == "notes" ? notesView : goalsView, 220);
        }

        bool Matches(params string[] texts)
        {
            return query.Length == 0 || texts.Any(t => (t ?? "").ToLowerInvariant().Contains(query));
        }

        // ------------------------------------------------------------ today
        void RenderToday()
        {
            int hour = DateTime.Now.Hour;
            greet.Text = hour < 5 ? "Up late" : hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";
            dateText.Text = DateTime.Now.ToString("dddd, MMMM d");

            var today = Store.DayKey(DateTime.Today);
            var habits = Store.Data.goals.Where(g => g.kind == "daily").ToList();
            int done = habits.Count(g => Store.IsDone(g, today));
            double pct = habits.Count > 0 ? (double)done / habits.Count : 0;
            ringLabel.Text = Math.Round(pct * 100) + "%";
            SetRing(pct);
            todaySub.Text = habits.Count == 0 ? "Add a daily habit" : pct >= 1 ? "All habits done, nice!" : done + " of " + habits.Count + " habits done";
            bool complete = habits.Count > 0 && pct >= 1;
            todayCard.BorderBrush = complete ? (Brush)Ui.Rgba(120, 34, 211, 238) : Ui.Stroke;
            todayCard.Effect = complete ? Ui.Glow(Ui.Cyan, 26, 0.45) : null;

            navNotes.Count.Text = Store.Data.notes.Count.ToString();
            navGoals.Count.Text = Store.Data.goals.Count(g => g.kind == "daily" ? !Store.IsDone(g, today) : !g.done).ToString();
        }

        void SetRing(double pct)
        {
            bool full = pct >= 0.999, partial = pct > 0 && !full;
            ringFull.Visibility = full ? Visibility.Visible : Visibility.Collapsed;
            ringArc.Visibility = partial ? Visibility.Visible : Visibility.Collapsed;
            if (!partial) return;
            double a = pct * 2 * Math.PI, r = 25, cx = 31, cy = 31;
            var fig = new PathFigure { StartPoint = new Point(cx, cy - r), IsClosed = false };
            fig.Segments.Add(new ArcSegment(new Point(cx + r * Math.Sin(a), cy - r * Math.Cos(a)), new Size(r, r), 0, pct > 0.5, SweepDirection.Clockwise, true));
            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            ringArc.Data = geo;
        }

        // ------------------------------------------------------------ notes
        void RenderNotes()
        {
            // keep the caret where it is if the board is rebuilt while typing
            string focusId = null;
            bool focusTitle = false;
            int caret = 0;
            foreach (var cv in cards.Values)
            {
                if (cv.Title.IsKeyboardFocused) { focusId = cv.Note.id; focusTitle = true; caret = cv.Title.CaretIndex; }
                if (cv.Body.IsKeyboardFocused) { focusId = cv.Note.id; caret = cv.Body.CaretIndex; }
            }

            grid.Children.Clear();
            cards.Clear();
            var list = Store.Data.notes.Where(n => Matches(n.title, n.body))
                .OrderByDescending(n => n.starred).ThenByDescending(n => n.createdAt).ToList();
            foreach (var n in list)
            {
                var cv = BuildCard(n);
                cards[n.id] = cv;
                grid.Children.Add(cv.Root);
                if (!seen.Contains(n.id)) { seen.Add(n.id); Ui.FadeIn(cv.Root, 300); Ui.Pop(cv.Root); }
            }
            notesEmpty.Content = list.Count > 0 ? null : Ui.DashedBox(
                query.Length > 0 ? "Nothing matches your search" : "A clean slate",
                query.Length > 0 ? "Try a different word." : "Create a note with Ctrl+N, or a desktop sticky with Ctrl+Alt+N.");

            CardView keep;
            if (focusId != null && cards.TryGetValue(focusId, out keep))
            {
                var box = focusTitle ? keep.Title : keep.Body;
                box.Focus();
                box.CaretIndex = Math.Min(caret, box.Text.Length);
            }
        }

        CardView BuildCard(Note n)
        {
            var c = Ui.NoteColor(n.color);
            var cv = new CardView { Note = n };

            var title = Ui.PlainBox(15);
            title.FontWeight = FontWeights.SemiBold;
            title.FontFamily = Ui.DisplayFont;
            title.Text = n.title;
            var body = Ui.PlainBox(13.5);
            body.AcceptsReturn = true;
            body.TextWrapping = TextWrapping.Wrap;
            body.MinHeight = 46;
            body.MaxHeight = 240;
            body.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            body.Foreground = Ui.Rgba(228, 255, 255, 255);
            body.Text = n.body;
            Ui.PassWheel(body, () => notesScroll);

            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            if (n.starred)
            {
                var star = Ui.Glyph(G.StarFill, 12, Ui.Amber);
                star.Margin = new Thickness(0, 1, 7, 0);
                star.Effect = Ui.Glow(Color.FromRgb(251, 191, 36), 10, 0.7);
                DockPanel.SetDock(star, Dock.Left);
                top.Children.Add(star);
            }
            top.Children.Add(Ui.WithPlaceholder(title, "Untitled"));

            var meta = new TextBlock { FontSize = 11, Foreground = Ui.Faint, VerticalAlignment = VerticalAlignment.Center, Text = Store.Ago(n.updatedAt) };
            var footer = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            footer.Children.Add(meta);
            if (n.open)
            {
                var badgeRow = new StackPanel { Orientation = Orientation.Horizontal };
                var pin = Ui.Glyph(G.Pinned, 9.5, Ui.White);
                pin.Margin = new Thickness(0, 1, 5, 0);
                badgeRow.Children.Add(pin);
                badgeRow.Children.Add(new TextBlock { Text = "On desktop", FontSize = 11, Foreground = Ui.Rgba(225, 255, 255, 255) });
                footer.Children.Add(new Border
                {
                    Child = badgeRow, CornerRadius = new CornerRadius(9), Background = Ui.Solid(Ui.C(55, c)),
                    Padding = new Thickness(7, 1, 9, 2), Margin = new Thickness(8, 0, 0, 0)
                });
            }

            var stack = new StackPanel();
            stack.Children.Add(top);
            stack.Children.Add(Ui.WithPlaceholder(body, "Write something…"));
            stack.Children.Add(footer);

            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            var starBtn = Ui.IconButton(n.starred ? G.StarFill : G.Star, n.starred ? "Unstar" : "Star (keeps it first)", () =>
            {
                n.starred = !n.starred;
                Store.Notify(this, "notes");
                RenderNotes();
            }, 26, 12);
            if (n.starred) Ui.SetButton(starBtn, Ui.Amber);
            actions.Children.Add(starBtn);
            Border colorBtn = null;
            colorBtn = Ui.IconButton(G.Color, "Color", () => ShowPalette(colorBtn, n.color, name =>
            {
                n.color = name;
                Store.Notify(this, "notes");
                RenderNotes();
            }), 26, 12);
            actions.Children.Add(colorBtn);
            actions.Children.Add(Ui.IconButton(G.Popout, "Open on desktop", () => Program.OpenSticky(n, true), 26, 12));
            actions.Children.Add(Ui.IconButton(G.Delete, "Delete", () => RemoveNote(n), 26, 12, true));
            var actionsBox = new Border
            {
                Child = actions, CornerRadius = new CornerRadius(10), Background = Ui.Rgba(185, 20, 20, 40), BorderBrush = Ui.Stroke,
                BorderThickness = new Thickness(1), Padding = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -4, -4, 0), Visibility = Visibility.Hidden
            };

            var g = new Grid();
            g.Children.Add(stack);
            g.Children.Add(actionsBox);

            var bg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.6, 1) };
            bg.GradientStops.Add(new GradientStop(Ui.C(70, c), 0));
            bg.GradientStops.Add(new GradientStop(Ui.C(20, c), 0.55));
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(10, 255, 255, 255), 1));
            var lift = new TranslateTransform();
            var edge = Ui.Solid(Ui.C(85, c));
            var edgeHot = Ui.Solid(Ui.C(170, c));
            var root = new Border
            {
                Width = 232, Margin = new Thickness(0, 0, 14, 14), CornerRadius = new CornerRadius(16), Padding = new Thickness(15, 12, 12, 10),
                Background = bg, BorderBrush = edge, BorderThickness = new Thickness(1), Child = g, RenderTransform = lift
            };
            root.MouseEnter += delegate { actionsBox.Visibility = Visibility.Visible; root.BorderBrush = edgeHot; lift.Y = -2; };
            root.MouseLeave += delegate { actionsBox.Visibility = Visibility.Hidden; root.BorderBrush = edge; lift.Y = 0; };

            title.TextChanged += delegate { if (suppress) return; n.title = title.Text; Touch(cv); };
            body.TextChanged += delegate { if (suppress) return; n.body = body.Text; Touch(cv); };
            title.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; body.Focus(); } };

            cv.Root = root;
            cv.Title = title;
            cv.Body = body;
            cv.Meta = meta;
            return cv;
        }

        void Touch(CardView cv)
        {
            cv.Note.updatedAt = Store.Now();
            cv.Meta.Text = "just now";
            Store.Notify(this, "note:" + cv.Note.id);
        }

        void ShowPalette(UIElement anchor, string current, Action<string> pick)
        {
            if (palette == null)
                palette = new Popup
                {
                    AllowsTransparency = true, StaysOpen = false, Placement = PlacementMode.Bottom,
                    PopupAnimation = PopupAnimation.Fade, VerticalOffset = 6, HorizontalOffset = -70
                };
            palette.PlacementTarget = anchor;
            palette.Child = new Border
            {
                Child = Ui.Swatches(current, name => { palette.IsOpen = false; pick(name); }),
                CornerRadius = new CornerRadius(14), Background = Ui.Rgba(240, 30, 30, 52), BorderBrush = Ui.StrokeHi,
                BorderThickness = new Thickness(1), Padding = new Thickness(8, 6, 5, 6), Margin = new Thickness(10),
                Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 5, Direction = 270, Opacity = 0.5 }
            };
            palette.IsOpen = true;
        }

        void NewNote()
        {
            SwitchView("notes");
            if (search.Text.Length > 0) search.Text = "";
            var n = Store.CreateNote(null);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                CardView cv;
                if (cards.TryGetValue(n.id, out cv)) { cv.Title.Focus(); cv.Root.BringIntoView(); }
            }), DispatcherPriority.Loaded);
        }

        void RemoveNote(Note n)
        {
            StickyWindow w;
            if (Program.Stickies.TryGetValue(n.id, out w)) w.Close();
            Store.DeleteNote(n);
            ShowToast("Note deleted", () => Store.CreateNote(n));
        }

        void OnStoreChanged(object source, string what)
        {
            if (source == this) return;
            if (what.StartsWith("note:"))
            {
                CardView cv;
                if (!cards.TryGetValue(what.Substring(5), out cv)) return;
                suppress = true;
                if (!cv.Title.IsKeyboardFocused && cv.Title.Text != cv.Note.title) cv.Title.Text = cv.Note.title;
                if (!cv.Body.IsKeyboardFocused && cv.Body.Text != cv.Note.body) cv.Body.Text = cv.Note.body;
                suppress = false;
                cv.Meta.Text = Store.Ago(cv.Note.updatedAt);
            }
            else if (what == "notes") { RenderNotes(); RenderToday(); }
            else if (what == "goals") { RenderGoals(); RenderToday(); }
        }

        // ------------------------------------------------------------ goals
        void RenderGoals()
        {
            var habits = Store.Data.goals.Where(g => g.kind == "daily" && Matches(g.text)).OrderBy(g => g.createdAt).ToList();
            var once = Store.Data.goals.Where(g => g.kind != "daily" && Matches(g.text)).OrderBy(g => g.done).ThenBy(g => g.createdAt).ToList();
            habitsList.Children.Clear();
            foreach (var g in habits) habitsList.Children.Add(HabitRow(g));
            if (habits.Count == 0)
                habitsList.Children.Add(Ui.DashedBox(null, query.Length > 0 ? "No matching habits." : "Small things you want to do every day: drink water, read, walk…"));
            onceList.Children.Clear();
            foreach (var g in once) onceList.Children.Add(GoalRow(g));
            if (once.Count == 0)
                onceList.Children.Add(Ui.DashedBox(null, query.Length > 0 ? "No matching goals." : "Bigger things to tick off once."));
            bounceId = null;
        }

        Border RowShell(bool lit, out DockPanel content, out Border delete, Goal g)
        {
            content = new DockPanel();
            var del = Ui.IconButton(G.Delete, "Delete", () => RemoveGoal(g), 26, 11, true);
            del.Visibility = Visibility.Hidden;
            del.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(del, Dock.Right);
            content.Children.Add(del);
            var row = new Border
            {
                Child = content, CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 9, 8, 9), Margin = new Thickness(0, 0, 0, 8),
                Background = lit ? (Brush)Ui.Rgba(26, 129, 140, 248) : Ui.Panel, BorderThickness = new Thickness(1),
                BorderBrush = lit ? (Brush)Ui.Rgba(130, 129, 140, 248) : Ui.Stroke
            };
            Brush rest = row.Background;
            row.MouseEnter += delegate { del.Visibility = Visibility.Visible; if (!lit) row.Background = Ui.Rgba(28, 255, 255, 255); };
            row.MouseLeave += delegate { del.Visibility = Visibility.Hidden; row.Background = rest; };
            delete = del;
            return row;
        }

        UIElement HabitRow(Goal g)
        {
            var today = Store.DayKey(DateTime.Today);
            bool done = Store.IsDone(g, today);
            DockPanel dp;
            Border del;
            var row = RowShell(done, out dp, out del, g);

            var check = Check(done, g.id == bounceId, () => Toggle(g, today));
            DockPanel.SetDock(check, Dock.Left);
            dp.Children.Add(check);

            int s = Store.Streak(g);
            var streak = new StackPanel { Orientation = Orientation.Horizontal, Width = 40, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = s + "-day streak" };
            var bolt = Ui.Glyph(G.Bolt, 12, s > 0 ? (Brush)Ui.Orange : Ui.Faint);
            if (s > 0) bolt.Effect = Ui.Glow(Color.FromRgb(251, 146, 60), 10, 0.8);
            bolt.Margin = new Thickness(0, 1, 4, 0);
            streak.Children.Add(bolt);
            streak.Children.Add(new TextBlock { Text = s.ToString(), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = s > 0 ? (Brush)Ui.Orange : Ui.Faint });
            DockPanel.SetDock(streak, Dock.Right);
            dp.Children.Add(streak);

            var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            for (int i = 6; i >= 0; i--) dots.Children.Add(Dot(g, DateTime.Today.AddDays(-i), i == 0));
            DockPanel.SetDock(dots, Dock.Right);
            dp.Children.Add(dots);

            dp.Children.Add(EditableText(g, false));
            return row;
        }

        UIElement GoalRow(Goal g)
        {
            DockPanel dp;
            Border del;
            var row = RowShell(false, out dp, out del, g);
            var check = Check(g.done, g.id == bounceId, () =>
            {
                g.done = !g.done;
                g.doneAt = g.done ? (double?)Store.Now() : null;
                if (g.done) bounceId = g.id;
                SaveGoals();
            });
            DockPanel.SetDock(check, Dock.Left);
            dp.Children.Add(check);
            dp.Children.Add(EditableText(g, g.done));
            return row;
        }

        Border Check(bool on, bool bounce, Action click)
        {
            var b = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                BorderThickness = new Thickness(on ? 0 : 2), BorderBrush = Ui.Rgba(80, 255, 255, 255),
                Background = on ? (Brush)Ui.Grad : Brushes.Transparent, ToolTip = on ? "Mark as not done" : "Mark as done"
            };
            if (on)
            {
                b.Child = Ui.Glyph(G.Check, 11, Ui.Ink);
                b.Effect = Ui.Glow(Ui.Indigo, 14, 0.7);
            }
            b.MouseEnter += delegate { if (!on) b.BorderBrush = Ui.Rgba(230, 192, 132, 252); };
            b.MouseLeave += delegate { if (!on) b.BorderBrush = Ui.Rgba(80, 255, 255, 255); };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            if (bounce) Ui.Pop(b);
            return b;
        }

        UIElement Dot(Goal g, DateTime day, bool isToday)
        {
            var key = Store.DayKey(day);
            bool on = Store.IsDone(g, key);
            var scale = new ScaleTransform(1, 1);
            var e = new Ellipse
            {
                Width = 10, Height = 10, Fill = on ? (Brush)Ui.Grad : Ui.Rgba(30, 255, 255, 255),
                Stroke = isToday ? Ui.Rgba(160, 255, 255, 255) : null, StrokeThickness = 1.5,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = scale
            };
            var hit = new Border { Child = e, Background = Brushes.Transparent, Padding = new Thickness(3), Cursor = Cursors.Hand, ToolTip = day.ToString("ddd, MMM d") };
            hit.MouseEnter += delegate { scale.ScaleX = scale.ScaleY = 1.35; };
            hit.MouseLeave += delegate { scale.ScaleX = scale.ScaleY = 1; };
            hit.MouseLeftButtonDown += (s, a) => { a.Handled = true; };
            hit.MouseLeftButtonUp += (s, a) => { a.Handled = true; Toggle(g, key); };
            return hit;
        }

        UIElement EditableText(Goal g, bool struck)
        {
            var label = new TextBlock
            {
                Text = g.text, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = struck ? (Brush)Ui.Faint : Ui.White, TextDecorations = struck ? TextDecorations.Strikethrough : null
            };
            var box = Ui.PlainBox(14);
            box.VerticalAlignment = VerticalAlignment.Center;
            box.Visibility = Visibility.Collapsed;
            var host = new Grid { Background = Brushes.Transparent, Margin = new Thickness(12, 0, 6, 0), ToolTip = "Double-click to rename" };
            host.Children.Add(label);
            host.Children.Add(box);
            bool editing = false;
            Action<bool> finish = save =>
            {
                if (!editing) return;
                editing = false;
                var t = box.Text.Trim();
                if (save && t.Length > 0 && t != g.text) { g.text = t; SaveGoals(); return; }
                box.Visibility = Visibility.Collapsed;
                label.Visibility = Visibility.Visible;
            };
            host.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount != 2 || editing) return;
                e.Handled = true;
                editing = true;
                box.Text = g.text;
                label.Visibility = Visibility.Collapsed;
                box.Visibility = Visibility.Visible;
                box.Focus();
                box.SelectAll();
            };
            box.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; finish(true); }
                else if (e.Key == Key.Escape) { e.Handled = true; finish(false); }
            };
            box.LostKeyboardFocus += delegate { finish(true); };
            return host;
        }

        void Toggle(Goal g, string key)
        {
            if (Store.IsDone(g, key)) g.log.Remove(key);
            else { g.log[key] = true; bounceId = g.id; }
            SaveGoals();
        }

        void SaveGoals()
        {
            Store.Notify(this, "goals");
            RenderGoals();
            RenderToday();
        }

        void AddGoal()
        {
            var text = goalInput.Text.Trim();
            if (text.Length == 0) { goalInput.Focus(); return; }
            Store.Data.goals.Add(new Goal { id = Store.NewId(), text = text, kind = goalKind, createdAt = Store.Now() });
            goalInput.Text = "";
            if (search.Text.Length > 0) search.Text = "";
            SaveGoals();
            goalInput.Focus();
        }

        void RemoveGoal(Goal g)
        {
            int idx = Store.Data.goals.IndexOf(g);
            if (idx < 0) return;
            Store.Data.goals.RemoveAt(idx);
            SaveGoals();
            ShowToast("Goal deleted", () =>
            {
                Store.Data.goals.Insert(Math.Min(idx, Store.Data.goals.Count), g);
                SaveGoals();
            });
        }

        // ------------------------------------------------------------ keyboard
        void OnKey(object sender, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0, alt = (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
            if (ctrl && !alt && e.Key == Key.N) NewNote();
            else if (ctrl && e.Key == Key.F) { search.Focus(); search.SelectAll(); }
            else if (e.Key == Key.Escape && search.IsKeyboardFocused && search.Text.Length > 0) search.Text = "";
            else return;
            e.Handled = true;
        }

        // ------------------------------------------------------------ show / hide
        public void ShowHub()
        {
            if (!IsVisible)
            {
                CaptureBackdrop(true);
                Opacity = 0;
                Show();
                FadeIn();
            }
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Native.SetForegroundWindow(hwnd);
        }

        void HideHub()
        {
            Hide();
            Native.TrimMemory();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!Program.Quitting) { e.Cancel = true; HideHub(); }
            base.OnClosing(e);
        }

        // ------------------------------------------------------------ hotkeys + tray
        public void Initialize(bool withHotkeys)
        {
            hwnd = new WindowInteropHelper(this).EnsureHandle();
            HwndSource.FromHwnd(hwnd).AddHook(WndProc);
            CreateTray();
            if (!withHotkeys) return;
            bool ok1 = Register(HotkeySticky, 'N'), ok2 = Register(HotkeyHub, 'G');
            if (ok1 && ok2) return;
            tray.ShowBalloonTip(6000, "Glass Notes",
                "Ctrl+Alt+" + (ok1 ? "G" : "N") + " is used by another app (maybe the older Glass Notes). " +
                "Close that app and the shortcut will start working automatically.", WF.ToolTipIcon.Warning);
            var retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            retry.Tick += delegate
            {
                if (!ok1) ok1 = Register(HotkeySticky, 'N');
                if (!ok2) ok2 = Register(HotkeyHub, 'G');
                if (ok1 && ok2) retry.Stop();
            };
            retry.Start();
        }

        bool Register(int id, char key)
        {
            return Native.RegisterHotKey(hwnd, id, Native.MOD_CTRL | Native.MOD_ALT | Native.MOD_NOREPEAT, key);
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY)
            {
                if (wParam.ToInt32() == HotkeySticky) Dispatcher.BeginInvoke(new Action(Program.NewSticky));
                else Dispatcher.BeginInvoke(new Action(() => { if (IsVisible && IsActive) HideHub(); else ShowHub(); }));
                handled = true;
            }
            else if (msg == Native.ShowMessage)
            {
                Dispatcher.BeginInvoke(new Action(ShowHub));
                handled = true;
            }
            return IntPtr.Zero;
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        void CreateTray()
        {
            var menu = new WF.ContextMenuStrip();
            menu.Items.Add("Open Glass Notes   (Ctrl+Alt+G)", null, delegate { ShowHub(); });
            menu.Items.Add("New sticky note   (Ctrl+Alt+N)", null, delegate { Program.NewSticky(); });
            menu.Items.Add("Bring stickies to front", null, delegate { foreach (var w in Program.Stickies.Values) { w.Show(); w.Activate(); } });
            menu.Items.Add(new WF.ToolStripSeparator());
            var startup = new WF.ToolStripMenuItem("Start with Windows") { Checked = IsStartupEnabled() };
            startup.Click += delegate { SetStartup(!startup.Checked); startup.Checked = IsStartupEnabled(); };
            menu.Items.Add(startup);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Quit", null, delegate { Program.Quit(); });
            tray = new WF.NotifyIcon { Icon = Ui.TrayIcon(), Text = "Glass Notes", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) ShowHub(); };
        }

        public void DisposeTray()
        {
            Native.UnregisterHotKey(hwnd, HotkeySticky);
            Native.UnregisterHotKey(hwnd, HotkeyHub);
            tray.Visible = false;
            tray.Dispose();
        }

        static bool IsStartupEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue("GlassNotes") != null;
        }

        static void SetStartup(bool enable)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enable) k.SetValue("GlassNotes", "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --hidden");
                else k.DeleteValue("GlassNotes", false);
            }
        }
    }
}
