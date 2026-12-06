// =====================================================================
//  نور الأذكار — Azkar Noor
//  تطبيق تذكير بالأذكار لويندوز: خفيف، بدون إنترنت، بدون تثبيت، بدون صلاحيات مدير.
//  مكتوب بلغة C# 5 علشان يتبني بأداة csc الموجودة في كل ويندوز 10/11.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Azkar Noor")]
[assembly: AssemblyDescription("Azkar reminder - offline, portable")]
[assembly: AssemblyProduct("Azkar Noor")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace AzkarNoor
{
    // =================================================================
    //  نقطة البداية
    // =================================================================
    static class Program
    {
        public const string AppName = "نور الأذكار";
        public const string Version = "1.0";
        const string MutexName = "Local\\AzkarNoor_SingleInstance_v1";
        const string ShowEventName = "Local\\AzkarNoor_Show_v1";

        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            using (Mutex mutex = new Mutex(true, MutexName, out created))
            {
                if (!created)
                {
                    // البرنامج شغال بالفعل: نطلب من النسخة الشغالة تفتح نافذتها ونخرج
                    try
                    {
                        using (EventWaitHandle ev = EventWaitHandle.OpenExisting(ShowEventName)) { ev.Set(); }
                    }
                    catch { }
                    return;
                }

                bool hidden = false;
                foreach (string a in args)
                    if (string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase)) hidden = true;

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Store.Log(e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
                {
                    Store.Log(e.ExceptionObject as Exception);
                };

                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    Application.Run(new TrayApp(hidden, showEvent));
                }
                GC.KeepAlive(mutex);
            }
        }
    }

    // =================================================================
    //  دوال النظام (كلها محلية — مفيش أي اتصال بالشبكة)
    // =================================================================
    static class Native
    {
        [DllImport("shell32.dll")]
        static extern int SHQueryUserNotificationState(out int state);

        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, string lParam);

        // هل المستخدم مشغول؟ (عرض تقديمي / لعبة أو فيديو بملء الشاشة / الشاشة مقفولة)
        public static bool IsUserBusy()
        {
            try
            {
                int st;
                if (SHQueryUserNotificationState(out st) == 0)
                    return st == 1 || st == 2 || st == 3 || st == 4;
            }
            catch { }
            return false;
        }

        // يرجّع الذاكرة الزايدة للويندوز
        public static void Trim()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
            }
            catch { }
        }

        public static void TitleBar(IntPtr hwnd, bool dark)
        {
            try
            {
                int on = dark ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, 20, ref on, 4) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref on, 4);
            }
            catch { }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        // شريط تمرير داكن/فاتح حسب الثيم
        public static void ScrollTheme(IntPtr hwnd, bool dark)
        {
            try { SetWindowTheme(hwnd, dark ? "DarkMode_Explorer" : "Explorer", null); }
            catch { }
        }

        public static void CueBanner(TextBox box, string text)
        {
            try { SendMessage(box.Handle, 0x1501, (IntPtr)1, text); }
            catch { }
        }
    }

    // =================================================================
    //  أدوات مساعدة
    // =================================================================
    static class Util
    {
        static readonly string[] DayNames = { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" };

        public static string Time(int minutes)
        {
            int h = (minutes / 60) % 24;
            int m = minutes % 60;
            string suffix = h < 12 ? "ص" : "م";
            int h12 = h % 12;
            if (h12 == 0) h12 = 12;
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00} {2}", h12, m, suffix);
        }

        public static string Time(DateTime t)
        {
            return Time(t.Hour * 60 + t.Minute);
        }

        public static string When(DateTime t)
        {
            DateTime today = DateTime.Today;
            if (t.Date == today) return "الساعة " + Time(t);
            if (t.Date == today.AddDays(1)) return "غدًا الساعة " + Time(t);
            return "يوم " + DayNames[(int)t.DayOfWeek] + " الساعة " + Time(t);
        }

        static readonly string[] GregMonths = { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
        static readonly string[] HijriMonths = { "محرم", "صفر", "ربيع الأول", "ربيع الآخر", "جمادى الأولى", "جمادى الآخرة", "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة" };

        // التاريخ الميلادي والهجري (أم القرى) — محسوب على الجهاز بدون إنترنت
        public static string DateLine()
        {
            DateTime d = DateTime.Today;
            string line = DayNames[(int)d.DayOfWeek] + " " + d.Day + " " + GregMonths[d.Month - 1] + " " + d.Year;
            try
            {
                UmAlQuraCalendar h = new UmAlQuraCalendar();
                line += "   •   " + h.GetDayOfMonth(d) + " " + HijriMonths[h.GetMonth(d) - 1] + " " + h.GetYear(d) + " هـ";
            }
            catch { }
            return line;
        }

        public static string DayName(DateTime t)
        {
            return DayNames[(int)t.DayOfWeek];
        }

        public static string Span(TimeSpan d)
        {
            int total = (int)Math.Ceiling(d.TotalMinutes);
            if (total < 1) return "أقل من دقيقة";
            if (total < 60) return total + " دقيقة";
            int h = total / 60, m = total % 60;
            string hs = h == 1 ? "ساعة" : (h == 2 ? "ساعتين" : h + " ساعات");
            if (h > 10) hs = h + " ساعة";
            return m == 0 ? hs : hs + " و" + m + " دقيقة";
        }

        public static string StripTashkeel(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if ((c >= 'ً' && c <= 'ٟ') || c == 'ٰ' ||
                    (c >= 'ؐ' && c <= 'ؚ') || (c >= 'ۖ' && c <= 'ۭ'))
                    continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        // تنظيف أي نص قبل حفظه (يمنع أسطر جديدة وحروف تحكم ويحدد الطول)
        public static string Clean(string s, int max)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c == '\r' || c == '\n' || c == '\t') sb.Append(' ');
                else if (!char.IsControl(c)) sb.Append(c);
            }
            string r = sb.ToString().Trim();
            if (r.Length > max) r = r.Substring(0, max);
            return r;
        }

        public static DialogResult Ask(IWin32Window owner, string text, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return MessageBox.Show(owner, text, Program.AppName, buttons, icon, MessageBoxDefaultButton.Button1,
                MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
        }

        public static string DateKey(DateTime d)
        {
            return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }

    // =================================================================
    //  التخزين (ملفات نصية صغيرة جنب البرنامج)
    // =================================================================
    static class Store
    {
        public static string Dir;

        public static void Init()
        {
            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            string local = Path.Combine(exeDir, "AzkarNoor-data");
            if (TryDir(local)) { Dir = local; return; }
            string roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AzkarNoor");
            if (TryDir(roaming)) { Dir = roaming; return; }
            Dir = Path.GetTempPath();
        }

        static bool TryDir(string d)
        {
            try
            {
                Directory.CreateDirectory(d);
                string t = Path.Combine(d, ".write-test");
                File.WriteAllText(t, "1");
                File.Delete(t);
                return true;
            }
            catch { return false; }
        }

        public static string PathOf(string name)
        {
            return Path.Combine(Dir ?? Path.GetTempPath(), name);
        }

        public static void WriteAtomic(string path, string content)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                try { File.Replace(tmp, path, null); }
                catch
                {
                    File.Copy(tmp, path, true);
                    File.Delete(tmp);
                }
            }
            else File.Move(tmp, path);
        }

        public static string[] ReadLinesSafe(string path, long maxBytes)
        {
            try
            {
                if (!File.Exists(path)) return new string[0];
                if (new FileInfo(path).Length > maxBytes) return new string[0];
                return File.ReadAllLines(path, Encoding.UTF8);
            }
            catch { return new string[0]; }
        }

        public static void Log(Exception ex)
        {
            if (ex == null) return;
            try
            {
                string p = PathOf("errors.log");
                if (File.Exists(p) && new FileInfo(p).Length > 200 * 1024) File.Delete(p);
                File.AppendAllText(p, DateTime.Now.ToString("s", CultureInfo.InvariantCulture) + "  " + ex.GetType().Name + ": " + ex.Message + Environment.NewLine);
            }
            catch { }
        }
    }

    // =================================================================
    //  الإعدادات
    // =================================================================
    class Settings
    {
        public static readonly int[] Intervals = { 5, 10, 15, 20, 30, 45, 60, 90, 120, 180, 240 };

        // المواعيد
        public int IntervalMin = 30;
        public int StartMin = 8 * 60;
        public int EndMin = 22 * 60;
        public bool[] Days = { true, true, true, true, true, true, true }; // بترتيب DayOfWeek (الأحد = 0)
        public bool Quiet1On = false;
        public int Quiet1From = 7 * 60 + 30;
        public int Quiet1To = 13 * 60;
        public bool Quiet2On = false;
        public int Quiet2From = 23 * 60;
        public int Quiet2To = 6 * 60;
        public int FullScreenMode = 1;   // 0 اعرضه عادي، 1 أجّله، 2 تخطاه
        public bool RandomOrder = true;
        public bool MorningOn = true;
        public int MorningMin = 7 * 60;
        public bool EveningOn = true;
        public int EveningMin = 17 * 60;

        // شكل التذكير
        public int DurationSec = 15;
        public bool StayUntilClosed = false;
        public int Position = 0;
        public int MonitorMode = 0;
        public int FontSize = 1;
        public bool ShowSource = true;
        public bool ShowVirtue = true;
        public bool ShowTashkeel = true;
        public int Sound = 1;
        public int Volume = 60;
        public int Accent = 0;
        public int PopupStyle = 0;
        public int ThemeIndex = 0;
        public int DhikrFont = 0;
        public int PopupThemeMode = 0;   // 0 نفس مظهر البرنامج، 1 مظهر خاص بالإشعار
        public int PopupTheme = 0;
        public int PopupAccent = 0;   // 0 بطاقة كاملة، 1 بطاقة مختصرة، 2 شريط رفيع

        // حالة
        public string Disabled = "";
        public DateTime PauseUntil = DateTime.MinValue;
        public string StatsDate = "";
        public int TodayCount = 0;
        public int TotalCount = 0;
        public int Streak = 0;
        public int SeqIndex = 0;
        public string History = "";
        public string ShownToday = "";
        public bool TrayHintShown = false;

        static string FilePath { get { return Store.PathOf("settings.ini"); } }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in Store.ReadLinesSafe(FilePath, 256 * 1024))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    map[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                s.Apply(map);
            }
            catch (Exception ex) { Store.Log(ex); }
            s.Validate();
            return s;
        }

        static int I(Dictionary<string, string> m, string k, int def)
        {
            string v; int r;
            if (m.TryGetValue(k, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out r)) return r;
            return def;
        }

        static bool B(Dictionary<string, string> m, string k, bool def)
        {
            string v;
            if (m.TryGetValue(k, out v)) return v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
            return def;
        }

        static string S(Dictionary<string, string> m, string k, string def)
        {
            string v;
            return m.TryGetValue(k, out v) ? Util.Clean(v, 4000) : def;
        }

        void Apply(Dictionary<string, string> m)
        {
            IntervalMin = I(m, "IntervalMin", IntervalMin);
            StartMin = I(m, "StartMin", StartMin);
            EndMin = I(m, "EndMin", EndMin);
            string days = S(m, "Days", "1111111");
            if (days.Length == 7)
                for (int i = 0; i < 7; i++) Days[i] = days[i] == '1';
            Quiet1On = B(m, "Quiet1On", Quiet1On);
            Quiet1From = I(m, "Quiet1From", Quiet1From);
            Quiet1To = I(m, "Quiet1To", Quiet1To);
            Quiet2On = B(m, "Quiet2On", Quiet2On);
            Quiet2From = I(m, "Quiet2From", Quiet2From);
            Quiet2To = I(m, "Quiet2To", Quiet2To);
            FullScreenMode = I(m, "FullScreenMode", FullScreenMode);
            RandomOrder = B(m, "RandomOrder", RandomOrder);
            MorningOn = B(m, "MorningOn", MorningOn);
            MorningMin = I(m, "MorningMin", MorningMin);
            EveningOn = B(m, "EveningOn", EveningOn);
            EveningMin = I(m, "EveningMin", EveningMin);
            DurationSec = I(m, "DurationSec", DurationSec);
            StayUntilClosed = B(m, "StayUntilClosed", StayUntilClosed);
            Position = I(m, "Position", Position);
            MonitorMode = I(m, "MonitorMode", MonitorMode);
            FontSize = I(m, "FontSize", FontSize);
            ShowSource = B(m, "ShowSource", ShowSource);
            ShowVirtue = B(m, "ShowVirtue", ShowVirtue);
            ShowTashkeel = B(m, "ShowTashkeel", ShowTashkeel);
            Sound = I(m, "Sound", Sound);
            Volume = I(m, "Volume", Volume);
            Accent = I(m, "Accent", Accent);
            PopupStyle = I(m, "PopupStyle", PopupStyle);
            ThemeIndex = I(m, "ThemeIndex", ThemeIndex);
            DhikrFont = I(m, "DhikrFont", DhikrFont);
            PopupThemeMode = I(m, "PopupThemeMode", PopupThemeMode);
            PopupTheme = I(m, "PopupTheme", PopupTheme);
            PopupAccent = I(m, "PopupAccent", PopupAccent);
            History = S(m, "History", "");
            ShownToday = S(m, "ShownToday", "");
            Disabled = S(m, "Disabled", "");
            string pu = S(m, "PauseUntil", "0");
            long ticks;
            if (long.TryParse(pu, NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks) && ticks > 0 && ticks < DateTime.MaxValue.Ticks)
                PauseUntil = new DateTime(ticks);
            StatsDate = S(m, "StatsDate", "");
            TodayCount = I(m, "TodayCount", 0);
            TotalCount = I(m, "TotalCount", 0);
            Streak = I(m, "Streak", 0);
            SeqIndex = I(m, "SeqIndex", 0);
            TrayHintShown = B(m, "TrayHintShown", false);
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        static int Snap15(int v) { v = Clamp(v, 0, 1439); return (v / 15) * 15; }

        public void Validate()
        {
            int best = Intervals[0];
            foreach (int iv in Intervals)
                if (Math.Abs(iv - IntervalMin) < Math.Abs(best - IntervalMin)) best = iv;
            IntervalMin = best;
            StartMin = Snap15(StartMin);
            EndMin = Snap15(EndMin);
            Quiet1From = Snap15(Quiet1From); Quiet1To = Snap15(Quiet1To);
            Quiet2From = Snap15(Quiet2From); Quiet2To = Snap15(Quiet2To);
            MorningMin = Snap15(MorningMin); EveningMin = Snap15(EveningMin);
            if (Days == null || Days.Length != 7) Days = new bool[] { true, true, true, true, true, true, true };
            FullScreenMode = Clamp(FullScreenMode, 0, 2);
            DurationSec = Clamp(DurationSec, 3, 600);
            Position = Clamp(Position, 0, 5);
            MonitorMode = Clamp(MonitorMode, 0, 20);
            FontSize = Clamp(FontSize, 0, 3);
            Sound = Clamp(Sound, 0, 3);
            Volume = Clamp((Volume / 20) * 20, 20, 100);
            Accent = Clamp(Accent, 0, Theme.AccentNames.Length - 1);
            PopupStyle = Clamp(PopupStyle, 0, 2);
            ThemeIndex = Clamp(ThemeIndex, 0, Theme.ThemeNames.Length - 1);
            DhikrFont = Clamp(DhikrFont, 0, Theme.DhikrFonts.Length - 1);
            PopupThemeMode = Clamp(PopupThemeMode, 0, 1);
            PopupTheme = Clamp(PopupTheme, 0, Theme.ThemeNames.Length - 1);
            PopupAccent = Clamp(PopupAccent, 0, Theme.AccentNames.Length - 1);
            TodayCount = Math.Max(0, TodayCount);
            TotalCount = Math.Max(0, TotalCount);
            Streak = Math.Max(0, Streak);
            SeqIndex = Math.Max(0, SeqIndex);
            if (PauseUntil > DateTime.Now.AddDays(14)) PauseUntil = DateTime.MinValue;
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# Azkar Noor settings");
                Add(sb, "IntervalMin", IntervalMin);
                Add(sb, "StartMin", StartMin);
                Add(sb, "EndMin", EndMin);
                StringBuilder d = new StringBuilder();
                for (int i = 0; i < 7; i++) d.Append(Days[i] ? '1' : '0');
                sb.AppendLine("Days=" + d);
                Add(sb, "Quiet1On", Quiet1On);
                Add(sb, "Quiet1From", Quiet1From);
                Add(sb, "Quiet1To", Quiet1To);
                Add(sb, "Quiet2On", Quiet2On);
                Add(sb, "Quiet2From", Quiet2From);
                Add(sb, "Quiet2To", Quiet2To);
                Add(sb, "FullScreenMode", FullScreenMode);
                Add(sb, "RandomOrder", RandomOrder);
                Add(sb, "MorningOn", MorningOn);
                Add(sb, "MorningMin", MorningMin);
                Add(sb, "EveningOn", EveningOn);
                Add(sb, "EveningMin", EveningMin);
                Add(sb, "DurationSec", DurationSec);
                Add(sb, "StayUntilClosed", StayUntilClosed);
                Add(sb, "Position", Position);
                Add(sb, "MonitorMode", MonitorMode);
                Add(sb, "FontSize", FontSize);
                Add(sb, "ShowSource", ShowSource);
                Add(sb, "ShowVirtue", ShowVirtue);
                Add(sb, "ShowTashkeel", ShowTashkeel);
                Add(sb, "Sound", Sound);
                Add(sb, "Volume", Volume);
                Add(sb, "Accent", Accent);
                Add(sb, "PopupStyle", PopupStyle);
                Add(sb, "ThemeIndex", ThemeIndex);
                Add(sb, "DhikrFont", DhikrFont);
                Add(sb, "PopupThemeMode", PopupThemeMode);
                Add(sb, "PopupTheme", PopupTheme);
                Add(sb, "PopupAccent", PopupAccent);
                sb.AppendLine("History=" + Util.Clean(History, 4000));
                sb.AppendLine("ShownToday=" + Util.Clean(ShownToday, 4000));
                sb.AppendLine("Disabled=" + Util.Clean(Disabled, 4000));
                sb.AppendLine("PauseUntil=" + PauseUntil.Ticks.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("StatsDate=" + Util.Clean(StatsDate, 20));
                Add(sb, "TodayCount", TodayCount);
                Add(sb, "TotalCount", TotalCount);
                Add(sb, "Streak", Streak);
                Add(sb, "SeqIndex", SeqIndex);
                Add(sb, "TrayHintShown", TrayHintShown);
                Store.WriteAtomic(FilePath, sb.ToString());
            }
            catch (Exception ex) { Store.Log(ex); }
        }

        static void Add(StringBuilder sb, string k, int v) { sb.AppendLine(k + "=" + v.ToString(CultureInfo.InvariantCulture)); }
        static void Add(StringBuilder sb, string k, bool v) { sb.AppendLine(k + "=" + (v ? "1" : "0")); }

        // يرجّع الإعدادات الافتراضية مع الاحتفاظ بالإحصائيات
        public void ResetToDefaults()
        {
            Settings def = new Settings();
            string sd = StatsDate, hist = History; int tc = TodayCount, tot = TotalCount, st = Streak;
            foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                f.SetValue(this, f.GetValue(def));
            StatsDate = sd; History = hist; TodayCount = tc; TotalCount = tot; Streak = st; TrayHintShown = true;
        }
    }

    // =================================================================
    //  الأذكار
    // =================================================================
    class Dhikr
    {
        public string Id;
        public string Text;
        public string Source;
        public string Virtue;
        public bool Custom;
        public bool Enabled = true;

        public Dhikr(string id, string text, string source, string virtue)
        {
            Id = id; Text = text; Source = source ?? ""; Virtue = virtue ?? "";
        }
    }

    static class DhikrStore
    {
        public const int MaxCustom = 500;

        static List<Dhikr> Builtin()
        {
            List<Dhikr> l = new List<Dhikr>();
            l.Add(new Dhikr("b01", "سُبْحَانَ اللَّهِ وَبِحَمْدِهِ، سُبْحَانَ اللَّهِ الْعَظِيمِ", "متفق عليه", "كلمتان خفيفتان على اللسان، ثقيلتان في الميزان، حبيبتان إلى الرحمن"));
            l.Add(new Dhikr("b02", "لَا إِلَهَ إِلَّا اللَّهُ وَحْدَهُ لَا شَرِيكَ لَهُ، لَهُ الْمُلْكُ وَلَهُ الْحَمْدُ، وَهُوَ عَلَى كُلِّ شَيْءٍ قَدِيرٌ", "متفق عليه", "من قالها مئة مرة في يوم كانت له عدل عشر رقاب، وكُتبت له مئة حسنة، ومُحيت عنه مئة سيئة"));
            l.Add(new Dhikr("b03", "سُبْحَانَ اللَّهِ، وَالْحَمْدُ لِلَّهِ، وَلَا إِلَهَ إِلَّا اللَّهُ، وَاللَّهُ أَكْبَرُ", "رواه مسلم", "أحب الكلام إلى الله أربع، لا يضرك بأيهن بدأت"));
            l.Add(new Dhikr("b04", "لَا حَوْلَ وَلَا قُوَّةَ إِلَّا بِاللَّهِ", "متفق عليه", "كنز من كنوز الجنة"));
            l.Add(new Dhikr("b05", "أَسْتَغْفِرُ اللَّهَ وَأَتُوبُ إِلَيْهِ", "رواه البخاري", "كان النبي ﷺ يستغفر الله ويتوب إليه في اليوم أكثر من سبعين مرة"));
            l.Add(new Dhikr("b06", "اللَّهُمَّ صَلِّ وَسَلِّمْ عَلَى نَبِيِّنَا مُحَمَّدٍ", "الصلاة على النبي ﷺ", "قال ﷺ: «من صلى عليّ واحدة صلى الله عليه عشرًا» (رواه مسلم)"));
            l.Add(new Dhikr("b07", "سُبْحَانَ اللَّهِ وَبِحَمْدِهِ", "متفق عليه", "من قالها في يوم مئة مرة حُطّت خطاياه وإن كانت مثل زبد البحر"));
            l.Add(new Dhikr("b08", "الْحَمْدُ لِلَّهِ", "رواه مسلم", "والحمد لله تملأ الميزان"));
            l.Add(new Dhikr("b09", "اللَّهُمَّ إِنِّي أَسْأَلُكَ الْعَافِيَةَ فِي الدُّنْيَا وَالْآخِرَةِ", "رواه أبو داود وابن ماجه", "لم يكن النبي ﷺ يدع هذه الدعوات حين يمسي وحين يصبح"));
            l.Add(new Dhikr("b10", "رَبَّنَا آتِنَا فِي الدُّنْيَا حَسَنَةً وَفِي الْآخِرَةِ حَسَنَةً وَقِنَا عَذَابَ النَّارِ", "سورة البقرة: 201", "كان أكثر دعاء النبي ﷺ (متفق عليه)"));
            l.Add(new Dhikr("b11", "لَا إِلَهَ إِلَّا أَنْتَ سُبْحَانَكَ إِنِّي كُنْتُ مِنَ الظَّالِمِينَ", "سورة الأنبياء: 87", "دعوة ذي النون، لم يدعُ بها مسلم في شيء قط إلا استجاب الله له (رواه الترمذي)"));
            l.Add(new Dhikr("b12", "يَا حَيُّ يَا قَيُّومُ بِرَحْمَتِكَ أَسْتَغِيثُ", "رواه الترمذي", "كان النبي ﷺ إذا كربه أمر قال ذلك"));
            l.Add(new Dhikr("b13", "حَسْبِيَ اللَّهُ لَا إِلَهَ إِلَّا هُوَ عَلَيْهِ تَوَكَّلْتُ وَهُوَ رَبُّ الْعَرْشِ الْعَظِيمِ", "سورة التوبة: 129", ""));
            l.Add(new Dhikr("b14", "اللَّهُمَّ أَعِنِّي عَلَى ذِكْرِكَ وَشُكْرِكَ وَحُسْنِ عِبَادَتِكَ", "رواه أبو داود والنسائي", "وصية النبي ﷺ لمعاذ بن جبل رضي الله عنه"));
            l.Add(new Dhikr("b15", "سُبْحَانَ اللَّهِ وَبِحَمْدِهِ، عَدَدَ خَلْقِهِ، وَرِضَا نَفْسِهِ، وَزِنَةَ عَرْشِهِ، وَمِدَادَ كَلِمَاتِهِ", "رواه مسلم", ""));
            l.Add(new Dhikr("b16", "اللَّهُمَّ إِنَّكَ عَفُوٌّ تُحِبُّ الْعَفْوَ فَاعْفُ عَنِّي", "رواه الترمذي وابن ماجه", "علّمه النبي ﷺ لعائشة رضي الله عنها لتدعو به في ليلة القدر"));
            l.Add(new Dhikr("b17", "رَبِّ زِدْنِي عِلْمًا", "سورة طه: 114", ""));
            l.Add(new Dhikr("b18", "رَبِّ اشْرَحْ لِي صَدْرِي، وَيَسِّرْ لِي أَمْرِي", "سورة طه: 25-26", ""));
            l.Add(new Dhikr("b19", "لَا إِلَهَ إِلَّا اللَّهُ", "رواه الترمذي", "أفضل الذكر لا إله إلا الله"));
            l.Add(new Dhikr("b20", "سُبْحَانَ اللَّهِ الْعَظِيمِ وَبِحَمْدِهِ", "رواه الترمذي", "من قالها غُرست له نخلة في الجنة"));
            l.Add(new Dhikr("b21", "رَضِيتُ بِاللَّهِ رَبًّا، وَبِالْإِسْلَامِ دِينًا، وَبِمُحَمَّدٍ ﷺ نَبِيًّا", "رواه أبو داود", "من قالها حين يصبح وحين يمسي كان حقًا على الله أن يرضيه يوم القيامة"));
            l.Add(new Dhikr("b22", "اللَّهُمَّ إِنِّي أَعُوذُ بِكَ مِنَ الْهَمِّ وَالْحَزَنِ، وَالْعَجْزِ وَالْكَسَلِ", "رواه البخاري", ""));
            l.Add(new Dhikr("b23", "رَبِّ اغْفِرْ لِي وَتُبْ عَلَيَّ إِنَّكَ أَنْتَ التَّوَّابُ الرَّحِيمُ", "رواه أبو داود والترمذي", "كان الصحابة يعدّونها للنبي ﷺ في المجلس الواحد مئة مرة"));
            return l;
        }

        static string CustomPath { get { return Store.PathOf("custom_adhkar.txt"); } }

        public static List<Dhikr> Load(Settings s)
        {
            List<Dhikr> list = Builtin();
            HashSet<string> off = new HashSet<string>(s.Disabled.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            foreach (Dhikr d in list) d.Enabled = !off.Contains(d.Id);

            int n = 0;
            foreach (string line in Store.ReadLinesSafe(CustomPath, 1024 * 1024))
            {
                if (n >= MaxCustom) break;
                string[] parts = line.Split('\t');
                string text = Util.Clean(parts[0], 400);
                if (text.Length == 0) continue;
                string src = parts.Length > 1 ? Util.Clean(parts[1], 120) : "";
                Dhikr d = new Dhikr("c" + n, text, src, "");
                d.Custom = true;
                d.Enabled = !(parts.Length > 2 && parts[2] == "0");
                list.Add(d);
                n++;
            }
            return list;
        }

        public static void Save(Settings s, List<Dhikr> all)
        {
            StringBuilder off = new StringBuilder();
            StringBuilder custom = new StringBuilder();
            foreach (Dhikr d in all)
            {
                if (d.Custom)
                    custom.Append(Util.Clean(d.Text, 400)).Append('\t').Append(Util.Clean(d.Source, 120)).Append('\t').Append(d.Enabled ? "1" : "0").Append("\r\n");
                else if (!d.Enabled)
                    off.Append(d.Id).Append(',');
            }
            s.Disabled = off.ToString();
            try { Store.WriteAtomic(CustomPath, custom.ToString()); }
            catch (Exception ex) { Store.Log(ex); }
            s.Save();
        }
    }

    // =================================================================
    //  التشغيل مع الويندوز (للمستخدم الحالي فقط — بدون صلاحيات مدير)
    // =================================================================
    static class Startup
    {
        const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "AzkarNoor";

        public static bool IsOn()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath, false))
                {
                    return k != null && k.GetValue(ValueName) != null;
                }
            }
            catch { return false; }
        }

        public static void Set(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (k == null) return;
                    if (on) k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" --tray");
                    else k.DeleteValue(ValueName, false);
                }
            }
            catch (Exception ex) { Store.Log(ex); }
        }
    }

    // =================================================================
    //  الأصوات (بتتولد جوه البرنامج — مفيش ملفات خارجية)
    // =================================================================
    static class Sounds
    {
        public static readonly string[] Names = { "بدون صوت", "جرس هادئ", "نغمتان لطيفتان", "صوت ويندوز" };
        static SoundPlayer player;
        static MemoryStream stream;

        public static void Play(int kind, int volume)
        {
            try
            {
                if (kind <= 0) return;
                if (kind == 3) { SystemSounds.Asterisk.Play(); return; }
                Stop();
                stream = new MemoryStream(MakeChime(kind, volume));
                player = new SoundPlayer(stream);
                player.Play();
            }
            catch (Exception ex) { Store.Log(ex); }
        }

        public static void Stop()
        {
            if (player != null) { try { player.Stop(); } catch { } player.Dispose(); player = null; }
            if (stream != null) { stream.Dispose(); stream = null; }
        }

        static byte[] MakeChime(int kind, int volume)
        {
            const int rate = 22050;
            double dur = kind == 1 ? 1.5 : 1.3;
            int n = (int)(rate * dur);
            double amp = 0.5 * Math.Max(0, Math.Min(100, volume)) / 100.0 * 32767.0 / 1.6;
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                int dataLen = n * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + dataLen); w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(dataLen);
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / rate;
                    double v;
                    if (kind == 1)
                    {
                        v = (Math.Sin(2 * Math.PI * 880 * t) + 0.35 * Math.Sin(2 * Math.PI * 1760 * t) + 0.2 * Math.Sin(2 * Math.PI * 1320 * t)) * Math.Exp(-3.0 * t);
                    }
                    else
                    {
                        v = Math.Sin(2 * Math.PI * 659.25 * t) * Math.Exp(-5.0 * t);
                        double t2 = t - 0.36;
                        if (t2 > 0) v += Math.Sin(2 * Math.PI * 987.77 * t2) * Math.Exp(-4.0 * t2);
                    }
                    v *= Math.Min(1.0, t / 0.01);
                    int sample = (int)(v * amp);
                    if (sample > 32767) sample = 32767;
                    if (sample < -32768) sample = -32768;
                    w.Write((short)sample);
                }
                w.Flush();
                return ms.ToArray();
            }
        }
    }

    // =================================================================
    //  الألوان والخطوط والزخارف
    // =================================================================
    static class Theme
    {
        // الألوان الحالية (بتتغير حسب الثيم المختار)
        public static Color Bg, Side, Card, CardHi, Input, Border, Text, Muted, Gold, AccentInk, Accent;
        public static bool IsLight;

        public static readonly string[] ThemeNames = {
            "زمردي داكن", "ليلي أزرق", "فحمي أسود", "عاجي فاتح", "بنفسجي ملكي", "عنّابي داكن", "فيروزي عميق", "رملي دافئ", "أبيض ثلجي" };
        // الترتيب: Bg, Side, Card, CardHi, Input, Border, Text, Muted, Gold
        static readonly Color[][] Palettes = {
            new Color[] { C(13, 21, 18), C(9, 15, 13), C(21, 33, 28), C(28, 44, 37), C(31, 48, 41), C(44, 64, 55), C(236, 243, 239), C(143, 168, 157), C(214, 178, 74) },
            new Color[] { C(12, 17, 28), C(8, 12, 21), C(20, 27, 42), C(28, 37, 56), C(31, 41, 61), C(45, 57, 82), C(234, 239, 248), C(140, 152, 176), C(214, 178, 74) },
            new Color[] { C(14, 14, 16), C(8, 8, 9), C(24, 24, 27), C(33, 33, 37), C(38, 38, 43), C(54, 54, 60), C(240, 240, 242), C(150, 150, 158), C(214, 178, 74) },
            new Color[] { C(243, 239, 230), C(233, 227, 213), C(255, 253, 248), C(246, 240, 227), C(250, 247, 240), C(221, 211, 190), C(33, 40, 36), C(105, 114, 106), C(168, 130, 38) },
            new Color[] { C(19, 15, 30), C(13, 10, 22), C(29, 23, 45), C(38, 30, 60), C(42, 34, 64), C(60, 49, 88), C(240, 236, 248), C(158, 148, 184), C(214, 178, 74) },
            new Color[] { C(26, 13, 17), C(19, 9, 12), C(38, 20, 26), C(50, 27, 34), C(55, 30, 38), C(78, 44, 54), C(246, 236, 238), C(180, 150, 156), C(222, 184, 90) },
            new Color[] { C(10, 22, 24), C(7, 16, 18), C(17, 34, 37), C(24, 46, 50), C(27, 51, 55), C(40, 70, 75), C(232, 244, 244), C(136, 170, 170), C(214, 178, 74) },
            new Color[] { C(240, 232, 218), C(229, 218, 199), C(250, 245, 236), C(240, 231, 214), C(246, 240, 229), C(214, 198, 170), C(52, 40, 28), C(122, 105, 86), C(160, 118, 40) },
            new Color[] { C(244, 246, 248), C(233, 237, 241), C(255, 255, 255), C(240, 244, 247), C(247, 249, 251), C(220, 226, 232), C(28, 34, 40), C(104, 114, 124), C(176, 136, 42) }
        };
        static readonly bool[] LightFlags = { false, false, false, true, false, false, false, true, true };

        public static readonly string[] AccentNames = { "زمردي", "ذهبي", "فيروزي", "بنفسجي", "وردي هادئ", "عنبري", "سماوي", "مرجاني", "ليموني" };
        static readonly Color[] Accents = {
            C(61, 214, 148), C(214, 178, 74), C(64, 196, 204), C(160, 140, 240), C(232, 130, 160), C(240, 150, 70),
            C(90, 170, 255), C(255, 122, 104), C(184, 214, 72) };

        public static readonly Font UI = new Font("Segoe UI", 10f);
        public static readonly Font UIBold = new Font("Segoe UI Semibold", 10f);
        public static readonly Font Small = new Font("Segoe UI", 8.5f);
        public static readonly Font Title = new Font("Segoe UI Semibold", 19f);
        public static readonly Font Section = new Font("Segoe UI Semibold", 11.5f);
        public static readonly Font Big = new Font("Segoe UI Semibold", 30f);
        public static readonly Font Stat = new Font("Segoe UI Semibold", 22f);
        public static readonly Font Icon = new Font("Segoe MDL2 Assets", 13f);
        public static readonly Font IconSmall = new Font("Segoe MDL2 Assets", 9f);

        // خطوط الذكر (كلها موجودة مع ويندوز). الأول هو الافتراضي: نسخ أنيق وواضح وتشكيله صغير
        public static readonly string[] DhikrFonts = { "Sakkal Majalla", "Segoe UI", "Traditional Arabic", "Arabic Typesetting" };
        public static readonly string[] DhikrFontNames = {
            "Sakkal Majalla — نسخ أنيق (موصى به)", "Segoe UI — حديث وبسيط", "Traditional Arabic — تقليدي", "Arabic Typesetting — مصحفي" };
        static readonly float[] DhikrScales = { 1.35f, 1f, 1.22f, 1.5f };
        static readonly HashSet<string> installedFonts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        static Theme()
        {
            try
            {
                using (InstalledFontCollection fc = new InstalledFontCollection())
                {
                    foreach (FontFamily f in fc.Families)
                        foreach (string want in DhikrFonts)
                            if (string.Equals(f.Name, want, StringComparison.OrdinalIgnoreCase)) installedFonts.Add(want);
                }
            }
            catch { }
            Apply(0, 0);
        }

        public static bool FontInstalled(int i)
        {
            return i >= 0 && i < DhikrFonts.Length && (i == 1 || installedFonts.Contains(DhikrFonts[i]));
        }

        // يرجّع الخط المختار لو موجود، وإلا أفضل بديل متاح
        public static int ResolveFont(int choice)
        {
            if (FontInstalled(choice)) return choice;
            if (FontInstalled(0)) return 0;
            return 1;
        }

        public static float FontScale(int i) { return DhikrScales[ResolveFont(i)]; }

        public static Color[] PaletteOf(int theme)
        {
            if (theme < 0 || theme >= Palettes.Length) theme = 0;
            return Palettes[theme];
        }

        public static bool LightOf(int theme)
        {
            if (theme < 0 || theme >= LightFlags.Length) theme = 0;
            return LightFlags[theme];
        }

        public static Color AccentOf(int accent, int theme)
        {
            if (accent < 0 || accent >= Accents.Length) accent = 0;
            Color a = Accents[accent];
            return LightOf(theme) ? Blend(a, Color.Black, 0.28f) : a;
        }

        public static Color InkFor(Color c)
        {
            double l = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
            return l > 0.55 ? C(8, 18, 14) : Color.White;
        }

        public static void Apply(int theme, int accent)
        {
            Color[] p = PaletteOf(theme);
            Bg = p[0]; Side = p[1]; Card = p[2]; CardHi = p[3]; Input = p[4];
            Border = p[5]; Text = p[6]; Muted = p[7]; Gold = p[8];
            IsLight = LightOf(theme);
            Accent = AccentOf(accent, theme);
            AccentInk = InkFor(Accent);
        }

        public static Color Blend(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d < 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static PointF[] Star(float cx, float cy, float r, int points, float inner)
        {
            PointF[] pts = new PointF[points * 2];
            for (int i = 0; i < pts.Length; i++)
            {
                double ang = Math.PI * 2 * i / pts.Length - Math.PI / 2;
                float rr = (i % 2 == 0) ? r : r * inner;
                pts[i] = new PointF(cx + (float)(Math.Cos(ang) * rr), cy + (float)(Math.Sin(ang) * rr));
            }
            return pts;
        }

        // زخرفة إسلامية: نجوم ثمانية مع معينات صغيرة بينها
        public static void DrawPattern(Graphics g, Rectangle area, Color c, int cell)
        {
            if (cell < 8) cell = 8;
            using (Pen pen = new Pen(c, 1f))
            {
                float s = cell * 0.32f;
                for (int y = area.Top - cell; y < area.Bottom + cell; y += cell)
                    for (int x = area.Left - cell; x < area.Right + cell; x += cell)
                    {
                        float cx = x + cell / 2f, cy = y + cell / 2f;
                        g.DrawPolygon(pen, Star(cx, cy, s, 8, 0.6f));
                        float d = cell * 0.09f;
                        g.DrawPolygon(pen, new PointF[] {
                            new PointF(x, y - d), new PointF(x + d, y), new PointF(x, y + d), new PointF(x - d, y) });
                    }
            }
        }

        public static void FillStar(Graphics g, Color c, float cx, float cy, float r)
        {
            using (SolidBrush b = new SolidBrush(c)) g.FillPolygon(b, Star(cx, cy, r, 5, 0.45f));
        }

        // هلال ونجمة (bg = لون الخلفية اللي تحت الهلال)
        public static void DrawCrescent(Graphics g, RectangleF r, Color c, Color bg)
        {
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, r);
            RectangleF inner = new RectangleF(r.X + r.Width * 0.30f, r.Y - r.Height * 0.08f, r.Width * 0.88f, r.Height * 0.88f);
            using (SolidBrush b = new SolidBrush(bg)) g.FillEllipse(b, inner);
            FillStar(g, c, r.X + r.Width * 0.80f, r.Y + r.Height * 0.46f, r.Width * 0.15f);
        }

        // كارت بحواف دائرية (tint > 0 = تدرّج خفيف بلون التطبيق)
        public static void CardBg(Graphics g, Rectangle r, float radius, float tint)
        {
            if (r.Width < 6 || r.Height < 6) return;
            using (GraphicsPath p = Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1.5f, r.Height - 1.5f), radius))
            {
                if (tint > 0)
                    using (LinearGradientBrush lg = new LinearGradientBrush(r, Blend(Card, Accent, tint), Card, 25f)) g.FillPath(lg, p);
                else
                    using (SolidBrush b = new SolidBrush(Card)) g.FillPath(b, p);
                using (Pen pen = new Pen(Border)) g.DrawPath(pen, p);
            }
        }

        // شارة صغيرة (pill) — بترجع عرضها
        public static int Chip(Graphics g, string text, int x, int y, Color c, float s)
        {
            Size ts = TextRenderer.MeasureText(text, Small);
            int w = ts.Width + (int)(14 * s), h = ts.Height + (int)(6 * s);
            Rectangle r = new Rectangle(x, y, w, h);
            using (GraphicsPath p = Round(r, h / 2f))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(IsLight ? 34 : 44, c))) g.FillPath(b, p);
                using (Pen pen = new Pen(Color.FromArgb(140, c))) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, text, Small, r, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.SingleLine);
            return w;
        }

        public const TextFormatFlags RightLine = TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
            TextFormatFlags.RightToLeft | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        public const TextFormatFlags LeftLine = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.RightToLeft | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        public const TextFormatFlags CenterLine = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.RightToLeft | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
    }

    // =================================================================
    //  البرنامج الأساسي (أيقونة الساعة + الجدولة)
    // =================================================================
    class TrayApp : ApplicationContext
    {
        public Settings S;
        public List<Dhikr> All;
        public Icon AppIcon;
        public DateTime NextRegular = DateTime.MaxValue;
        public DateTime NextSpecial = DateTime.MaxValue;

        NotifyIcon tray;
        ContextMenuStrip menu;
        ToolStripMenuItem miResume;
        System.Windows.Forms.Timer timer;
        Control invoker;
        MainForm main;
        PopupForm popup;
        RegisteredWaitHandle waitReg;
        Random rnd = new Random();
        int nextSpecialKind;
        bool pending;
        int pendingSlot;
        string lastId;
        bool exiting;

        public TrayApp(bool hidden, EventWaitHandle showEvent)
        {
            Store.Init();
            S = Settings.Load();
            Theme.Apply(S.ThemeIndex, S.Accent);
            All = DhikrStore.Load(S);
            AppIcon = LoadIcon();

            invoker = new Control();
            IntPtr forceHandle = invoker.Handle;

            BuildTray();

            timer = new System.Windows.Forms.Timer();
            timer.Tick += OnTick;

            SystemEvents.TimeChanged += OnSystemChange;
            SystemEvents.PowerModeChanged += OnPowerChange;

            waitReg = ThreadPool.RegisterWaitForSingleObject(showEvent, delegate(object st, bool timedOut)
            {
                try { invoker.BeginInvoke((MethodInvoker)ShowMain); } catch { }
            }, null, -1, false);

            if (Startup.IsOn()) Startup.Set(true); // يحدّث المسار لو الملف اتنقل

            Reschedule();
            if (!hidden) ShowMain();
            invoker.BeginInvoke((MethodInvoker)Native.Trim);
        }

        static Icon LoadIcon()
        {
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("AzkarNoor.app.ico");
                if (s != null)
                    using (s) { return new Icon(s, SystemInformation.SmallIconSize); }
            }
            catch { }
            return SystemIcons.Application;
        }

        public Icon LargeIcon()
        {
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("AzkarNoor.app.ico");
                if (s != null)
                    using (s) { return new Icon(s, 32, 32); }
            }
            catch { }
            return AppIcon;
        }

        void BuildTray()
        {
            menu = new ContextMenuStrip();
            menu.RightToLeft = RightToLeft.Yes;
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors());
            menu.ForeColor = Theme.Text;
            menu.Font = Theme.UI;

            menu.Items.Add(new ToolStripMenuItem("فتح البرنامج", null, delegate { ShowMain(); }));
            menu.Items.Add(new ToolStripMenuItem("عرض ذكر الآن", null, delegate { ShowDhikr(false); }));
            ToolStripMenuItem pause = new ToolStripMenuItem("إيقاف مؤقت");
            pause.DropDownItems.Add(new ToolStripMenuItem("نصف ساعة", null, delegate { PauseFor(30); }));
            pause.DropDownItems.Add(new ToolStripMenuItem("ساعة", null, delegate { PauseFor(60); }));
            pause.DropDownItems.Add(new ToolStripMenuItem("ساعتين", null, delegate { PauseFor(120); }));
            pause.DropDownItems.Add(new ToolStripMenuItem("حتى الغد", null, delegate { PauseUntilTomorrow(); }));
            foreach (ToolStripItem it in pause.DropDownItems) it.ForeColor = Theme.Text;
            pause.DropDown.RightToLeft = RightToLeft.Yes;
            menu.Items.Add(pause);
            miResume = new ToolStripMenuItem("استئناف التذكير", null, delegate { Resume(); });
            menu.Items.Add(miResume);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("خروج", null, delegate { ExitApp(); }));
            foreach (ToolStripItem it in menu.Items) it.ForeColor = Theme.Text;
            menu.Opening += delegate { miResume.Visible = IsPaused; ColorMenu(menu.Items); };

            tray = new NotifyIcon();
            tray.Icon = AppIcon;
            tray.Text = Program.AppName;
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowMain(); };
            tray.Visible = true;
        }

        static void ColorMenu(ToolStripItemCollection items)
        {
            foreach (ToolStripItem it in items)
            {
                it.ForeColor = Theme.Text;
                ToolStripMenuItem mi = it as ToolStripMenuItem;
                if (mi != null && mi.HasDropDownItems) ColorMenu(mi.DropDownItems);
            }
        }

        // ---------------- حالة ----------------
        public bool IsPaused { get { return S.PauseUntil > DateTime.Now; } }

        public int TodayCount
        {
            get { return S.StatsDate == Util.DateKey(DateTime.Today) ? S.TodayCount : 0; }
        }

        public int StreakDays
        {
            get
            {
                string t = Util.DateKey(DateTime.Today), y = Util.DateKey(DateTime.Today.AddDays(-1));
                return (S.StatsDate == t || S.StatsDate == y) ? S.Streak : 0;
            }
        }

        public void Describe(out string big, out string sub)
        {
            DateTime now = DateTime.Now;
            if (IsPaused)
            {
                big = "متوقف مؤقتًا";
                sub = "سيعود التذكير " + Util.When(S.PauseUntil);
                return;
            }
            DateTime t = NextRegular < NextSpecial ? NextRegular : NextSpecial;
            if (t == DateTime.MaxValue)
            {
                big = "—";
                sub = "لا توجد تذكيرات قادمة — يُرجى مراجعة المواعيد والأيام";
                return;
            }
            big = Util.Time(t);
            string prefix = t.Date == now.Date ? "" : (t.Date == now.Date.AddDays(1) ? "غدًا • " : Util.When(t) + " • ");
            sub = prefix + "بعد " + Util.Span(t - now);
        }

        // ---------------- الجدولة ----------------
        static bool InRange(int m, int from, int to)
        {
            if (from == to) return false;
            if (from < to) return m >= from && m < to;
            return m >= from || m < to;
        }

        bool InQuiet(int m)
        {
            return (S.Quiet1On && InRange(m, S.Quiet1From, S.Quiet1To)) ||
                   (S.Quiet2On && InRange(m, S.Quiet2From, S.Quiet2To));
        }

        DateTime ComputeNextRegular(DateTime from)
        {
            int iv = Math.Max(5, S.IntervalMin);
            int end = S.EndMin > S.StartMin ? S.EndMin : 1439;
            for (int d = 0; d < 9; d++)
            {
                DateTime day = from.Date.AddDays(d);
                if (!S.Days[(int)day.DayOfWeek]) continue;
                for (int m = S.StartMin; m <= end; m += iv)
                {
                    DateTime t = day.AddMinutes(m);
                    if (t <= from) continue;
                    if (t < S.PauseUntil) continue;
                    if (InQuiet(m)) continue;
                    return t;
                }
            }
            return DateTime.MaxValue;
        }

        DateTime ComputeNextSpecial(DateTime from, out int kind)
        {
            kind = 0;
            DateTime best = DateTime.MaxValue;
            for (int d = 0; d < 3; d++)
            {
                DateTime day = from.Date.AddDays(d);
                if (S.MorningOn)
                {
                    DateTime t = day.AddMinutes(S.MorningMin);
                    if (t > from && t >= S.PauseUntil && t < best) { best = t; kind = 1; }
                }
                if (S.EveningOn)
                {
                    DateTime t = day.AddMinutes(S.EveningMin);
                    if (t > from && t >= S.PauseUntil && t < best) { best = t; kind = 2; }
                }
            }
            return best;
        }

        public void Reschedule()
        {
            DateTime now = DateTime.Now;
            pending = false;
            NextRegular = ComputeNextRegular(now);
            NextSpecial = ComputeNextSpecial(now, out nextSpecialKind);
            ArmTimer();
            UpdateStatus();
        }

        void ArmTimer()
        {
            if (exiting) return;
            timer.Stop();
            DateTime t = NextRegular < NextSpecial ? NextRegular : NextSpecial;
            double ms = 30000;
            if (t != DateTime.MaxValue)
            {
                double d = (t - DateTime.Now).TotalMilliseconds;
                if (d < ms) ms = d;
            }
            if (ms < 500) ms = 500;
            timer.Interval = (int)ms;
            timer.Start();
        }

        void OnTick(object sender, EventArgs e)
        {
            timer.Stop();
            try
            {
                DateTime now = DateTime.Now;
                bool shownSpecial = false;

                if (NextSpecial <= now)
                {
                    if ((now - NextSpecial).TotalMinutes <= 30 && !IsPaused)
                    {
                        ShowSpecial(nextSpecialKind);
                        shownSpecial = true;
                    }
                    NextSpecial = ComputeNextSpecial(now, out nextSpecialKind);
                }

                if (pending || NextRegular <= now)
                {
                    bool due = pending || (now - NextRegular).TotalMinutes <= 10; // لو الجهاز كان نايم، مانعرضش تذكيرات قديمة
                    if (due && !shownSpecial && !IsPaused)
                    {
                        int slot = pending ? pendingSlot : NextRegular.Hour * 60 + NextRegular.Minute;
                        if (S.FullScreenMode != 0 && Native.IsUserBusy())
                        {
                            pending = S.FullScreenMode == 1;
                            pendingSlot = slot;
                        }
                        else
                        {
                            pending = false;
                            MarkShown(slot);
                            ShowDhikr(true);
                        }
                    }
                    else pending = false;
                    if (NextRegular <= now) NextRegular = ComputeNextRegular(now);
                }
            }
            catch (Exception ex) { Store.Log(ex); }
            ArmTimer();
            UpdateStatus();
        }

        void OnSystemChange(object sender, EventArgs e)
        {
            try { invoker.BeginInvoke((MethodInvoker)Reschedule); } catch { }
        }

        void OnPowerChange(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) OnSystemChange(sender, e);
        }

        public void PauseFor(int minutes)
        {
            S.PauseUntil = DateTime.Now.AddMinutes(minutes);
            S.Save();
            Reschedule();
        }

        public void PauseUntilTomorrow()
        {
            S.PauseUntil = DateTime.Today.AddDays(1).AddMinutes(S.StartMin);
            S.Save();
            Reschedule();
        }

        public void Resume()
        {
            S.PauseUntil = DateTime.MinValue;
            S.Save();
            Reschedule();
        }

        public void SettingsChanged()
        {
            S.Validate();
            S.Save();
            Reschedule();
        }

        void UpdateStatus()
        {
            if (tray != null)
            {
                string big, sub;
                Describe(out big, out sub);
                string tip = Program.AppName + "\n" + (IsPaused ? sub : (big == "—" ? sub : "التذكير القادم: " + big));
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                try { tray.Text = tip; } catch { }
            }
            if (main != null && !main.IsDisposed) main.RefreshHome();
        }

        // ---------------- العرض ----------------
        Dhikr Pick()
        {
            List<Dhikr> list = new List<Dhikr>();
            foreach (Dhikr d in All) if (d.Enabled) list.Add(d);
            if (list.Count == 0) return null;
            Dhikr pick;
            if (S.RandomOrder)
            {
                int i = rnd.Next(list.Count);
                if (list.Count > 1 && list[i].Id == lastId)
                    i = (i + 1 + rnd.Next(list.Count - 1)) % list.Count;
                pick = list[i];
            }
            else
            {
                int i = S.SeqIndex % list.Count;
                pick = list[i];
                S.SeqIndex = (i + 1) % list.Count;
            }
            lastId = pick.Id;
            return pick;
        }

        public void ShowDhikr(bool scheduled)
        {
            Dhikr d = Pick();
            PopupData p = new PopupData();
            if (d == null)
            {
                p.Title = "تنبيه";
                p.Text = "لا توجد أذكار مفعّلة. يمكن تفعيلها من «مكتبة الأذكار».";
                p.Plain = true;
            }
            else
            {
                p.Title = "ذِكْر";
                p.Text = d.Text;
                p.Source = d.Source;
                p.Virtue = d.Virtue;
            }
            ShowPopup(p);
            if (scheduled && d != null) CountOne();
            else if (!S.RandomOrder) S.Save();
        }

        void ShowSpecial(int kind)
        {
            PopupData p = new PopupData();
            if (kind == 1)
            {
                p.Title = "أذكار الصباح";
                p.Text = "حان وقت أذكار الصباح";
                p.Virtue = "«فَاذْكُرُونِي أَذْكُرْكُمْ» — سورة البقرة: 152";
            }
            else
            {
                p.Title = "أذكار المساء";
                p.Text = "حان وقت أذكار المساء";
                p.Virtue = "«أَلَا بِذِكْرِ اللَّهِ تَطْمَئِنُّ الْقُلُوبُ» — سورة الرعد: 28";
            }
            p.Special = true;
            ShowPopup(p);
        }

        void ShowPopup(PopupData data)
        {
            if (popup != null && !popup.IsDisposed) popup.CloseNow();
            PopupForm f = new PopupForm(S, data, LargeIcon());
            popup = f;
            f.FormClosed += delegate(object s, FormClosedEventArgs e)
            {
                if (popup == s) popup = null;
                try { invoker.BeginInvoke((MethodInvoker)Native.Trim); } catch { }
            };
            f.ShowPopup();
            Sounds.Play(S.Sound, S.Volume);
        }

        void CountOne()
        {
            string today = Util.DateKey(DateTime.Today);
            if (S.StatsDate != today)
            {
                string yesterday = Util.DateKey(DateTime.Today.AddDays(-1));
                S.Streak = (S.StatsDate == yesterday && S.TodayCount > 0) ? S.Streak + 1 : 1;
                S.StatsDate = today;
                S.TodayCount = 0;
            }
            S.TodayCount++;
            S.TotalCount++;
            SaveHistory();
            S.Save();
        }

        public void ResetStats()
        {
            S.StatsDate = ""; S.TodayCount = 0; S.TotalCount = 0; S.Streak = 0; S.History = ""; S.ShownToday = "";
            S.Save();
            UpdateStatus();
        }

        public void SaveAdhkar()
        {
            DhikrStore.Save(S, All);
        }

        // ---------------- النوافذ ----------------
        public void ShowMain()
        {
            OpenMain(0, Rectangle.Empty, FormWindowState.Normal);
        }

        bool reopening;

        void OpenMain(int page, Rectangle bounds, FormWindowState state)
        {
            if (exiting) return;
            if (main == null || main.IsDisposed)
            {
                main = new MainForm(this, page);
                if (!bounds.IsEmpty)
                {
                    main.StartPosition = FormStartPosition.Manual;
                    main.Bounds = bounds;
                }
                if (state == FormWindowState.Maximized) main.WindowState = state;
                main.FormClosed += delegate(object s, FormClosedEventArgs e)
                {
                    if (main == s) main = null;
                    if (!S.TrayHintShown && !exiting && !reopening)
                    {
                        S.TrayHintShown = true;
                        S.Save();
                        tray.ShowBalloonTip(6000, Program.AppName, "البرنامج ما زال يعمل في الخلفية، وأيقونته موجودة بجانب الساعة أسفل الشاشة.", ToolTipIcon.Info);
                    }
                    try { invoker.BeginInvoke((MethodInvoker)Native.Trim); } catch { }
                };
                main.Show();
            }
            else
            {
                if (main.WindowState == FormWindowState.Minimized) main.WindowState = FormWindowState.Normal;
                main.Show();
            }
            main.Activate();
        }

        // يعيد فتح النافذة على نفس الصفحة ونفس المكان (بعد تغيير الثيم مثلًا)
        public void ReopenMain(int page)
        {
            invoker.BeginInvoke((MethodInvoker)delegate
            {
                Rectangle b = Rectangle.Empty;
                FormWindowState st = FormWindowState.Normal;
                if (main != null && !main.IsDisposed)
                {
                    st = main.WindowState == FormWindowState.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
                    b = main.WindowState == FormWindowState.Normal ? main.Bounds : main.RestoreBounds;
                    reopening = true;
                    main.Close();
                    reopening = false;
                }
                OpenMain(page, b, st);
            });
        }

        public void ApplyTheme()
        {
            Theme.Apply(S.ThemeIndex, S.Accent);
            if (menu != null) ColorMenu(menu.Items);
        }

        // ---------------- بيانات لوحة المعلومات ----------------
        public List<int> SlotsToday()
        {
            List<int> list = new List<int>();
            DateTime today = DateTime.Today;
            if (!S.Days[(int)today.DayOfWeek]) return list;
            int iv = Math.Max(5, S.IntervalMin);
            int end = S.EndMin > S.StartMin ? S.EndMin : 1439;
            for (int m = S.StartMin; m <= end; m += iv)
                if (!InQuiet(m)) list.Add(m);
            return list;
        }

        public int PlannedToday() { return SlotsToday().Count; }

        // المواعيد اللي ظهر فيها تذكير فعلًا النهارده
        public HashSet<int> ShownSlots()
        {
            HashSet<int> set = new HashSet<int>();
            string v = S.ShownToday ?? "";
            string today = Util.DateKey(DateTime.Today);
            if (!v.StartsWith(today + ":", StringComparison.Ordinal)) return set;
            foreach (string part in v.Substring(today.Length + 1).Split(new char[] { '-' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int m;
                if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out m) && m >= 0 && m < 1440) set.Add(m);
            }
            return set;
        }

        void MarkShown(int minute)
        {
            HashSet<int> set = ShownSlots();
            set.Add(minute);
            List<int> list = new List<int>(set);
            list.Sort();
            StringBuilder sb = new StringBuilder(Util.DateKey(DateTime.Today)).Append(':');
            foreach (int m in list) sb.Append(m.ToString(CultureInfo.InvariantCulture)).Append('-');
            S.ShownToday = sb.ToString();
        }

        public string NextLabel()
        {
            DateTime t = NextRegular < NextSpecial ? NextRegular : NextSpecial;
            if (t == DateTime.MaxValue) return "يُرجى مراجعة المواعيد";
            string kind = NextSpecial < NextRegular ? (nextSpecialKind == 1 ? "أذكار الصباح" : "أذكار المساء") : "ذكر";
            string day = t.Date == DateTime.Today ? "اليوم" : (t.Date == DateTime.Today.AddDays(1) ? "غدًا" : Util.DayName(t));
            return kind + " • " + day;
        }

        public string NextChip()
        {
            DateTime t = NextRegular < NextSpecial ? NextRegular : NextSpecial;
            if (t == DateTime.MaxValue) return "لا يوجد";
            TimeSpan d = t - DateTime.Now;
            int mins = (int)Math.Ceiling(d.TotalMinutes);
            if (mins < 1) return "الآن";
            if (mins < 60) return "بعد " + mins + " د";
            if (mins < 24 * 60) return "بعد " + (mins / 60) + " س" + (mins % 60 > 0 ? " " + (mins % 60) + " د" : "");
            return "بعد " + (mins / 1440) + " يوم";
        }

        Dictionary<string, int> History()
        {
            Dictionary<string, int> h = new Dictionary<string, int>();
            foreach (string part in (S.History ?? "").Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int i = part.IndexOf(':');
                int v;
                if (i > 0 && int.TryParse(part.Substring(i + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v >= 0)
                    h[part.Substring(0, i)] = v;
            }
            return h;
        }

        public int[] Last7()
        {
            Dictionary<string, int> h = History();
            int[] r = new int[7];
            for (int i = 0; i < 7; i++)
            {
                DateTime day = DateTime.Today.AddDays(i - 6);
                int v;
                if (i == 6) r[i] = TodayCount;
                else if (h.TryGetValue(Util.DateKey(day), out v)) r[i] = v;
            }
            return r;
        }

        public int WeekTotal()
        {
            int sum = 0;
            foreach (int v in Last7()) sum += v;
            return sum;
        }

        void SaveHistory()
        {
            Dictionary<string, int> h = History();
            h[Util.DateKey(DateTime.Today)] = S.TodayCount;
            StringBuilder sb = new StringBuilder();
            for (int i = 30; i >= 0; i--)
            {
                string k = Util.DateKey(DateTime.Today.AddDays(-i));
                int v;
                if (h.TryGetValue(k, out v)) sb.Append(k).Append(':').Append(v.ToString(CultureInfo.InvariantCulture)).Append(',');
            }
            S.History = sb.ToString();
        }

        public void ExitApp()
        {
            if (exiting) return;
            exiting = true;
            try
            {
                timer.Stop();
                timer.Dispose();
                SystemEvents.TimeChanged -= OnSystemChange;
                SystemEvents.PowerModeChanged -= OnPowerChange;
                if (waitReg != null) waitReg.Unregister(null);
                if (popup != null && !popup.IsDisposed) popup.CloseNow();
                if (main != null && !main.IsDisposed) main.Close();
                Sounds.Stop();
                S.Save();
                tray.Visible = false;
                tray.Dispose();
                menu.Dispose();
                invoker.Dispose();
            }
            catch (Exception ex) { Store.Log(ex); }
            ExitThread();
        }
    }

    class DarkMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Accent; } }
        public override Color MenuItemSelected { get { return Theme.CardHi; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.CardHi; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.CardHi; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.CardHi; } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.CardHi; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Card; } }
    }

    // =================================================================
    //  نافذة التذكير المنبثقة
    // =================================================================
    class PopupData
    {
        public string Title = "";
        public string Text = "";
        public string Source = "";
        public string Virtue = "";
        public bool Special;
        public bool Plain;
    }

    class PopupForm : Form
    {
        public static readonly string[] StyleNames = { "بطاقة كاملة", "بطاقة مختصرة", "شريط رفيع (الذكر فقط)" };

        readonly Settings S;
        readonly PopupData D;
        readonly float sc;
        readonly int style;          // 0 بطاقة كاملة، 1 بطاقة مختصرة، 2 شريط رفيع
        readonly System.Windows.Forms.Timer tick;
        readonly Stopwatch watch = new Stopwatch();
        readonly Font fText, fTitle, fSmall;
        readonly Icon icon;
        string text, source, virtue;
        Rectangle textRect, srcRect, virRect, closeRect, barRect, iconRect;
        int headerBottom, radius;
        double totalMs;
        bool closing, closeHover, fadeDone;

        // ألوان الإشعار (نفس ثيم البرنامج أو ثيم خاص بالإشعار)
        readonly Color cBg, cText, cMuted, cGold, cAccent;

        // حركة الدخول والخروج
        readonly Stopwatch anim = new Stopwatch();
        Point finalLoc;
        int slideDy;
        const double InMs = 340, OutMs = 230;

        const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter |
            TextFormatFlags.RightToLeft | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl;

        public PopupForm(Settings s, PopupData d, Icon ico)
        {
            S = s; D = d; icon = ico;
            style = Math.Max(0, Math.Min(2, s.PopupStyle));
            int pt = s.PopupThemeMode == 1 ? s.PopupTheme : s.ThemeIndex;
            int pa = s.PopupThemeMode == 1 ? s.PopupAccent : s.Accent;
            Color[] pal = Theme.PaletteOf(pt);
            cBg = pal[0]; cText = pal[6]; cMuted = pal[7]; cGold = pal[8];
            cAccent = Theme.AccentOf(pa, pt);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = cBg;
            DoubleBuffered = true;
            Opacity = 0;
            Text = Program.AppName;

            float[] cardSizes = { 14f, 17f, 21f, 26f };
            float[] slimSizes = { 12f, 14f, 16f, 19f };
            float size = style == 2 ? slimSizes[S.FontSize] : cardSizes[S.FontSize];
            int fi = d.Plain ? 1 : Theme.ResolveFont(S.DhikrFont);
            size *= Theme.FontScale(fi);
            if (d.Plain) size = 12f;
            fText = new Font(Theme.DhikrFonts[fi], size, FontStyle.Regular);
            fTitle = new Font("Segoe UI Semibold", 10.5f);
            fSmall = new Font("Segoe UI", 9.5f);

            text = S.ShowTashkeel ? d.Text : Util.StripTashkeel(d.Text);
            // خطوط النسخ مسافتها ضيقة جنب التشكيل، فنوسّع المسافة بين الكلمات علشان ماتلزقش في بعض
            if (fi != 1) text = text.Replace(" ", "  ");
            source = (S.ShowSource || d.Special) ? d.Source : "";
            virtue = (S.ShowVirtue || d.Special) ? d.Virtue : "";
            if (!S.ShowTashkeel) virtue = Util.StripTashkeel(virtue);
            if (style == 1) virtue = "";
            if (style == 2) { source = ""; virtue = ""; }

            totalMs = S.DurationSec * 1000.0;
            DoLayoutAndPosition();

            tick = new System.Windows.Forms.Timer();
            tick.Interval = 15;
            tick.Tick += OnTick;
        }

        int P(float v) { return (int)Math.Round(v * sc); }

        // أصغر عرض يحافظ على نفس عدد السطور: كده السطور تبقى متوازنة ومفيش كلمة لوحدها في سطر
        int BalancedWidth(string t, Font f, int maxW)
        {
            if (string.IsNullOrEmpty(t) || maxW < 40) return maxW;
            Size full = TextRenderer.MeasureText(t, f, new Size(maxW, 5000), Wrap);
            int lo = maxW / 3, hi = maxW;
            while (hi - lo > 3)
            {
                int mid = (lo + hi) / 2;
                Size m = TextRenderer.MeasureText(t, f, new Size(mid, 5000), Wrap);
                if (m.Height <= full.Height) hi = mid; else lo = mid;
            }
            return Math.Min(maxW, hi + P(8));
        }

        void DoLayoutAndPosition()
        {
            Screen scr = PickScreen();
            Rectangle wa = scr.WorkingArea;
            if (style == 2) LayoutSlim(wa);
            else LayoutCard();

            int W = Width, H = Height;
            int m = P(16), x, top;
            switch (S.Position)
            {
                case 1: x = wa.Left + m; top = wa.Bottom - H - m; break;
                case 2: x = wa.Right - W - m; top = wa.Top + m; break;
                case 3: x = wa.Left + m; top = wa.Top + m; break;
                case 4: x = wa.Left + (wa.Width - W) / 2; top = wa.Top + m; break;
                case 5: x = wa.Left + (wa.Width - W) / 2; top = wa.Top + (wa.Height - H) / 2; break;
                default: x = wa.Right - W - m; top = wa.Bottom - H - m; break;
            }
            finalLoc = new Point(x, top);
            // اتجاه الزحلقة حسب مكان الإشعار: من تحت لفوق لو تحت، ومن فوق لتحت لو فوق
            if (S.Position == 0 || S.Position == 1) slideDy = P(34);
            else if (S.Position == 5) slideDy = P(22);
            else slideDy = -P(34);
            Location = new Point(x, top + slideDy);
        }

        // البطاقة (كاملة أو مختصرة)
        void LayoutCard()
        {
            bool full = style == 0;
            int W = P(full ? 470 : 400), pad = P(full ? 24 : 18);
            int inset = full ? 0 : P(22);              // مساحة لزر الإغلاق في البطاقة المختصرة
            int cw = W - pad * 2 - inset * 2;
            int y;
            if (full)
            {
                headerBottom = pad + P(30);
                y = headerBottom + P(16);
                closeRect = new Rectangle(pad - P(8), pad - P(2), P(30), P(30));
            }
            else
            {
                headerBottom = 0;
                y = pad;
                closeRect = new Rectangle(P(8), P(8), P(26), P(26));
            }

            int bw = BalancedWidth(text, fText, cw);
            Size ts = TextRenderer.MeasureText(text, fText, new Size(bw, 5000), Wrap);
            textRect = new Rectangle(pad + inset + (cw - bw) / 2, y, bw, ts.Height + P(4));
            y = textRect.Bottom + P(full ? 12 : 8);

            if (!string.IsNullOrEmpty(source))
            {
                Size ss = TextRenderer.MeasureText(source, fSmall, new Size(cw, 2000), Wrap);
                srcRect = new Rectangle(pad + inset, y, cw, ss.Height);
                y = srcRect.Bottom + P(6);
            }
            if (!string.IsNullOrEmpty(virtue))
            {
                int vw = BalancedWidth(virtue, fSmall, cw);
                Size vs = TextRenderer.MeasureText(virtue, fSmall, new Size(vw, 2000), Wrap);
                virRect = new Rectangle(pad + inset + (cw - vw) / 2, y, vw, vs.Height);
                y = virRect.Bottom + P(6);
            }
            y += pad - P(4);
            int H = Math.Max(y, P(full ? 150 : 84));
            if (!full && H > y)
            {
                // توسيط النص رأسيًا في البطاقة المختصرة
                int shift = (H - y) / 2;
                textRect.Offset(0, shift);
                srcRect.Offset(0, shift);
            }
            Size = new Size(W, H);
            radius = P(16);
            barRect = new Rectangle(0, H - P(4), W, P(4));
        }

        // الشريط الرفيع: سطر واحد بالعرض فيه الذكر فقط
        void LayoutSlim(Rectangle wa)
        {
            int padX = P(16), padY = P(9), side = P(30);
            int maxW = Math.Min(P(920), wa.Width - P(32));
            TextFormatFlags one = TextFormatFlags.SingleLine | TextFormatFlags.RightToLeft | TextFormatFlags.NoPadding;
            Size ts = TextRenderer.MeasureText(text, fText, new Size(10000, 1000), one);
            int W = ts.Width + padX * 2 + side * 2 + P(8);
            if (W < P(340)) W = P(340);
            if (W > maxW) W = maxW;
            int cw = W - padX * 2 - side * 2;
            int tw = BalancedWidth(text, fText, cw);
            Size wrapped = TextRenderer.MeasureText(text, fText, new Size(tw, 5000), Wrap);
            int H = wrapped.Height + padY * 2 + P(3);
            if (H < P(40)) H = P(40);
            textRect = new Rectangle(padX + side + (cw - tw) / 2, (H - P(3) - wrapped.Height) / 2, tw, wrapped.Height);
            iconRect = new Rectangle(W - padX - P(20), (H - P(3) - P(20)) / 2, P(20), P(20));
            closeRect = new Rectangle(padX - P(4), (H - P(3) - P(26)) / 2, P(26), P(26));
            barRect = new Rectangle(0, H - P(3), W, P(3));
            Size = new Size(W, H);
            radius = Math.Min(H / 2, P(20));
        }

        Screen PickScreen()
        {
            Screen[] all = Screen.AllScreens;
            if (S.MonitorMode == 1) return Screen.FromPoint(Cursor.Position);
            if (S.MonitorMode >= 2 && S.MonitorMode - 2 < all.Length) return all[S.MonitorMode - 2];
            return Screen.PrimaryScreen;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008; // NOACTIVATE | TOOLWINDOW | TOPMOST
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            using (GraphicsPath p = Theme.Round(new RectangleF(0, 0, Width, Height), radius))
                Region = new Region(p);
        }

        public void ShowPopup()
        {
            Location = new Point(finalLoc.X, finalLoc.Y + slideDy);
            Opacity = 0;
            Show();
            watch.Start();
            anim.Restart();
            tick.Interval = 15;
            tick.Start();
        }

        public void CloseNow()
        {
            closing = true;
            tick.Stop();
            Close();
        }

        void BeginClose()
        {
            if (closing) return;
            closing = true;
            anim.Restart();
            tick.Interval = 15;
            tick.Start();
        }

        void OnTick(object sender, EventArgs e)
        {
            double ms = anim.Elapsed.TotalMilliseconds;
            if (closing)
            {
                // خروج: تسارع ناعم (ease-in) مع اختفاء تدريجي، ويرجع ناحية المكان اللي جه منه
                double t = Math.Min(1.0, ms / OutMs);
                double k = t * t * t;
                Opacity = Math.Max(0.0, 0.98 * (1.0 - k));
                Location = new Point(finalLoc.X, finalLoc.Y + (int)Math.Round(slideDy * 0.6 * k));
                if (t >= 1.0) { tick.Stop(); Close(); }
                return;
            }
            if (!fadeDone)
            {
                // دخول: تباطؤ ناعم (ease-out cubic) — سريع في الأول وبيهدى وهو بيوصل
                double t = Math.Min(1.0, ms / InMs);
                double k = 1.0 - Math.Pow(1.0 - t, 3);
                Opacity = 0.98 * k;
                Location = new Point(finalLoc.X, finalLoc.Y + (int)Math.Round(slideDy * (1.0 - k)));
                if (t >= 1.0) { fadeDone = true; Location = finalLoc; tick.Interval = 40; }
            }
            if (S.StayUntilClosed)
            {
                if (fadeDone) tick.Stop(); // مفيش حاجة تانية نعملها لحد ما المستخدم يقفله
                return;
            }
            bool inside = Bounds.Contains(Cursor.Position);
            if (inside && watch.IsRunning) { watch.Stop(); Invalidate(barRect); }
            else if (!inside && !watch.IsRunning) watch.Start();
            if (watch.ElapsedMilliseconds >= totalMs) BeginClose();
            else if (watch.IsRunning) Invalidate(barRect);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = ClientRectangle;
            if (r.Width < 2 || r.Height < 2) return;

            // الخلفية والزخرفة
            Color top = Theme.Blend(cBg, cAccent, style == 2 ? 0.10f : 0.13f);
            using (LinearGradientBrush lg = new LinearGradientBrush(r, top, cBg, style == 2 ? 0f : 70f)) g.FillRectangle(lg, r);
            Theme.DrawPattern(g, r, Color.FromArgb(style == 2 ? 16 : 20, cGold), P(style == 2 ? 40 : 58));

            if (style == 0)
            {
                // شريط علوي
                using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, 0, r.Width, P(3)), cGold, cAccent, 0f))
                    g.FillRectangle(lg, 0, 0, r.Width, P(3));

                // العنوان + الأيقونة (على اليمين)
                int pad = P(24);
                int iconSize = P(26);
                Rectangle hdrIcon = new Rectangle(r.Width - pad - iconSize, pad, iconSize, iconSize);
                if (icon != null) g.DrawIcon(icon, hdrIcon);
                Rectangle titleRect = new Rectangle(pad + P(30), pad, hdrIcon.Left - P(10) - pad - P(30), iconSize);
                TextRenderer.DrawText(g, D.Title, fTitle, titleRect, D.Special ? cGold : cAccent, Theme.RightLine);

                // فاصل مزخرف
                int ly = headerBottom + P(6);
                using (Pen pen = new Pen(Color.FromArgb(70, cGold), 1f))
                {
                    g.DrawLine(pen, pad, ly, r.Width / 2 - P(10), ly);
                    g.DrawLine(pen, r.Width / 2 + P(10), ly, r.Width - pad, ly);
                }
                float cx = r.Width / 2f, dd = P(5);
                using (SolidBrush b = new SolidBrush(cGold))
                    g.FillPolygon(b, new PointF[] { new PointF(cx, ly - dd), new PointF(cx + dd, ly), new PointF(cx, ly + dd), new PointF(cx - dd, ly) });
            }
            else if (style == 2)
            {
                if (icon != null) g.DrawIcon(icon, iconRect);
            }

            // زر الإغلاق
            if (closeHover)
                using (SolidBrush b = new SolidBrush(Color.FromArgb(40, cText))) g.FillEllipse(b, closeRect);
            TextRenderer.DrawText(g, "", Theme.IconSmall, closeRect, closeHover ? cText : cMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // النص
            TextRenderer.DrawText(g, text, fText, textRect, cText, Wrap);
            if (!string.IsNullOrEmpty(source)) TextRenderer.DrawText(g, source, fSmall, srcRect, cGold, Wrap);
            if (!string.IsNullOrEmpty(virtue)) TextRenderer.DrawText(g, virtue, fSmall, virRect, cMuted, Wrap);

            // شريط الوقت المتبقي
            if (!S.StayUntilClosed && totalMs > 0)
            {
                double left = 1.0 - Math.Min(1.0, watch.ElapsedMilliseconds / totalMs);
                int w = (int)(r.Width * left);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(35, cText))) g.FillRectangle(b, barRect);
                using (SolidBrush b = new SolidBrush(watch.IsRunning ? cAccent : cGold))
                    g.FillRectangle(b, r.Width - w, barRect.Y, w, barRect.Height);
            }

            // إطار ناعم
            using (GraphicsPath p = Theme.Round(new RectangleF(0.5f, 0.5f, r.Width - 1.5f, r.Height - 1.5f), radius))
            using (Pen pen = new Pen(Color.FromArgb(110, cAccent), 1.2f))
                g.DrawPath(pen, p);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool h = closeRect.Contains(e.Location);
            if (h != closeHover) { closeHover = h; Cursor = h ? Cursors.Hand : Cursors.Default; Invalidate(closeRect); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (closeHover) { closeHover = false; Invalidate(closeRect); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Right || (e.Button == MouseButtons.Left && closeRect.Contains(e.Location)))
                BeginClose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tick.Dispose();
                fText.Dispose();
                fTitle.Dispose();
                fSmall.Dispose();
                if (icon != null) icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // =================================================================
    //  عناصر واجهة مخصصة
    // =================================================================
    class ToggleSwitch : Control
    {
        bool on;
        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Size = new Size(48, 26);
            Cursor = Cursors.Hand;
            BackColor = Theme.Card;
            TabStop = true;
        }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e) { Focus(); Checked = !Checked; base.OnClick(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { Checked = !Checked; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(1, 1, Width - 3, Height - 3);
            using (GraphicsPath p = Theme.Round(r, r.Height / 2))
            {
                using (SolidBrush b = new SolidBrush(on ? Theme.Accent : Theme.Input)) g.FillPath(b, p);
                using (Pen pen = new Pen(Focused ? Theme.Gold : (on ? Theme.Accent : Theme.Border), 1f)) g.DrawPath(pen, p);
            }
            float d = r.Height - 8;
            float x = on ? r.X + 4 : r.Right - d - 4; // اتجاه عربي: التشغيل = الدائرة على الشمال
            using (SolidBrush b = new SolidBrush(on ? Theme.AccentInk : Theme.Muted)) g.FillEllipse(b, x, r.Y + 4, d, d);
        }
    }

    class TextBlock : Control
    {
        public string Title, Hint;

        public TextBlock(string title, string hint)
        {
            Title = title; Hint = hint;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            int th = Theme.UIBold.Height;
            int hh = string.IsNullOrEmpty(Hint) ? 0 : Theme.Small.Height + 3;
            int y = (Height - th - hh) / 2;
            TextRenderer.DrawText(g, Title, Theme.UIBold, new Rectangle(0, y, Width, th), Theme.Text, Theme.RightLine);
            if (hh > 0)
                TextRenderer.DrawText(g, Hint, Theme.Small, new Rectangle(0, y + th + 3, Width, Theme.Small.Height), Theme.Muted, Theme.RightLine);
        }
    }

    class RowPanel : Panel
    {
        public const int Gap = 8;

        public RowPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Bg;
            Padding = new Padding(16, 8, 18, 8 + Gap);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - Gap - 1.5f);
            if (r.Width < 4 || r.Height < 4) return;
            using (GraphicsPath p = Theme.Round(r, 12))
            {
                using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
        }
    }

    class NavButton : Control
    {
        public string Glyph;
        bool selected, hover;

        public NavButton(string text, string glyph)
        {
            Text = text; Glyph = glyph;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 48;
            Cursor = Cursors.Hand;
            BackColor = Theme.Side;
        }

        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Height / 48f;
            RectangleF box = new RectangleF(10 * s, 3 * s, Width - 20 * s, Height - 6 * s);
            if (selected || hover)
                using (GraphicsPath p = Theme.Round(box, 10 * s))
                using (SolidBrush b = new SolidBrush(selected ? Theme.CardHi : Theme.Card)) g.FillPath(b, p);
            if (selected)
                using (GraphicsPath p = Theme.Round(new RectangleF(Width - 14 * s, 13 * s, 4 * s, Height - 26 * s), 2 * s))
                using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);

            Color fg = selected ? Theme.Text : Theme.Muted;
            Rectangle iconRect = new Rectangle((int)(Width - 54 * s), 0, (int)(30 * s), Height);
            TextRenderer.DrawText(g, Glyph, Theme.Icon, iconRect, selected ? Theme.Accent : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Rectangle textRect = new Rectangle((int)(16 * s), 0, iconRect.Left - (int)(26 * s), Height);
            TextRenderer.DrawText(g, Text, selected ? Theme.UIBold : Theme.UI, textRect, fg, Theme.RightLine);
        }
    }

    class LogoPanel : Control
    {
        public LogoPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Side;
            Height = 120;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Height / 120f;
            Theme.DrawPattern(g, ClientRectangle, Color.FromArgb(14, Theme.Gold), (int)(44 * s));
            float d = 38 * s;
            RectangleF c = new RectangleF(Width - 26 * s - d, 30 * s, d, d);
            Theme.DrawCrescent(g, c, Theme.Gold, Theme.Side);
            Rectangle t1 = new Rectangle((int)(12 * s), (int)(26 * s), (int)(c.Left - 22 * s), (int)(28 * s));
            TextRenderer.DrawText(g, Program.AppName, Theme.Section, t1, Theme.Text, Theme.RightLine);
            Rectangle t2 = new Rectangle((int)(12 * s), (int)(54 * s), (int)(c.Left - 22 * s), (int)(22 * s));
            TextRenderer.DrawText(g, "أَلَا بِذِكْرِ اللَّهِ تَطْمَئِنُّ الْقُلُوبُ", Theme.Small, t2, Theme.Muted, Theme.RightLine);
            using (Pen pen = new Pen(Theme.Border)) g.DrawLine(pen, 18 * s, Height - 1, Width - 18 * s, Height - 1);
        }
    }

    // لوحة البيانات في الصفحة الرئيسية
    class Dashboard : Control
    {
        readonly TrayApp app;
        readonly float s;
        static readonly string[] ShortDays = { "أحد", "اثنين", "ثلاثاء", "أربعاء", "خميس", "جمعة", "سبت" };

        public Dashboard(TrayApp a)
        {
            app = a;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) s = g.DpiX / 96f;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Height = 640;
        }

        int P(float v) { return (int)Math.Round(v * s); }
        int Cols { get { return Width >= P(700) ? 4 : 2; } }
        int StatH { get { return P(148); } }
        int Gap { get { return P(14); } }
        int TimelineH { get { return P(150); } }
        int ChartH { get { return P(220); } }

        int Needed()
        {
            int rows = Cols == 4 ? 1 : 2;
            return rows * StatH + (rows - 1) * Gap + Gap + TimelineH + Gap + ChartH + P(6);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int n = Needed();
            if (Height != n) Height = n;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int W = Width;
            if (W < P(200)) return;
            int cols = Cols, gap = Gap;
            int cw = (W - gap * (cols - 1)) / cols;
            for (int i = 0; i < 4; i++)
            {
                int col = i % cols, row = i / cols;
                int x = W - (col + 1) * cw - col * gap;
                int y = row * (StatH + gap);
                DrawStat(g, i, new Rectangle(x, y, cw, StatH));
            }
            int y0 = (cols == 4 ? 1 : 2) * (StatH + gap);
            DrawTimeline(g, new Rectangle(0, y0, W, TimelineH));
            DrawChart(g, new Rectangle(0, y0 + TimelineH + gap, W, ChartH));
        }

        // ---------------- الكروت الأربعة ----------------
        void DrawStat(Graphics g, int i, Rectangle r)
        {
            Theme.CardBg(g, r, P(16), i == 0 ? 0.18f : 0f);
            int pad = P(18);
            Rectangle titleR = new Rectangle(r.X + pad, r.Y + pad, r.Width - pad * 2, P(22));
            Rectangle bigR = new Rectangle(r.X + pad, r.Y + P(48), r.Width - pad * 2, P(46));
            Rectangle footR = new Rectangle(r.X + pad, r.Bottom - pad - P(18), r.Width - pad * 2, P(18));

            if (i == 0)
            {
                Region old = g.Clip;
                using (GraphicsPath clip = Theme.Round(r, P(16))) g.SetClip(clip);
                Theme.DrawPattern(g, r, Color.FromArgb(18, Theme.Gold), P(46));
                g.Clip = old;
                old.Dispose();

                string big, sub;
                app.Describe(out big, out sub);
                TextRenderer.DrawText(g, "التذكير القادم", Theme.UI, titleR, Theme.Muted, Theme.RightLine);
                Theme.Chip(g, app.IsPaused ? "متوقف" : app.NextChip(), r.X + pad, r.Y + pad - P(2), app.IsPaused ? Theme.Gold : Theme.Accent, s);
                TextRenderer.DrawText(g, big, app.IsPaused ? Theme.Section : Theme.Stat, bigR, Theme.Text, Theme.RightLine);
                TextRenderer.DrawText(g, app.IsPaused ? sub : app.NextLabel(), Theme.Small, footR, app.IsPaused ? Theme.Gold : Theme.Muted, Theme.RightLine);
            }
            else if (i == 1)
            {
                int done = app.TodayCount, plan = app.PlannedToday();
                TextRenderer.DrawText(g, "تذكيرات اليوم", Theme.UI, titleR, Theme.Muted, Theme.RightLine);
                string v = plan > 0 ? done + " / " + plan : done.ToString(CultureInfo.InvariantCulture);
                // الأرقام تتكتب من الشمال لليمين علشان تظهر 0 / 29 مش 29 / 0
                TextRenderer.DrawText(g, v, Theme.Stat, bigR, Theme.Text,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                // دائرة التقدم
                double frac = plan > 0 ? Math.Min(1.0, (double)done / plan) : 0;
                float d = P(54), cx = r.X + pad + d / 2 + P(2), cy = bigR.Y + bigR.Height / 2f + P(6);
                RectangleF ring = new RectangleF(cx - d / 2, cy - d / 2, d, d);
                using (Pen track = new Pen(Theme.Input, P(6))) g.DrawEllipse(track, ring);
                if (frac > 0)
                    using (Pen arc = new Pen(Theme.Accent, P(6)))
                    {
                        arc.StartCap = LineCap.Round;
                        arc.EndCap = LineCap.Round;
                        g.DrawArc(arc, ring, -90, (float)(360 * frac));
                    }
                TextRenderer.DrawText(g, ((int)Math.Round(frac * 100)).ToString(CultureInfo.InvariantCulture) + "%", Theme.Small,
                    Rectangle.Round(ring), frac > 0 ? Theme.Text : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                TextRenderer.DrawText(g, plan > 0 ? "الهدف اليومي: " + plan + " تذكير" : "لا توجد مواعيد اليوم", Theme.Small, footR, Theme.Muted, Theme.RightLine);
            }
            else if (i == 2)
            {
                int streak = app.StreakDays;
                TextRenderer.DrawText(g, "أيام متتالية", Theme.UI, titleR, Theme.Muted, Theme.RightLine);
                if (app.TodayCount > 0) Theme.Chip(g, "نشِط اليوم", r.X + pad, r.Y + pad - P(2), Theme.Gold, s);
                TextRenderer.DrawText(g, streak.ToString(CultureInfo.InvariantCulture), Theme.Stat, bigR, Theme.Text, Theme.RightLine);
                // نجمة ذهبية متوهجة
                float cx = r.X + pad + P(26), cy = bigR.Y + bigR.Height / 2f + P(4), rr = P(17);
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(Theme.IsLight ? 30 : 40, Theme.Gold)))
                    g.FillEllipse(glow, cx - rr * 1.6f, cy - rr * 1.6f, rr * 3.2f, rr * 3.2f);
                using (SolidBrush b = new SolidBrush(Theme.Gold)) g.FillPolygon(b, Theme.Star(cx, cy, rr, 8, 0.62f));
                TextRenderer.DrawText(g, "الثبات على الذكر", Theme.Small, footR, Theme.Muted, Theme.RightLine);
            }
            else
            {
                TextRenderer.DrawText(g, "هذا الأسبوع", Theme.UI, titleR, Theme.Muted, Theme.RightLine);
                TextRenderer.DrawText(g, app.WeekTotal().ToString(CultureInfo.InvariantCulture), Theme.Stat, bigR, Theme.Text, Theme.RightLine);
                // رسم مصغّر لأيام الأسبوع
                int[] wk = app.Last7();
                int wmax = 1;
                foreach (int q in wk) if (q > wmax) wmax = q;
                float sw = P(88), shh = P(40), sx = r.X + pad, sy = bigR.Y + P(4);
                float step = sw / 7f, bwid = step * 0.55f;
                Color dim = Theme.Blend(Theme.Card, Theme.Accent, Theme.IsLight ? 0.35f : 0.40f);
                for (int k = 0; k < 7; k++)
                {
                    float hh = wk[k] == 0 ? P(3) : Math.Max(P(5), shh * wk[k] / wmax);
                    float bx = sx + sw - (k + 1) * step + (step - bwid) / 2; // الأقدم يمين
                    using (GraphicsPath bp = Theme.Round(new RectangleF(bx, sy + shh - hh, bwid, hh), Math.Min(P(3), hh / 2)))
                    using (SolidBrush b = new SolidBrush(k == 6 ? Theme.Accent : dim)) g.FillPath(b, bp);
                }
                TextRenderer.DrawText(g, "الإجمالي الكلي: " + app.S.TotalCount, Theme.Small, footR, Theme.Muted, Theme.RightLine);
            }
        }

        // ---------------- رحلة الذكر اليوم ----------------
        static float X(int m, int start, int end, float left, float right)
        {
            if (end <= start) return right;
            double f = (double)(m - start) / (end - start);
            if (f < 0) f = 0;
            if (f > 1) f = 1;
            return (float)(right - f * (right - left)); // الوقت يمشي من اليمين للشمال
        }

        void DrawTimeline(Graphics g, Rectangle r)
        {
            Theme.CardBg(g, r, P(16), 0f);
            Settings S = app.S;
            int pad = P(20);
            TextRenderer.DrawText(g, "رحلة الذكر اليوم", Theme.Section, new Rectangle(r.X + pad, r.Y + P(14), r.Width - pad * 2, P(26)), Theme.Text, Theme.RightLine);

            DateTime now = DateTime.Now;
            bool active = S.Days[(int)now.DayOfWeek];
            int start = S.StartMin, end = S.EndMin > S.StartMin ? S.EndMin : 1439;
            List<int> slots = app.SlotsToday();
            HashSet<int> shown = app.ShownSlots();
            int shownCount = 0;
            foreach (int m in slots) if (shown.Contains(m)) shownCount++;
            Theme.Chip(g, "ظهر " + shownCount + " من " + slots.Count, r.X + pad, r.Y + P(15), Theme.Accent, s);

            float left = r.X + pad + P(14), right = r.Right - pad - P(14);
            float ty = r.Y + P(78);
            float th = P(6);
            RectangleF track = new RectangleF(left, ty - th / 2, right - left, th);
            using (GraphicsPath p = Theme.Round(track, th / 2))
            using (SolidBrush b = new SolidBrush(Theme.Input)) g.FillPath(b, p);

            if (!active)
            {
                TextRenderer.DrawText(g, "اليوم غير مفعّل في المواعيد", Theme.UI, new Rectangle(r.X, (int)ty + P(14), r.Width, P(24)), Theme.Muted, Theme.CenterLine);
                return;
            }

            // ساعات الهدوء
            using (SolidBrush qb = new SolidBrush(Color.FromArgb(Theme.IsLight ? 90 : 70, Theme.Gold)))
            {
                if (S.Quiet1On) DrawQuiet(g, qb, S.Quiet1From, S.Quiet1To, start, end, left, right, track);
                if (S.Quiet2On) DrawQuiet(g, qb, S.Quiet2From, S.Quiet2To, start, end, left, right, track);
            }

            // التقدم حتى الآن
            int nm = now.Hour * 60 + now.Minute;
            float xn = X(nm, start, end, left, right);
            if (xn < right - 1)
                using (GraphicsPath p = Theme.Round(new RectangleF(xn, track.Y, right - xn, th), th / 2))
                using (SolidBrush b = new SolidBrush(Theme.Blend(Theme.Input, Theme.Accent, 0.40f))) g.FillPath(b, p);

            // نقاط المواعيد
            int next = -1;
            foreach (int m in slots) if (m > nm) { next = m; break; }
            if (slots.Count <= 64)
            {
                float dr = P(4);
                foreach (int m in slots)
                {
                    float x = X(m, start, end, left, right);
                    bool wasShown = shown.Contains(m);
                    bool passed = m <= nm;
                    using (SolidBrush b = new SolidBrush(wasShown ? Theme.Accent : Theme.Card)) g.FillEllipse(b, x - dr, ty - dr, dr * 2, dr * 2);
                    using (Pen pen = new Pen(wasShown ? Theme.Accent : (passed ? Theme.Muted : Theme.Border), 1.5f)) g.DrawEllipse(pen, x - dr, ty - dr, dr * 2, dr * 2);
                }
            }
            if (next >= 0)
            {
                float x = X(next, start, end, left, right), nr = P(8);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(60, Theme.Accent))) g.FillEllipse(b, x - nr * 1.6f, ty - nr * 1.6f, nr * 3.2f, nr * 3.2f);
                using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillEllipse(b, x - nr, ty - nr, nr * 2, nr * 2);
                using (Pen pen = new Pen(Theme.Accent, 2.5f)) g.DrawEllipse(pen, x - nr, ty - nr, nr * 2, nr * 2);
                DrawTag(g, "القادم " + Util.Time(next), x, ty - P(32), Theme.Accent);
            }

            // أذكار الصباح والمساء
            if (S.MorningOn && S.MorningMin >= start && S.MorningMin <= end) Marker(g, X(S.MorningMin, start, end, left, right), ty, "الصباح");
            if (S.EveningOn && S.EveningMin >= start && S.EveningMin <= end) Marker(g, X(S.EveningMin, start, end, left, right), ty, "المساء");

            // البداية والنهاية
            int ly = (int)ty + P(16);
            TextRenderer.DrawText(g, Util.Time(start), Theme.Small, new Rectangle((int)right - P(90), ly, P(100), P(18)), Theme.Muted, Theme.RightLine);
            TextRenderer.DrawText(g, Util.Time(end), Theme.Small, new Rectangle((int)left - P(10), ly, P(100), P(18)), Theme.Muted, Theme.LeftLine);
            string legend = "النقطة الملوّنة = تذكير ظهر" + ((S.Quiet1On || S.Quiet2On) ? "   •   الذهبي = ساعات الهدوء" : "");
            TextRenderer.DrawText(g, legend, Theme.Small, new Rectangle(r.X, ly + P(22), r.Width, P(18)), Theme.Muted, Theme.CenterLine);
        }

        void DrawQuiet(Graphics g, Brush b, int from, int to, int start, int end, float left, float right, RectangleF track)
        {
            if (from == to) return;
            if (from < to) QuietSeg(g, b, from, to, start, end, left, right, track);
            else
            {
                QuietSeg(g, b, from, 1440, start, end, left, right, track);
                QuietSeg(g, b, 0, to, start, end, left, right, track);
            }
        }

        void QuietSeg(Graphics g, Brush b, int a, int z, int start, int end, float left, float right, RectangleF track)
        {
            int s0 = Math.Max(a, start), s1 = Math.Min(z, end);
            if (s1 <= s0) return;
            float x0 = X(s0, start, end, left, right), x1 = X(s1, start, end, left, right);
            g.FillRectangle(b, x1, track.Y - P(3), x0 - x1, track.Height + P(6));
        }

        void Marker(Graphics g, float x, float ty, string text)
        {
            float d = P(6);
            float y = ty + P(14);
            using (SolidBrush b = new SolidBrush(Theme.Gold))
                g.FillPolygon(b, new PointF[] { new PointF(x, y - d), new PointF(x + d, y), new PointF(x, y + d), new PointF(x - d, y) });
            DrawTag(g, text, x, y + P(8), Theme.Gold);
        }

        void DrawTag(Graphics g, string text, float cx, float y, Color c)
        {
            Size ts = TextRenderer.MeasureText(text, Theme.Small);
            int w = ts.Width + P(6);
            int x = (int)(cx - w / 2f);
            if (x < P(8)) x = P(8);
            if (x + w > Width - P(8)) x = Width - P(8) - w;
            TextRenderer.DrawText(g, text, Theme.Small, new Rectangle(x, (int)y, w, ts.Height), c, Theme.CenterLine);
        }

        // ---------------- آخر 7 أيام ----------------
        void DrawChart(Graphics g, Rectangle r)
        {
            Theme.CardBg(g, r, P(16), 0f);
            int pad = P(20);
            TextRenderer.DrawText(g, "آخر 7 أيام", Theme.Section, new Rectangle(r.X + pad, r.Y + P(14), r.Width - pad * 2, P(26)), Theme.Text, Theme.RightLine);
            int[] vals = app.Last7();
            int max = 1, sum = 0;
            foreach (int v in vals) { if (v > max) max = v; sum += v; }
            double avg = sum / 7.0;
            Theme.Chip(g, "المتوسط اليومي: " + avg.ToString("0.#", CultureInfo.InvariantCulture), r.X + pad, r.Y + P(15), Theme.Gold, s);

            int top = r.Y + P(58), bottom = r.Bottom - P(36);
            int left = r.X + pad, right = r.Right - pad;
            float slot = (right - left) / 7f;
            float bw = Math.Min(slot * 0.52f, P(46));
            float avail = bottom - top - P(20);
            using (Pen pen = new Pen(Theme.Border)) g.DrawLine(pen, left, bottom, right, bottom);
            Color other = Theme.Blend(Theme.Card, Theme.Accent, Theme.IsLight ? 0.40f : 0.45f);
            if (sum == 0)
            {
                // حالة البداية: مفيش بيانات لسه
                float mx = r.X + r.Width / 2f, my = top + (bottom - top) / 2f - P(14);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Theme.IsLight ? 60 : 45, Theme.Gold)))
                    g.FillPolygon(b, Theme.Star(mx, my, P(20), 8, 0.62f));
                TextRenderer.DrawText(g, "ستظهر إحصائياتك هنا بعد أول تذكير", Theme.UI,
                    new Rectangle(r.X, (int)(my + P(28)), r.Width, P(24)), Theme.Muted, Theme.CenterLine);
            }
            for (int i = 0; i < 7 && sum > 0; i++)
            {
                bool today = i == 6;
                float cx = right - (i + 0.5f) * slot; // الأقدم يمين والنهارده شمال
                float h = vals[i] == 0 ? P(3) : Math.Max(P(6), (float)(avail * vals[i] / max));
                RectangleF bar = new RectangleF(cx - bw / 2, bottom - h, bw, h);
                using (GraphicsPath p = Theme.Round(bar, Math.Min(P(8), h / 2)))
                using (SolidBrush b = new SolidBrush(today ? Theme.Accent : other)) g.FillPath(b, p);
                TextRenderer.DrawText(g, vals[i].ToString(CultureInfo.InvariantCulture), Theme.UIBold,
                    new Rectangle((int)(cx - slot / 2), (int)(bar.Y - P(22)), (int)slot, P(20)), today ? Theme.Accent : Theme.Text, Theme.CenterLine);
                DateTime day = DateTime.Today.AddDays(i - 6);
                TextRenderer.DrawText(g, today ? "اليوم" : ShortDays[(int)day.DayOfWeek], today ? Theme.UIBold : Theme.Small,
                    new Rectangle((int)(cx - slot / 2), bottom + P(8), (int)slot, P(20)), today ? Theme.Text : Theme.Muted, Theme.CenterLine);
            }
        }
    }

    // اختيار الثيم (معاينة مصغّرة)
    class ThemeSwatch : Control
    {
        public readonly int Index;
        public bool Selected;
        bool hover;

        public int AccentIndex;

        public ThemeSwatch(int index, int accent)
        {
            Index = index;
            AccentIndex = accent;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(176, 128);
            Margin = new Padding(8);
            Cursor = Cursors.Hand;
            BackColor = Theme.Bg;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Height / 128f;
            Color[] p = Theme.PaletteOf(Index);
            Color acc = Theme.AccentOf(AccentIndex, Index);
            RectangleF outer = new RectangleF(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = Theme.Round(outer, 14 * s))
            {
                using (SolidBrush b = new SolidBrush(p[0])) g.FillPath(b, path);
                Region old = g.Clip;
                g.SetClip(path);
                using (SolidBrush b = new SolidBrush(p[1])) g.FillRectangle(b, outer.Right - 40 * s, outer.Y, 40 * s, outer.Height);
                using (SolidBrush b = new SolidBrush(acc)) g.FillRectangle(b, outer.Right - 36 * s, 16 * s, 28 * s, 6 * s);
                using (SolidBrush b = new SolidBrush(p[7])) g.FillRectangle(b, outer.Right - 36 * s, 28 * s, 22 * s, 4 * s);
                using (GraphicsPath c1 = Theme.Round(new RectangleF(12 * s, 14 * s, outer.Width - 64 * s, 34 * s), 7 * s))
                using (SolidBrush b = new SolidBrush(p[2])) g.FillPath(b, c1);
                using (SolidBrush b = new SolidBrush(acc)) g.FillEllipse(b, 20 * s, 24 * s, 14 * s, 14 * s);
                using (SolidBrush b = new SolidBrush(p[6])) g.FillRectangle(b, 42 * s, 27 * s, 50 * s, 4 * s);
                using (SolidBrush b = new SolidBrush(p[7])) g.FillRectangle(b, 42 * s, 35 * s, 34 * s, 3 * s);
                using (GraphicsPath c2 = Theme.Round(new RectangleF(12 * s, 54 * s, outer.Width - 64 * s, 24 * s), 7 * s))
                using (SolidBrush b = new SolidBrush(p[2])) g.FillPath(b, c2);
                using (SolidBrush b = new SolidBrush(p[8])) g.FillRectangle(b, 20 * s, 64 * s, 60 * s, 4 * s);
                g.Clip = old;
                old.Dispose();
                using (Pen pen = new Pen(Selected ? Theme.Accent : (hover ? Theme.Muted : Theme.Border), Selected ? 2.5f : 1f)) g.DrawPath(pen, path);
            }
            Rectangle nameR = new Rectangle((int)(8 * s), (int)(88 * s), Width - (int)(16 * s), (int)(30 * s));
            TextRenderer.DrawText(g, Theme.ThemeNames[Index], Theme.UIBold, nameR, p[6], Theme.CenterLine);
            if (Selected)
            {
                float d = 22 * s;
                RectangleF cr = new RectangleF(8 * s, Height - d - 8 * s, d, d);
                using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, cr);
                using (Pen pen = new Pen(Theme.AccentInk, 2f))
                    g.DrawLines(pen, new PointF[] {
                        new PointF(cr.X + d * 0.27f, cr.Y + d * 0.52f), new PointF(cr.X + d * 0.44f, cr.Y + d * 0.68f), new PointF(cr.X + d * 0.74f, cr.Y + d * 0.34f) });
            }
        }

    }

    // اختيار اللون الأساسي
    class AccentSwatch : Control
    {
        public readonly int Index;
        public bool Selected;
        bool hover;

        public int ThemeIdx;

        public AccentSwatch(int index, int theme)
        {
            Index = index;
            ThemeIdx = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(68, 84);
            Margin = new Padding(3);
            Cursor = Cursors.Hand;
            BackColor = Theme.Bg;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Height / 92f;
            Color c = Theme.AccentOf(Index, ThemeIdx);
            float d = 44 * s;
            RectangleF circle = new RectangleF((Width - d) / 2, 8 * s, d, d);
            if (Selected || hover)
                using (Pen ring = new Pen(Selected ? c : Theme.Border, 2.5f))
                    g.DrawEllipse(ring, circle.X - 5 * s, circle.Y - 5 * s, d + 10 * s, d + 10 * s);
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, circle);
            if (Selected)
                using (Pen pen = new Pen(Theme.InkFor(c), 2.5f))
                    g.DrawLines(pen, new PointF[] {
                        new PointF(circle.X + d * 0.28f, circle.Y + d * 0.52f), new PointF(circle.X + d * 0.44f, circle.Y + d * 0.67f), new PointF(circle.X + d * 0.72f, circle.Y + d * 0.36f) });
            TextRenderer.DrawText(g, Theme.AccentNames[Index], Selected ? Theme.UIBold : Theme.Small,
                new Rectangle(0, (int)(62 * s), Width, (int)(24 * s)), Selected ? Theme.Text : Theme.Muted, Theme.CenterLine);
        }

    }

    // قائمة منسدلة حديثة (بديل ComboBox)
    class PickBox : Control
    {
        public readonly List<Opt> Items = new List<Opt>();
        public event EventHandler SelectedIndexChanged;
        int index = -1;
        bool hover;
        ToolStripDropDown drop;
        int closedAt;

        public PickBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Size = new Size(200, 34);
            Cursor = Cursors.Hand;
            TabStop = true;
            BackColor = Theme.Card;
            Font = Theme.UI;
        }

        public int Value { get { return index >= 0 && index < Items.Count ? Items[index].Value : 0; } }

        public void SelectValue(int v)
        {
            index = Items.Count > 0 ? 0 : -1;
            for (int i = 0; i < Items.Count; i++)
                if (Items[i].Value == v) { index = i; break; }
            Invalidate();
        }

        void Pick(int i)
        {
            if (i < 0 || i >= Items.Count || i == index) return;
            index = i;
            Invalidate();
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            if (Environment.TickCount - closedAt < 250) return; // الضغطة اللي قفلت القائمة
            OpenList();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Up || keyData == Keys.Down) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down) { Pick(index + 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { Pick(index - 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.F4) { OpenList(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Height / 34f;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = Theme.Round(r, 9 * s))
            {
                using (SolidBrush b = new SolidBrush(!Enabled ? Theme.Card : (hover || drop != null ? Theme.CardHi : Theme.Input))) g.FillPath(b, p);
                using (Pen pen = new Pen(Focused || drop != null ? Theme.Accent : (hover ? Theme.Muted : Theme.Border), 1f)) g.DrawPath(pen, p);
            }
            string t = index >= 0 && index < Items.Count ? Items[index].Text : "";
            Rectangle tr = new Rectangle((int)(34 * s), 0, Width - (int)(46 * s), Height);
            TextRenderer.DrawText(g, t, Font, tr, Enabled ? Theme.Text : Theme.Muted, Theme.RightLine);
            Rectangle ar = new Rectangle((int)(8 * s), 0, (int)(22 * s), Height);
            TextRenderer.DrawText(g, drop != null ? "" : "", Theme.IconSmall, ar, drop != null ? Theme.Accent : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        void OpenList()
        {
            if (Items.Count == 0 || !Enabled) return;
            if (drop != null) { drop.Close(); return; }

            PopupList lb = new PopupList();
            lb.Font = Font;
            lb.ItemHeight = Font.Height + 14;
            foreach (Opt o in Items) lb.Items.Add(o);
            int visible = Math.Min(Items.Count, 9);
            lb.Size = new Size(Math.Max(Width, 120), lb.ItemHeight * visible + 2);
            if (index >= 0) lb.SelectedIndex = index;

            ToolStripControlHost host = new ToolStripControlHost(lb);
            host.AutoSize = false;
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            host.Size = lb.Size;

            ToolStripDropDown d = new ToolStripDropDown();
            d.Padding = new Padding(1);
            d.Margin = Padding.Empty;
            d.BackColor = Theme.Border;
            d.DropShadowEnabled = true;
            d.Items.Add(host);
            drop = d;

            lb.MouseClick += delegate(object sender, MouseEventArgs me)
            {
                int i = lb.IndexFromPoint(me.Location);
                if (i >= 0) { d.Close(); Pick(i); }
            };
            lb.KeyDown += delegate(object sender, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Enter) { int i = lb.SelectedIndex; d.Close(); Pick(i); ke.Handled = true; }
                else if (ke.KeyCode == Keys.Escape) { d.Close(); ke.Handled = true; }
            };
            d.Closed += delegate
            {
                drop = null;
                closedAt = Environment.TickCount;
                Invalidate();
                if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { d.Dispose(); });
            };
            Invalidate();
            d.Show(this, new Point(Width - lb.Width, Height + 2));
            // الاختيار الحالي يظهر في نص القائمة مش في آخرها
            if (index >= 0) lb.TopIndex = Math.Max(0, Math.Min(index - visible / 2, Items.Count - visible));
            lb.Focus();
        }
    }

    class PopupList : ListBox
    {
        int hot = -1;

        public PopupList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Input;
            ForeColor = Theme.Text;
            IntegralHeight = false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.ScrollTheme(Handle, !Theme.IsLight);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = IndexFromPoint(e.Location);
            if (i == hot) return;
            int old = hot;
            hot = i;
            if (old >= 0 && old < Items.Count) Invalidate(GetItemRectangle(old));
            if (hot >= 0 && hot < Items.Count) Invalidate(GetItemRectangle(hot));
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            bool sel = e.Index == SelectedIndex;
            bool h = e.Index == hot;
            Color bg = sel ? Theme.Accent : (h ? Theme.CardHi : Theme.Input);
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font,
                new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 22, e.Bounds.Height),
                sel ? Theme.AccentInk : Theme.Text, Theme.RightLine);
        }
    }

    // عدّاد بأزرار + و − (بديل NumericUpDown)
    class NumberStepper : Control
    {
        int val = 15;
        public int Minimum = 3, Maximum = 600;
        public string Unit = "ثانية";
        public event EventHandler ValueChanged;
        readonly System.Windows.Forms.Timer repeat;
        int dir, hoverZone;

        public NumberStepper()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Size = new Size(180, 34);
            TabStop = true;
            BackColor = Theme.Card;
            repeat = new System.Windows.Forms.Timer();
            repeat.Interval = 400;
            repeat.Tick += delegate { repeat.Interval = 60; Step(dir); };
        }

        public int Value
        {
            get { return val; }
            set
            {
                int v = Math.Max(Minimum, Math.Min(Maximum, value));
                if (v == val) return;
                val = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        void Step(int d)
        {
            if (d == 0) return;
            bool big = d > 0 ? val >= 60 : val > 60;
            Value = val + d * (big ? 5 : 1);
        }

        int ZoneAt(Point p)
        {
            int bw = Height;
            if (p.X < bw) return -1;
            if (p.X > Width - bw) return 1;
            return 0;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (!Enabled || e.Button != MouseButtons.Left) return;
            dir = ZoneAt(e.Location);
            if (dir == 0) return;
            Step(dir);
            repeat.Interval = 400;
            repeat.Start();
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); repeat.Stop(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int z = ZoneAt(e.Location);
            Cursor = z != 0 ? Cursors.Hand : Cursors.Default;
            if (z != hoverZone) { hoverZone = z; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); repeat.Stop(); hoverZone = 0; Invalidate(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Focused && Enabled) Step(e.Delta > 0 ? 1 : -1);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Left || keyData == Keys.Right) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled)
            {
                if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right) { Step(1); e.Handled = true; }
                else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left) { Step(-1); e.Handled = true; }
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Height / 34f;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = Theme.Round(r, 9 * s))
            {
                using (SolidBrush b = new SolidBrush(Enabled ? Theme.Input : Theme.Card)) g.FillPath(b, p);
                using (Pen pen = new Pen(Focused ? Theme.Accent : Theme.Border, 1f)) g.DrawPath(pen, p);
            }
            int bw = Height;
            Rectangle minus = new Rectangle(0, 0, bw, Height);
            Rectangle plus = new Rectangle(Width - bw, 0, bw, Height);
            float pad = 5 * s;
            if (Enabled && hoverZone != 0)
            {
                Rectangle hz = hoverZone < 0 ? minus : plus;
                using (SolidBrush b = new SolidBrush(Theme.CardHi))
                    g.FillEllipse(b, hz.X + pad, hz.Y + pad, hz.Width - pad * 2, hz.Height - pad * 2);
            }
            Color ic = Enabled ? Theme.Accent : Theme.Muted;
            TextFormatFlags c = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, "", Theme.IconSmall, minus, ic, c);
            TextRenderer.DrawText(g, "", Theme.IconSmall, plus, ic, c);
            Rectangle mid = new Rectangle(bw, 0, Width - bw * 2, Height);
            TextRenderer.DrawText(g, val.ToString(CultureInfo.InvariantCulture) + " " + Unit, Theme.UIBold, mid,
                Enabled ? Theme.Text : Theme.Muted, Theme.CenterLine);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) repeat.Dispose();
            base.Dispose(disposing);
        }
    }

    // زر يوم (حبّة بحواف دائرية)
    class DayChip : Control
    {
        bool on, hover;
        public event EventHandler CheckedChanged;

        public DayChip(string text)
        {
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Size = new Size(96, 36);
            Margin = new Padding(4);
            Cursor = Cursors.Hand;
            TabStop = true;
            BackColor = Theme.Card;
        }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e) { Focus(); Checked = !Checked; base.OnClick(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { Checked = !Checked; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Height / 36f;
            RectangleF r = new RectangleF(1, 1, Width - 3, Height - 3);
            Color fill = on ? Theme.Blend(Theme.Card, Theme.Accent, Theme.IsLight ? 0.20f : 0.26f) : (hover ? Theme.CardHi : Theme.Input);
            Color border = on ? Theme.Accent : (Focused ? Theme.Gold : (hover ? Theme.Muted : Theme.Border));
            using (GraphicsPath p = Theme.Round(r, r.Height / 2))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                using (Pen pen = new Pen(border, on ? 1.5f : 1f)) g.DrawPath(pen, p);
            }
            int checkW = on ? (int)(18 * s) : 0;
            Rectangle tr = new Rectangle((int)(8 * s), 0, Width - (int)(16 * s) - checkW, Height);
            TextRenderer.DrawText(g, Text, on ? Theme.UIBold : Theme.UI, tr, on ? Theme.Text : Theme.Muted, Theme.CenterLine);
            if (on)
                TextRenderer.DrawText(g, "", Theme.IconSmall, new Rectangle(Width - (int)(10 * s) - checkW, 0, checkW, Height), Theme.Accent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // مربع كتابة بحواف دائرية
    class InputBox : Panel
    {
        public readonly TextBox Box;

        public InputBox()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Bg;
            Padding = new Padding(12, 10, 12, 6);
            Height = 38;
            Cursor = Cursors.IBeam;
            Box = new TextBox();
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = Theme.Input;
            Box.ForeColor = Theme.Text;
            Box.Font = Theme.UI;
            Box.RightToLeft = RightToLeft.Yes;
            Box.Dock = DockStyle.Fill;
            Controls.Add(Box);
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Box.Focus(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (r.Width < 4 || r.Height < 4) return;
            using (GraphicsPath p = Theme.Round(r, 9))
            {
                using (SolidBrush b = new SolidBrush(Theme.Input)) g.FillPath(b, p);
                using (Pen pen = new Pen(Box.Focused ? Theme.Accent : Theme.Border, 1f)) g.DrawPath(pen, p);
            }
        }
    }

    class DhikrList : ListBox
    {
        public DhikrList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            IntegralHeight = false;
            Font = Theme.UI;
            ItemHeight = Math.Min(250, Theme.UIBold.Height + Theme.Small.Height + 26);
        }

        public int CheckZone { get { return ItemHeight + 20; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.ScrollTheme(Handle, !Theme.IsLight);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush bg = new SolidBrush(Theme.Bg)) g.FillRectangle(bg, e.Bounds);
            if (e.Index < 0 || e.Index >= Items.Count) return;
            Dhikr d = (Dhikr)Items[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle card = new Rectangle(e.Bounds.X + 2, e.Bounds.Y + 3, e.Bounds.Width - 6, e.Bounds.Height - 6);
            using (GraphicsPath p = Theme.Round(card, 10))
            {
                using (SolidBrush b = new SolidBrush(sel ? Theme.CardHi : Theme.Card)) g.FillPath(b, p);
                using (Pen pen = new Pen(sel ? Theme.Accent : Theme.Border)) g.DrawPath(pen, p);
            }
            int cs = Math.Max(16, Theme.UI.Height + 2);
            Rectangle check = new Rectangle(card.Right - 16 - cs, card.Y + (card.Height - cs) / 2, cs, cs);
            if (d.Enabled)
            {
                using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, check);
                using (Pen pen = new Pen(Theme.AccentInk, 2f))
                    g.DrawLines(pen, new Point[] {
                        new Point(check.X + cs * 27 / 100, check.Y + cs / 2),
                        new Point(check.X + cs * 44 / 100, check.Y + cs * 68 / 100),
                        new Point(check.X + cs * 74 / 100, check.Y + cs * 33 / 100) });
            }
            else
                using (Pen pen = new Pen(Theme.Muted, 1.5f)) g.DrawEllipse(pen, check);

            int tx = card.X + 14, tw = check.Left - 12 - tx;
            int lineH = Theme.UIBold.Height;
            int y = card.Y + (card.Height - lineH - Theme.Small.Height - 4) / 2;
            TextRenderer.DrawText(g, d.Text, Theme.UIBold, new Rectangle(tx, y, tw, lineH), d.Enabled ? Theme.Text : Theme.Muted, Theme.RightLine);
            string meta = d.Source;
            if (d.Custom) meta = (meta.Length > 0 ? meta + " • " : "") + "مُضاف";
            if (meta.Length == 0) meta = " ";
            TextRenderer.DrawText(g, meta, Theme.Small, new Rectangle(tx, y + lineH + 4, tw, Theme.Small.Height), d.Custom ? Theme.Gold : Theme.Muted, Theme.RightLine);
        }
    }

    class Opt
    {
        public int Value;
        public string Text;
        public Opt(int v, string t) { Value = v; Text = t; }
        public override string ToString() { return Text; }
    }

    // =================================================================
    //  النافذة الرئيسية
    // =================================================================
    class MainForm : Form
    {
        readonly TrayApp app;
        readonly Settings S;
        readonly float sc;
        readonly List<Button> primaries = new List<Button>();
        readonly List<Panel> pages = new List<Panel>();
        readonly List<NavButton> navs = new List<NavButton>();
        readonly System.Windows.Forms.Timer refresh;
        Panel content;
        Dashboard dash;
        Label dateLabel;
        readonly int startPage;
        Button btnResume;
        DhikrList list;
        Label libCount;
        NumberStepper numDuration;
        bool loading = true;

        public MainForm(TrayApp a, int page)
        {
            app = a;
            startPage = page;
            S = a.S;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = Program.AppName;
            Icon = a.LargeIcon();
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.UI;
            ClientSize = new Size(1080, 720);
            MinimumSize = new Size(1000, 600);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Theme.Bg;
            content.Padding = new Padding(28, 22, 28, 18);
            // عرض أقصى للمحتوى في الشاشات الكبيرة، والمحتوى يتوسّط
            content.Resize += delegate
            {
                int maxW = (int)(1180 * sc), basePad = (int)(28 * sc);
                int sidePad = content.Width > maxW + basePad * 2 ? (content.Width - maxW) / 2 : basePad;
                if (content.Padding.Left != sidePad)
                    content.Padding = new Padding(sidePad, (int)(22 * sc), sidePad, (int)(18 * sc));
            };

            Panel side = BuildSidebar();
            Controls.Add(side);
            Controls.Add(content);
            content.BringToFront();

            BuildHome();
            BuildSchedule();
            BuildLibrary();
            BuildPopupPage();
            BuildAppearance();
            BuildGeneral();
            BuildAbout();

            ResumeLayout(false);
            PerformLayout();

            ShowPage(startPage >= 0 && startPage < pages.Count ? startPage : 0);
            loading = false;

            refresh = new System.Windows.Forms.Timer();
            refresh.Interval = 15000;
            refresh.Tick += delegate { RefreshHome(); };
            refresh.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.TitleBar(Handle, !Theme.IsLight);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            refresh.Stop();
            refresh.Dispose();
            base.OnFormClosed(e);
        }

        public void RefreshHome()
        {
            if (dash != null) dash.Invalidate();
            if (dateLabel != null) dateLabel.Text = Util.DateLine();
            if (btnResume != null) btnResume.Visible = app.IsPaused;
        }

        void Changed()
        {
            if (loading) return;
            app.SettingsChanged();
        }

        // ---------------- مساعدات البناء ----------------
        static void Push(Panel page, Control c)
        {
            c.Dock = DockStyle.Top;
            page.Controls.Add(c);
            c.BringToFront();
        }

        static Label MakeLabel(string text, Font f, Color c, int height)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = f;
            l.ForeColor = c;
            l.BackColor = Theme.Bg;
            l.AutoSize = false;
            l.Height = height;
            l.TextAlign = ContentAlignment.MiddleRight;
            l.RightToLeft = RightToLeft.Yes;
            l.UseMnemonic = false;
            return l;
        }

        static void Spacer(Panel page, int h)
        {
            Panel p = new Panel();
            p.Height = h;
            p.BackColor = Theme.Bg;
            Push(page, p);
        }

        Label Header(Panel page, string title, string sub)
        {
            Push(page, MakeLabel(title, Theme.Title, Theme.Text, 46));
            Label s = MakeLabel(sub, Theme.UI, Theme.Muted, 28);
            Push(page, s);
            Spacer(page, 8);
            return s;
        }

        void Section(Panel page, string title)
        {
            Spacer(page, 12);
            Push(page, MakeLabel(title, Theme.Section, Theme.Gold, 32));
            Spacer(page, 4);
        }

        RowPanel Row(Panel page, string title, string hint, Control editor, int editorWidth)
        {
            RowPanel row = new RowPanel();
            row.Height = (string.IsNullOrEmpty(hint) ? 60 : 72) + RowPanel.Gap;

            Panel holder = new Panel();
            holder.Dock = DockStyle.Left;
            holder.Width = editorWidth;
            holder.BackColor = Theme.Card;
            holder.Controls.Add(editor);
            EventHandler center = delegate
            {
                editor.Left = 0;
                editor.Top = Math.Max(0, (holder.Height - editor.Height) / 2);
            };
            holder.Resize += center;
            editor.SizeChanged += center;

            Panel gap = new Panel();
            gap.Dock = DockStyle.Left;
            gap.Width = 16;
            gap.BackColor = Theme.Card;

            TextBlock tb = new TextBlock(title, hint);
            tb.Dock = DockStyle.Fill;

            row.Controls.Add(gap);
            row.Controls.Add(holder);
            row.Controls.Add(tb);
            tb.BringToFront();
            Push(page, row);
            return row;
        }

        Panel NewPage(bool scroll)
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Fill;
            p.BackColor = Theme.Bg;
            p.AutoScroll = scroll;
            p.Visible = false;
            p.Padding = new Padding(0, 0, 6, 10);
            p.HandleCreated += delegate { Native.ScrollTheme(p.Handle, !Theme.IsLight); };
            content.Controls.Add(p);
            pages.Add(p);
            return p;
        }

        Button Btn(string text, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.Font = Theme.UIBold;
            b.Cursor = Cursors.Hand;
            b.RightToLeft = RightToLeft.Yes;
            b.UseMnemonic = false;
            Size sz = TextRenderer.MeasureText(text, Theme.UIBold);
            b.Size = new Size((int)(sz.Width / sc) + 38, 38);
            b.Margin = new Padding(6, 4, 6, 4);
            StyleButton(b, primary);
            if (primary) primaries.Add(b);
            return b;
        }

        static void StyleButton(Button b, bool primary)
        {
            b.BackColor = primary ? Theme.Accent : Theme.Input;
            b.ForeColor = primary ? Theme.AccentInk : Theme.Text;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Theme.Border;
            b.FlatAppearance.MouseOverBackColor = primary ? Theme.Blend(Theme.Accent, Color.White, 0.18f) : Theme.CardHi;
            b.FlatAppearance.MouseDownBackColor = primary ? Theme.Blend(Theme.Accent, Color.Black, 0.15f) : Theme.Card;
        }

        PickBox Combo(IEnumerable<Opt> items, int selected, int width)
        {
            PickBox c = new PickBox();
            c.Width = width;
            foreach (Opt o in items) c.Items.Add(o);
            c.SelectValue(selected);
            return c;
        }

        static int Val(PickBox c)
        {
            return c.Value;
        }

        static List<Opt> Times()
        {
            List<Opt> l = new List<Opt>();
            for (int m = 0; m < 1440; m += 15) l.Add(new Opt(m, Util.Time(m)));
            return l;
        }

        static List<Opt> Opts(params string[] names)
        {
            List<Opt> l = new List<Opt>();
            for (int i = 0; i < names.Length; i++) l.Add(new Opt(i, names[i]));
            return l;
        }

        ToggleSwitch Toggle(bool value, Action<bool> onChange)
        {
            ToggleSwitch t = new ToggleSwitch();
            t.Checked = value;
            t.CheckedChanged += delegate { if (loading) return; onChange(t.Checked); Changed(); };
            return t;
        }

        PickBox TimeCombo(int value, Action<int> onChange)
        {
            PickBox c = Combo(Times(), value, 150);
            c.SelectedIndexChanged += delegate { if (loading) return; onChange(Val(c)); Changed(); };
            return c;
        }

        Panel TimeRange(int from, int to, Action<int> setFrom, Action<int> setTo)
        {
            Panel p = new Panel();
            p.BackColor = Theme.Card;
            PickBox cFrom = TimeCombo(from, setFrom);
            PickBox cTo = TimeCombo(to, setTo);
            Label arrow = new Label();
            arrow.Text = "إلى";
            arrow.ForeColor = Theme.Muted;
            arrow.BackColor = Theme.Card;
            arrow.AutoSize = false;
            arrow.TextAlign = ContentAlignment.MiddleCenter;
            arrow.Size = new Size(44, cFrom.Height);
            cTo.Location = new Point(0, 0);
            arrow.Location = new Point(150, 0);
            cFrom.Location = new Point(194, 0);
            p.Size = new Size(344, cFrom.Height);
            p.Controls.Add(cTo);
            p.Controls.Add(arrow);
            p.Controls.Add(cFrom);
            return p;
        }

        // ---------------- الشريط الجانبي ----------------
        Panel BuildSidebar()
        {
            Panel side = new Panel();
            side.Dock = DockStyle.Right;
            side.Width = 236;
            side.BackColor = Theme.Side;

            LogoPanel logo = new LogoPanel();
            logo.Dock = DockStyle.Top;
            side.Controls.Add(logo);

            Panel sp = new Panel();
            sp.Height = 12;
            sp.Dock = DockStyle.Top;
            sp.BackColor = Theme.Side;
            side.Controls.Add(sp);
            sp.BringToFront();

            string[] names = { "الرئيسية", "المواعيد", "مكتبة الأذكار", "شكل التذكير", "المظهر", "الإعدادات", "عن البرنامج" };
            string[] glyphs = { "\uE80F", "\uE823", "\uE8F1", "\uEA8F", "\uE790", "\uE713", "\uE946" };
            for (int i = 0; i < names.Length; i++)
            {
                NavButton nb = new NavButton(names[i], glyphs[i]);
                nb.Dock = DockStyle.Top;
                int idx = i;
                nb.Click += delegate { ShowPage(idx); };
                side.Controls.Add(nb);
                nb.BringToFront();
                navs.Add(nb);
            }

            Label foot = new Label();
            foot.Text = "بدون إنترنت • بدون تتبع • الإصدار " + Program.Version;
            foot.Font = Theme.Small;
            foot.ForeColor = Theme.Muted;
            foot.BackColor = Theme.Side;
            foot.Dock = DockStyle.Bottom;
            foot.Height = 40;
            foot.TextAlign = ContentAlignment.MiddleCenter;
            foot.RightToLeft = RightToLeft.Yes;
            side.Controls.Add(foot);
            return side;
        }

        void ShowPage(int i)
        {
            for (int k = 0; k < pages.Count; k++)
            {
                pages[k].Visible = k == i;
                navs[k].Selected = k == i;
            }
            if (i >= 0 && i < pages.Count) pages[i].BringToFront();
            if (i == 0) RefreshHome();
        }

        // ---------------- الصفحات ----------------
        void BuildHome()
        {
            Panel page = NewPage(true);
            int h = DateTime.Now.Hour;
            Push(page, MakeLabel("السلام عليكم", Theme.Title, Theme.Text, 46));
            dateLabel = MakeLabel(Util.DateLine(), Theme.UIBold, Theme.Gold, 26);
            Push(page, dateLabel);
            Push(page, MakeLabel(h < 12 ? "صباح الخير — ليكن ذكر الله رفيق يومك" : "مساء الخير — ليكن ذكر الله رفيق يومك", Theme.UI, Theme.Muted, 26));
            Spacer(page, 10);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = true;
            actions.AutoSize = true;
            actions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            actions.BackColor = Theme.Bg;
            actions.Padding = new Padding(0, 0, 0, 8);
            Button show = Btn("عرض ذكر الآن", true);
            show.Click += delegate { app.ShowDhikr(false); };

            // زر واحد للإيقاف المؤقت بقائمة صغيرة
            Button pause = Btn("إيقاف مؤقت  ▾", false);
            ContextMenuStrip pm = new ContextMenuStrip();
            pm.RightToLeft = RightToLeft.Yes;
            pm.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors());
            pm.ShowImageMargin = false;
            pm.Font = Theme.UI;
            pm.Items.Add(new ToolStripMenuItem("نصف ساعة", null, delegate { app.PauseFor(30); }));
            pm.Items.Add(new ToolStripMenuItem("ساعة", null, delegate { app.PauseFor(60); }));
            pm.Items.Add(new ToolStripMenuItem("ساعتين", null, delegate { app.PauseFor(120); }));
            pm.Items.Add(new ToolStripMenuItem("حتى الغد", null, delegate { app.PauseUntilTomorrow(); }));
            foreach (ToolStripItem it in pm.Items) { it.ForeColor = Theme.Text; it.Padding = new Padding(8, 4, 8, 4); }
            pause.Click += delegate { pm.Show(pause, new Point(pause.Width, pause.Height + 4), ToolStripDropDownDirection.BelowLeft); };
            FormClosed += delegate { pm.Dispose(); };

            btnResume = Btn("استئناف التذكير", true);
            btnResume.Click += delegate { app.Resume(); };
            actions.Controls.Add(show);
            actions.Controls.Add(btnResume);
            actions.Controls.Add(pause);
            Push(page, actions);

            dash = new Dashboard(app);
            Push(page, dash);

            Section(page, "نصيحة");
            Row(page, "وقت عرض أو اجتماع؟",
                "يمكن إضافة وقته في «المواعيد ← ساعات الهدوء»، والبرنامج يؤجّل التذكير تلقائيًا أثناء العروض بملء الشاشة.",
                new Panel(), 1);
        }

        // صفوف ثابتة (عدد محدد في كل صف) ومتوسّطة — من غير أي حساب تلقائي للحجم
        void AddGrid(Panel page, List<Control> items, int perRow, int rowHeight, List<Control> track)
        {
            for (int start = 0; start < items.Count; start += perRow)
            {
                FlowLayoutPanel row = new FlowLayoutPanel();
                row.FlowDirection = FlowDirection.RightToLeft;
                row.WrapContents = false;
                row.AutoSize = false;
                row.Height = rowHeight;
                row.BackColor = Theme.Bg;
                for (int k = start; k < Math.Min(items.Count, start + perRow); k++) row.Controls.Add(items[k]);
                FlowLayoutPanel r = row;
                r.Resize += delegate
                {
                    int used = 0;
                    foreach (Control c in r.Controls) used += c.Width + c.Margin.Horizontal;
                    int padR = Math.Max(0, (r.ClientSize.Width - used) / 2);
                    if (r.Padding.Right != padR) r.Padding = new Padding(0, 0, padR, 0);
                };
                Push(page, r);
                if (track != null) track.Add(r);
            }
        }

        void BuildAppearance()
        {
            Panel page = NewPage(true);
            Header(page, "المظهر", "اختيار الثيم واللون — يُطبَّق على البرنامج كله فورًا");

            // ---- البرنامج
            Section(page, "ثيم البرنامج");
            List<Control> themeItems = new List<Control>();
            for (int i = 0; i < Theme.ThemeNames.Length; i++)
            {
                ThemeSwatch ts = new ThemeSwatch(i, S.Accent);
                ts.Selected = i == S.ThemeIndex;
                int idx = i;
                ts.Click += delegate
                {
                    if (loading || S.ThemeIndex == idx) return;
                    S.ThemeIndex = idx;
                    Changed();
                    app.ApplyTheme();
                    app.ReopenMain(4);
                };
                themeItems.Add(ts);
            }
            AddGrid(page, themeItems, 3, 144, null);

            Section(page, "اللون الأساسي");
            List<Control> accentItems = new List<Control>();
            for (int i = 0; i < Theme.AccentNames.Length; i++)
            {
                AccentSwatch sw = new AccentSwatch(i, S.ThemeIndex);
                sw.Selected = i == S.Accent;
                int idx = i;
                sw.Click += delegate
                {
                    if (loading || S.Accent == idx) return;
                    S.Accent = idx;
                    Changed();
                    app.ApplyTheme();
                    app.ReopenMain(4);
                };
                accentItems.Add(sw);
            }
            AddGrid(page, accentItems, 9, 92, null);

            // ---- الإشعار
            Section(page, "مظهر الإشعار");
            List<Control> popupParts = new List<Control>();
            ToggleSwitch same = Toggle(S.PopupThemeMode == 0, delegate(bool v)
            {
                S.PopupThemeMode = v ? 0 : 1;
                if (!v && S.PopupTheme == 0 && S.PopupAccent == 0) { S.PopupTheme = S.ThemeIndex; S.PopupAccent = S.Accent; }
                foreach (Control c in popupParts) c.Visible = !v;
            });
            same.CheckedChanged += delegate { if (!loading) app.ShowDhikr(false); };
            Row(page, "نفس مظهر البرنامج", "عند الإيقاف يمكن اختيار ثيم ولون خاصين بالإشعار فقط", same, 220);

            Label lt = MakeLabel("ثيم الإشعار", Theme.UIBold, Theme.Muted, 30);
            lt.TextAlign = ContentAlignment.MiddleCenter;
            Push(page, lt);
            popupParts.Add(lt);
            List<ThemeSwatch> pts = new List<ThemeSwatch>();
            List<AccentSwatch> pas = new List<AccentSwatch>();
            List<Control> pThemeItems = new List<Control>();
            for (int i = 0; i < Theme.ThemeNames.Length; i++)
            {
                ThemeSwatch ts = new ThemeSwatch(i, S.PopupAccent);
                ts.Selected = i == S.PopupTheme;
                int idx = i;
                ts.Click += delegate
                {
                    if (loading) return;
                    S.PopupTheme = idx;
                    foreach (ThemeSwatch x in pts) { x.Selected = x.Index == idx; x.Invalidate(); }
                    foreach (AccentSwatch x in pas) { x.ThemeIdx = idx; x.Invalidate(); }
                    Changed();
                    app.ShowDhikr(false);
                };
                pts.Add(ts);
                pThemeItems.Add(ts);
            }
            AddGrid(page, pThemeItems, 3, 144, popupParts);

            Label la = MakeLabel("لون الإشعار", Theme.UIBold, Theme.Muted, 30);
            la.TextAlign = ContentAlignment.MiddleCenter;
            Push(page, la);
            popupParts.Add(la);
            List<Control> pAccentItems = new List<Control>();
            for (int i = 0; i < Theme.AccentNames.Length; i++)
            {
                AccentSwatch sw = new AccentSwatch(i, S.PopupTheme);
                sw.Selected = i == S.PopupAccent;
                int idx = i;
                sw.Click += delegate
                {
                    if (loading) return;
                    S.PopupAccent = idx;
                    foreach (AccentSwatch x in pas) { x.Selected = x.Index == idx; x.Invalidate(); }
                    foreach (ThemeSwatch x in pts) { x.AccentIndex = idx; x.Invalidate(); }
                    Changed();
                    app.ShowDhikr(false);
                };
                pas.Add(sw);
                pAccentItems.Add(sw);
            }
            AddGrid(page, pAccentItems, 9, 92, popupParts);
            foreach (Control c in popupParts) c.Visible = S.PopupThemeMode == 1;

            Section(page, "معاينة");
            Button bTest = Btn("عرض إشعار تجريبي", true);
            bTest.Click += delegate { app.ShowDhikr(false); };
            AddGrid(page, new List<Control> { bTest }, 1, 50, null);
        }

        void BuildSchedule()
        {
            Panel page = NewPage(true);
            Header(page, "المواعيد", "متى وكل كم يظهر التذكير");

            Section(page, "التذكير المتكرر");
            List<Opt> iv = new List<Opt>();
            foreach (int m in Settings.Intervals)
            {
                string t;
                if (m < 60) t = "كل " + m + (m <= 10 ? " دقائق" : " دقيقة");
                else if (m == 60) t = "كل ساعة";
                else if (m == 90) t = "كل ساعة ونصف";
                else if (m == 120) t = "كل ساعتين";
                else t = "كل " + (m / 60) + " ساعات";
                iv.Add(new Opt(m, t));
            }
            PickBox cInterval = Combo(iv, S.IntervalMin, 200);
            cInterval.SelectedIndexChanged += delegate { if (loading) return; S.IntervalMin = Val(cInterval); Changed(); };
            Row(page, "كل كم يظهر التذكير؟", "المدة بين كل تذكير والذي بعده", cInterval, 220);

            Row(page, "يبدأ الساعة", null, TimeCombo(S.StartMin, delegate(int v) { S.StartMin = v; }), 220);
            Row(page, "ينتهي الساعة", "لو وقت الانتهاء قبل البداية، يستمر حتى منتصف الليل", TimeCombo(S.EndMin, delegate(int v) { S.EndMin = v; }), 220);

            // الأيام
            RowPanel daysRow = new RowPanel();
            daysRow.Height = 118 + RowPanel.Gap;
            TextBlock dt = new TextBlock("الأيام", "الضغط على اليوم يشغّله أو يوقفه");
            dt.Dock = DockStyle.Top;
            dt.Height = 46;
            FlowLayoutPanel days = new FlowLayoutPanel();
            days.Dock = DockStyle.Fill;
            days.FlowDirection = FlowDirection.RightToLeft;
            days.BackColor = Theme.Card;
            days.WrapContents = true;
            string[] dn = { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" };
            int[] order = { 6, 0, 1, 2, 3, 4, 5 }; // يبدأ بالسبت
            foreach (int di in order)
            {
                DayChip chip = new DayChip(dn[di]);
                chip.Checked = S.Days[di];
                int dayIndex = di;
                chip.CheckedChanged += delegate
                {
                    if (loading) return;
                    S.Days[dayIndex] = chip.Checked;
                    Changed();
                };
                days.Controls.Add(chip);
            }
            daysRow.Controls.Add(days);
            daysRow.Controls.Add(dt);
            days.BringToFront();
            Push(page, daysRow);

            PickBox cOrder = Combo(Opts("بالترتيب", "عشوائي"), S.RandomOrder ? 1 : 0, 200);
            cOrder.SelectedIndexChanged += delegate { if (loading) return; S.RandomOrder = Val(cOrder) == 1; Changed(); };
            Row(page, "ترتيب الأذكار", null, cOrder, 220);

            Section(page, "ساعات الهدوء (لا يظهر فيها أي تذكير)");
            Row(page, "فترة هدوء أولى", "مثلًا وقت العمل أو الدراسة", Toggle(S.Quiet1On, delegate(bool v) { S.Quiet1On = v; }), 220);
            Row(page, "من — إلى", null, TimeRange(S.Quiet1From, S.Quiet1To, delegate(int v) { S.Quiet1From = v; }, delegate(int v) { S.Quiet1To = v; }), 360);
            Row(page, "فترة هدوء ثانية", "مثلًا وقت النوم", Toggle(S.Quiet2On, delegate(bool v) { S.Quiet2On = v; }), 220);
            Row(page, "من — إلى", null, TimeRange(S.Quiet2From, S.Quiet2To, delegate(int v) { S.Quiet2From = v; }, delegate(int v) { S.Quiet2To = v; }), 360);

            Section(page, "أذكار الصباح والمساء");
            Row(page, "تذكير بأذكار الصباح", null, Toggle(S.MorningOn, delegate(bool v) { S.MorningOn = v; }), 220);
            Row(page, "وقت أذكار الصباح", null, TimeCombo(S.MorningMin, delegate(int v) { S.MorningMin = v; }), 220);
            Row(page, "تذكير بأذكار المساء", null, Toggle(S.EveningOn, delegate(bool v) { S.EveningOn = v; }), 220);
            Row(page, "وقت أذكار المساء", null, TimeCombo(S.EveningMin, delegate(int v) { S.EveningMin = v; }), 220);

            Section(page, "العروض وملء الشاشة");
            PickBox cFull = Combo(Opts("إظهاره كالمعتاد", "تأجيله حتى انتهاء العرض", "عدم إظهاره"), S.FullScreenMode, 200);
            cFull.SelectedIndexChanged += delegate { if (loading) return; S.FullScreenMode = Val(cFull); Changed(); };
            Row(page, "أثناء عرض تقديمي أو فيديو بملء الشاشة", "مثل البوربوينت على البروجيكتور، أو عند قفل الشاشة", cFull, 220);
        }

        void BuildLibrary()
        {
            Panel page = NewPage(false);
            libCount = Header(page, "مكتبة الأذكار", "");
            UpdateLibCount();

            // الجزء السفلي: إضافة ذكر
            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 150;
            bottom.BackColor = Theme.Bg;

            Label addTitle = MakeLabel("إضافة ذكر أو دعاء جديد", Theme.Section, Theme.Gold, 36);
            Panel line1 = new Panel();
            line1.Height = 40;
            line1.BackColor = Theme.Bg;
            InputBox inSource = new InputBox();
            InputBox inText = new InputBox();
            TextBox txtSource = inSource.Box;
            TextBox txtText = inText.Box;
            txtText.MaxLength = 400;
            txtSource.MaxLength = 120;
            inSource.Dock = DockStyle.Left;
            inSource.Width = 230;
            inText.Dock = DockStyle.Fill;
            Panel g1 = new Panel();
            g1.Dock = DockStyle.Left;
            g1.Width = 10;
            g1.BackColor = Theme.Bg;
            line1.Controls.Add(g1);
            line1.Controls.Add(inSource);
            line1.Controls.Add(inText);
            inText.BringToFront();

            FlowLayoutPanel line2 = new FlowLayoutPanel();
            line2.FlowDirection = FlowDirection.RightToLeft;
            line2.BackColor = Theme.Bg;
            line2.WrapContents = false;
            line2.Height = 50;
            Button add = Btn("إضافة", true);
            Button toggle = Btn("تفعيل / تعطيل المحدد", false);
            Button all = Btn("تفعيل الكل", false);
            Button del = Btn("حذف المحدد", false);
            line2.Controls.Add(add);
            line2.Controls.Add(toggle);
            line2.Controls.Add(all);
            line2.Controls.Add(del);

            Panel sp = new Panel();
            sp.Height = 8;
            sp.BackColor = Theme.Bg;
            foreach (Control c in new Control[] { addTitle, line1, sp, line2 })
            {
                c.Dock = DockStyle.Top;
                bottom.Controls.Add(c);
                c.BringToFront();
            }
            page.Controls.Add(bottom);
            bottom.BringToFront();

            list = new DhikrList();
            list.Dock = DockStyle.Fill;
            foreach (Dhikr d in app.All) list.Items.Add(d);
            page.Controls.Add(list);
            list.BringToFront();

            list.MouseUp += delegate(object s, MouseEventArgs e)
            {
                int idx = list.IndexFromPoint(e.Location);
                if (idx >= 0 && e.Button == MouseButtons.Left && e.X >= list.ClientSize.Width - list.CheckZone) ToggleAt(idx);
            };
            list.DoubleClick += delegate { if (list.SelectedIndex >= 0) ToggleAt(list.SelectedIndex); };
            list.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Space && list.SelectedIndex >= 0) { ToggleAt(list.SelectedIndex); e.Handled = true; }
            };
            toggle.Click += delegate
            {
                if (list.SelectedIndex >= 0) ToggleAt(list.SelectedIndex);
                else Util.Ask(this, "يُرجى اختيار ذكر من القائمة أولًا.", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            all.Click += delegate
            {
                foreach (Dhikr d in app.All) d.Enabled = true;
                app.SaveAdhkar();
                list.Invalidate();
                UpdateLibCount();
            };
            add.Click += delegate
            {
                string text = Util.Clean(txtText.Text, 400);
                string src = Util.Clean(txtSource.Text, 120);
                if (text.Length == 0)
                {
                    Util.Ask(this, "يُرجى كتابة نص الذكر أولًا.", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                int customCount = 0;
                foreach (Dhikr d in app.All) if (d.Custom) customCount++;
                if (customCount >= DhikrStore.MaxCustom)
                {
                    Util.Ask(this, "تم الوصول إلى الحد الأقصى للأذكار المضافة (" + DhikrStore.MaxCustom + ").", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Dhikr nd = new Dhikr("c" + DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture), text, src, "");
                nd.Custom = true;
                app.All.Add(nd);
                list.Items.Add(nd);
                app.SaveAdhkar();
                txtText.Text = "";
                txtSource.Text = "";
                list.SelectedIndex = list.Items.Count - 1;
                UpdateLibCount();
            };
            del.Click += delegate
            {
                Dhikr d = list.SelectedItem as Dhikr;
                if (d == null)
                {
                    Util.Ask(this, "يُرجى اختيار ذكر من القائمة أولًا.", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (!d.Custom)
                {
                    Util.Ask(this, "الأذكار الأساسية لا تُحذف، لكن يمكن تعطيلها بالضغط على الدائرة بجانبها.", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (Util.Ask(this, "حذف هذا الذكر؟\n\n" + d.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                app.All.Remove(d);
                list.Items.Remove(d);
                app.SaveAdhkar();
                UpdateLibCount();
            };

            txtText.HandleCreated += delegate { Native.CueBanner(txtText, "نص الذكر أو الدعاء"); };
            txtSource.HandleCreated += delegate { Native.CueBanner(txtSource, "المصدر (اختياري)"); };
        }

        void ToggleAt(int idx)
        {
            Dhikr d = (Dhikr)list.Items[idx];
            d.Enabled = !d.Enabled;
            app.SaveAdhkar();
            list.Invalidate(list.GetItemRectangle(idx));
            UpdateLibCount();
        }

        void UpdateLibCount()
        {
            int on = 0;
            foreach (Dhikr d in app.All) if (d.Enabled) on++;
            libCount.Text = "مفعّل " + on + " من " + app.All.Count + " — الضغط على الدائرة يفعّل الذكر أو يعطّله";
        }

        void BuildPopupPage()
        {
            Panel page = NewPage(true);
            Header(page, "شكل التذكير", "مدة ظهور الإشعار ومكانه وشكله");

            Section(page, "مدة الظهور");
            numDuration = new NumberStepper();
            numDuration.Minimum = 3;
            numDuration.Maximum = 600;
            numDuration.Value = S.DurationSec;
            numDuration.Enabled = !S.StayUntilClosed;
            numDuration.ValueChanged += delegate { if (loading) return; S.DurationSec = numDuration.Value; Changed(); };
            Row(page, "مدة ظهور التذكير (بالثواني)", "من 3 إلى 600 ثانية — ويتوقف العدّ عند وضع الماوس عليه", numDuration, 200);

            ToggleSwitch stay = Toggle(S.StayUntilClosed, delegate(bool v) { S.StayUntilClosed = v; numDuration.Enabled = !v; });
            Row(page, "يبقى ظاهرًا حتى يُغلق يدويًا", "يُغلق بزر × أو بالضغط بالزر الأيمن عليه", stay, 220);

            Section(page, "المكان");
            PickBox cPos = Combo(Opts("أسفل اليمين", "أسفل اليسار", "أعلى اليمين", "أعلى اليسار", "أعلى المنتصف", "منتصف الشاشة"), S.Position, 200);
            cPos.SelectedIndexChanged += delegate { if (loading) return; S.Position = Val(cPos); Changed(); };
            Row(page, "مكان الظهور", null, cPos, 220);

            List<Opt> mons = new List<Opt>();
            mons.Add(new Opt(0, "الشاشة الرئيسية"));
            mons.Add(new Opt(1, "الشاشة التي عليها الماوس"));
            Screen[] screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length && i < 18; i++)
                mons.Add(new Opt(2 + i, "شاشة " + (i + 1) + (screens[i].Primary ? " (الرئيسية)" : "") + " — " + screens[i].Bounds.Width + "×" + screens[i].Bounds.Height));
            PickBox cMon = Combo(mons, S.MonitorMode, 260);
            cMon.SelectedIndexChanged += delegate { if (loading) return; S.MonitorMode = Val(cMon); Changed(); };
            Row(page, "الشاشة", "عند وجود أكثر من شاشة", cMon, 280);

            Section(page, "الشكل والخط");
            PickBox cStyle = Combo(Opts(PopupForm.StyleNames), S.PopupStyle, 240);
            cStyle.SelectedIndexChanged += delegate
            {
                if (loading) return;
                S.PopupStyle = Val(cStyle);
                Changed();
                app.ShowDhikr(false); // معاينة فورية للشكل الجديد
            };
            Row(page, "شكل الإشعار", "الشريط الرفيع يعرض الذكر فقط في سطر بالعرض، ليأخذ أقل مساحة من الشاشة", cStyle, 260);
            List<Opt> fonts = new List<Opt>();
            for (int i = 0; i < Theme.DhikrFonts.Length; i++)
                if (Theme.FontInstalled(i)) fonts.Add(new Opt(i, Theme.DhikrFontNames[i]));
            PickBox cFace = Combo(fonts, Theme.ResolveFont(S.DhikrFont), 300);
            cFace.SelectedIndexChanged += delegate
            {
                if (loading) return;
                S.DhikrFont = Val(cFace);
                Changed();
                app.ShowDhikr(false); // معاينة فورية للخط
            };
            Row(page, "خط الذكر", "الخط المستخدم لنص الذكر في الإشعار", cFace, 320);
            PickBox cFont = Combo(Opts("صغير", "متوسط", "كبير", "كبير جدًا"), S.FontSize, 200);
            cFont.SelectedIndexChanged += delegate { if (loading) return; S.FontSize = Val(cFont); Changed(); };
            Row(page, "حجم خط الذكر", null, cFont, 220);
            Row(page, "إظهار التشكيل", null, Toggle(S.ShowTashkeel, delegate(bool v) { S.ShowTashkeel = v; }), 220);
            Row(page, "إظهار المصدر", "مثل: متفق عليه، رواه مسلم", Toggle(S.ShowSource, delegate(bool v) { S.ShowSource = v; }), 220);
            Row(page, "إظهار فضل الذكر", null, Toggle(S.ShowVirtue, delegate(bool v) { S.ShowVirtue = v; }), 220);

            Section(page, "الصوت");
            PickBox cSound = Combo(Opts(Sounds.Names), S.Sound, 200);
            cSound.SelectedIndexChanged += delegate
            {
                if (loading) return;
                S.Sound = Val(cSound);
                Changed();
                Sounds.Play(S.Sound, S.Volume);
            };
            Row(page, "صوت التنبيه", null, cSound, 220);
            List<Opt> vols = new List<Opt>();
            for (int v = 20; v <= 100; v += 20) vols.Add(new Opt(v, v + "%"));
            PickBox cVol = Combo(vols, S.Volume, 200);
            cVol.SelectedIndexChanged += delegate
            {
                if (loading) return;
                S.Volume = Val(cVol);
                Changed();
                Sounds.Play(S.Sound, S.Volume);
            };
            Row(page, "مستوى الصوت", "لنغمات البرنامج فقط", cVol, 220);

            Spacer(page, 12);
            FlowLayoutPanel test = new FlowLayoutPanel();
            test.FlowDirection = FlowDirection.RightToLeft;
            test.BackColor = Theme.Bg;
            test.Height = 52;
            Button bTest = Btn("تجربة التذكير الآن", true);
            bTest.Click += delegate { app.ShowDhikr(false); };
            test.Controls.Add(bTest);
            Push(page, test);
        }

        void BuildGeneral()
        {
            Panel page = NewPage(true);
            Header(page, "الإعدادات", "إعدادات عامة");

            Section(page, "التشغيل");
            Row(page, "يعمل تلقائيًا مع تشغيل الويندوز", "للمستخدم الحالي فقط — بدون صلاحيات مدير",
                Toggle(Startup.IsOn(), delegate(bool v) { Startup.Set(v); }), 220);

            Section(page, "البيانات");
            Button open = Btn("فتح المجلد", false);
            open.Click += delegate
            {
                try { Process.Start("explorer.exe", "\"" + Store.Dir + "\""); } catch (Exception ex) { Store.Log(ex); }
            };
            Row(page, "مكان حفظ الإعدادات", Store.Dir, open, 220);

            Button resetStats = Btn("مسح الإحصائيات", false);
            resetStats.Click += delegate
            {
                if (Util.Ask(this, "مسح عدد التذكيرات والأيام المتتالية؟", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    app.ResetStats();
            };
            Row(page, "مسح الإحصائيات", null, resetStats, 220);

            Button reset = Btn("استرجاع الافتراضي", false);
            reset.Click += delegate
            {
                if (Util.Ask(this, "إرجاع كل الإعدادات للوضع الافتراضي؟ (الأذكار المضافة ستبقى كما هي)", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                S.ResetToDefaults();
                app.SettingsChanged();
                app.ApplyTheme();
                app.ReopenMain(5);
            };
            Row(page, "إعادة ضبط الإعدادات", null, reset, 220);

            Section(page, "إغلاق");
            Button quit = Btn("إغلاق البرنامج نهائيًا", false);
            quit.Click += delegate { app.ExitApp(); };
            Row(page, "إيقاف البرنامج تمامًا", "إغلاق النافذة فقط يُبقيه يعمل بجانب الساعة", quit, 220);
        }

        void BuildAbout()
        {
            Panel page = NewPage(true);
            Header(page, Program.AppName, "الإصدار " + Program.Version);

            Section(page, "الخصوصية والأمان");
            string[] lines = {
                "يعمل بالكامل بدون إنترنت، ولا يحتوي على أي كود اتصال بالشبكة.",
                "لا يجمع أي بيانات ولا يرسل شيئًا لأي جهة.",
                "لا يحتاج تثبيتًا ولا صلاحيات مدير — الملف نفسه هو البرنامج.",
                "الإعدادات محفوظة في ملف نصي صغير داخل مجلد AzkarNoor-data بجانب البرنامج.",
                "لا يحتوي على إعلانات أو روابط أو طلبات دفع."
            };
            foreach (string l in lines) Row(page, l, null, new Panel(), 1);

            Section(page, "خفيف على الجهاز");
            Row(page, "يستيقظ مرة كل 30 ثانية تقريبًا لينظر إلى الساعة فقط", "ويعيد الذاكرة الزائدة للويندوز بعد إغلاق أي نافذة", new Panel(), 1);

            Section(page, "إزالة البرنامج");
            Row(page, "الإغلاق من أيقونة الساعة ← خروج، ثم حذف الملف ومجلد البيانات", "وإذا كان التشغيل مع الويندوز مفعّلًا، يُوقف أولًا من «الإعدادات»", new Panel(), 1);
        }
    }
}
