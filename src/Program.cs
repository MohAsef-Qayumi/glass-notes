// Glass Notes (lite) - sticky notes and daily goals with a live frosted-glass look.
// Built with the C# compiler that ships with Windows (.NET Framework 4.x): no SDK, no runtime install.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using D = System.Drawing;

[assembly: System.Reflection.AssemblyTitle("Glass Notes")]
[assembly: System.Reflection.AssemblyProduct("Glass Notes")]
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]

namespace GlassNotes
{
    static class Program
    {
        public static HubWindow Hub;
        public static readonly Dictionary<string, StickyWindow> Stickies = new Dictionary<string, StickyWindow>();
        public static bool Capturable, Quitting;

        [STAThread]
        static void Main(string[] args)
        {
            // --capturable : don't hide the windows from screen captures
            // --data <dir> : use another data folder (testing)
            // --shot <dir> : render the windows to PNG files and exit (testing)
            Capturable = args.Contains("--capturable");
            string shotDir = Arg(args, "--shot");
            string dataDir = Arg(args, "--data");
            if (dataDir != null) Store.Dir = dataDir;

            bool first;
            var mutex = new Mutex(true, "GlassNotesLite_" + (dataDir == null ? "main" : dataDir.GetHashCode().ToString()), out first);
            if (!first)
            {
                // already running: ask that copy to show its window
                Native.PostMessage(Native.HWND_BROADCAST, Native.ShowMessage, IntPtr.Zero, IntPtr.Zero);
                return;
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Ui.LoadStyles(app);
            Store.Load();
            Hub = new HubWindow();
            Hub.Initialize(shotDir == null);
            if (!args.Contains("--hidden")) Hub.ShowHub();
            foreach (var n in Store.Data.notes.ToList()) if (n.open) OpenSticky(n, false);
            app.Exit += delegate { Store.Flush(); };

            var trim = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            trim.Tick += delegate { trim.Stop(); Native.TrimMemory(); };
            trim.Start();

            if (shotDir != null)
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
                t.Tick += delegate { t.Stop(); SelfShot(shotDir); };
                t.Start();
            }
            app.Run();
            GC.KeepAlive(mutex);
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static void OpenSticky(Note n, bool activate)
        {
            StickyWindow w;
            if (Stickies.TryGetValue(n.id, out w))
            {
                w.Show();
                w.Activate();
                return;
            }
            w = new StickyWindow(n);
            Stickies[n.id] = w;
            w.ShowActivated = activate;
            w.Show();
            if (activate) { w.Activate(); w.FocusText(); }
            if (!n.open) { n.open = true; Store.Notify(null, "notes"); }
        }

        public static void NewSticky() { OpenSticky(Store.CreateNote(null), true); }

        public static void Quit()
        {
            Quitting = true;
            Store.Flush();
            Hub.DisposeTray();
            Application.Current.Shutdown();
        }

        // renders each window to a PNG (glass included), then exits
        static void SelfShot(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            Hub.SaveToPng(System.IO.Path.Combine(dir, "hub-notes.png"));
            Hub.SwitchView("goals");
            Hub.Dispatcher.Invoke(new Action(() => { }), DispatcherPriority.Background);
            Hub.SaveToPng(System.IO.Path.Combine(dir, "hub-goals.png"));
            int i = 0;
            foreach (var w in Stickies.Values.ToList()) w.SaveToPng(System.IO.Path.Combine(dir, "sticky-" + (++i) + ".png"));
            Quit();
        }
    }

    // ------------------------------------------------------------------ Win32
    static class Native
    {
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern int SetStretchBltMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] public static extern bool StretchBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int sw, int sh, int rop);
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 1, MOD_CTRL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
        public static readonly IntPtr HWND_BROADCAST = (IntPtr)0xffff;
        public static readonly int ShowMessage = RegisterWindowMessage("GlassNotesLite_Show");

        public static void TrimMemory()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
            }
            catch { }
        }

        public static BitmapSource ToBitmapSource(D.Bitmap bmp)
        {
            IntPtr h = bmp.GetHbitmap();
            try
            {
                var src = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally { DeleteObject(h); }
        }
    }
}
