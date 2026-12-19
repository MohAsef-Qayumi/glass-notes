// Notes and goals, saved as JSON in %APPDATA%\Glass Notes\glass-notes.json
// (the same file the earlier Electron version used, so existing notes carry over).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Threading;

namespace GlassNotes
{
    class Bounds { public double x, y, width, height; }

    class Note
    {
        public string id;
        public string title = "";
        public string body = "";
        public string color = "lilac";
        public bool starred, onTop, open;
        public double createdAt, updatedAt;
        public Bounds bounds;
    }

    class Goal
    {
        public string id;
        public string text = "";
        public string kind = "daily";          // "daily" habit or "once" goal
        public Dictionary<string, bool> log = new Dictionary<string, bool>();  // yyyy-MM-dd -> done
        public bool done;
        public double? doneAt;
        public double createdAt;
    }

    class DataFile
    {
        public List<Note> notes = new List<Note>();
        public List<Goal> goals = new List<Goal>();
    }

    static class Store
    {
        public static DataFile Data = new DataFile();
        public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Glass Notes");
        static string FilePath { get { return Path.Combine(Dir, "glass-notes.json"); } }

        /// <summary>(source window, what) — what is "notes", "goals" or "note:&lt;id&gt;" for text edits.</summary>
        public static event Action<object, string> Changed;

        static DispatcherTimer saveTimer;
        static readonly Random rng = new Random();
        static readonly string[] NewColors = { "amber", "rose", "mint", "sky", "lilac" };

        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }

        public static double Now()
        {
            return Math.Round((DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds);
        }

        public static string NewId() { return Guid.NewGuid().ToString("N").Substring(0, 12); }

        public static void Load()
        {
            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            saveTimer.Tick += delegate { Flush(); };
            if (!File.Exists(FilePath)) { Seed(); return; }
            try
            {
                Data = Json().Deserialize<DataFile>(File.ReadAllText(FilePath, Encoding.UTF8)) ?? new DataFile();
                if (Data.notes == null) Data.notes = new List<Note>();
                if (Data.goals == null) Data.goals = new List<Goal>();
                foreach (var n in Data.notes)
                {
                    if (string.IsNullOrEmpty(n.id)) n.id = NewId();
                    if (n.title == null) n.title = "";
                    if (n.body == null) n.body = "";
                    if (n.color == null) n.color = "lilac";
                }
                foreach (var g in Data.goals)
                {
                    if (string.IsNullOrEmpty(g.id)) g.id = NewId();
                    if (g.log == null) g.log = new Dictionary<string, bool>();
                    if (g.text == null) g.text = "";
                    if (g.kind == null) g.kind = "daily";
                }
            }
            catch
            {
                // never silently lose a file we could not read
                try { File.Copy(FilePath, FilePath + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true); } catch { }
                Data = new DataFile();
                Seed();
            }
        }

        static void Seed()
        {
            double now = Now();
            Data.notes.Add(new Note
            {
                id = NewId(), title = "Welcome to Glass Notes", color = "lilac", starred = true, createdAt = now, updatedAt = now,
                body = "Type right here, everything saves by itself.\n\nPress the pop-out button on a note to pin it to your desktop as a floating sticky.\n\nCtrl+Alt+N  ->  new sticky from anywhere\nCtrl+Alt+G  ->  open this window"
            });
            Data.notes.Add(new Note { id = NewId(), title = "Today", color = "amber", body = "• Drink water\n• 30 min deep work\n• Call family", createdAt = now - 1000, updatedAt = now - 1000 });
            Data.goals.Add(new Goal { id = NewId(), text = "Read 20 pages", kind = "daily", createdAt = now });
            Data.goals.Add(new Goal { id = NewId(), text = "Workout", kind = "daily", createdAt = now + 1 });
            Data.goals.Add(new Goal { id = NewId(), text = "Finish my first Glass Notes week", kind = "once", createdAt = now + 2 });
            Save();
        }

        public static void Save() { saveTimer.Stop(); saveTimer.Start(); }

        public static void Notify(object source, string what)
        {
            Save();
            if (Changed != null) Changed(source, what);
        }

        public static void Flush()
        {
            if (saveTimer != null) saveTimer.Stop();
            try
            {
                Directory.CreateDirectory(Dir);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, Json().Serialize(Data), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
            }
            catch { }
        }

        public static Note Find(string id) { return Data.notes.FirstOrDefault(n => n.id == id); }

        public static Note CreateNote(Note copy)
        {
            double now = Now();
            var n = copy ?? new Note { color = NewColors[rng.Next(NewColors.Length)], createdAt = now, updatedAt = now };
            if (string.IsNullOrEmpty(n.id) || Find(n.id) != null) n.id = NewId();
            n.open = false;
            Data.notes.Add(n);
            Notify(null, "notes");
            return n;
        }

        public static void DeleteNote(Note n)
        {
            Data.notes.Remove(n);
            Notify(null, "notes");
        }

        // ------------------------------------------------------------ dates
        public static string DayKey(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        public static bool IsDone(Goal g, string day)
        {
            bool v;
            return g.log.TryGetValue(day, out v) && v;
        }

        public static int Streak(Goal g)
        {
            var today = DateTime.Today;
            int i = IsDone(g, DayKey(today)) ? 0 : 1; // not done yet today doesn't break the streak
            int n = 0;
            while (IsDone(g, DayKey(today.AddDays(-i)))) { n++; i++; }
            return n;
        }

        public static string Ago(double ms)
        {
            var t = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(ms).ToLocalTime();
            var s = (DateTime.Now - t).TotalSeconds;
            if (s < 45) return "just now";
            if (s < 3600) return Math.Round(s / 60) + "m ago";
            if (s < 86400) return Math.Round(s / 3600) + "h ago";
            if (s < 86400 * 7) return Math.Round(s / 86400) + "d ago";
            return t.ToString("MMM d");
        }
    }
}
