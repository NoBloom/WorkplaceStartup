// Workplace Startup – ein Sprachbefehl startet deine Arbeits-Apps.
//
// Läuft unsichtbar im Hintergrund mit einem Symbol in der Taskleiste (unten rechts).
// Tastenkürzel drücken (Standard: Strg+Umschalt+J) oder auf das Symbol klicken,
// "Guten Morgen" sagen – die Apps aus workplace-startup.ini starten, und eine
// kurze Ansage mit dem Wetter kommt.
//
// Alles läuft lokal: Spracherkennung und Sprachausgabe sind die von Windows.
// Nur fürs Wetter wird der kostenlose Dienst open-meteo.com abgefragt (nur der Ort).
//
// Bauen: build.bat doppelklicken. Geschrieben in C# 5, damit der in Windows
// eingebaute Compiler (.NET Framework 4) reicht.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace WorkplaceStartup
{
    class AppEntry
    {
        public string Name;
        public string Start;
        public string Proc;
    }

    static class Program
    {
        public const string Title = "Workplace Startup";

        [STAThread]
        static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, "WorkplaceStartup-Einzelinstanz", out created))
            {
                if (!created) return; // läuft schon
                Application.EnableVisualStyles();
                Application.Run(new StartupContext());
            }
        }
    }

    // ------------------------------------------------------------------
    // Globales Tastenkürzel
    // ------------------------------------------------------------------
    class HotkeyWindow : NativeWindow, IDisposable
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public event Action Pressed;
        bool active;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
        }

        // Ersetzt das bisherige Kürzel. Gibt false zurück, wenn es schon belegt ist.
        public bool Set(uint modifiers, uint vk)
        {
            if (active) { UnregisterHotKey(Handle, 1); active = false; }
            active = RegisterHotKey(Handle, 1, modifiers | 0x4000 /* nicht wiederholen */, vk);
            return active;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && Pressed != null) Pressed();
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (active) UnregisterHotKey(Handle, 1);
            DestroyHandle();
        }

        // "Strg+Umschalt+J", "Alt+F9", "F8", "Strg+Alt+Leertaste" ...
        public static bool Parse(string text, out uint modifiers, out uint vk)
        {
            modifiers = 0;
            vk = 0;
            string[] parts = (text ?? "").Split('+');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim().ToLowerInvariant();
                if (p.Length == 0) return false;
                if (i < parts.Length - 1)
                {
                    if (p == "strg" || p == "ctrl" || p == "control") modifiers |= 0x2;
                    else if (p == "umschalt" || p == "shift") modifiers |= 0x4;
                    else if (p == "alt") modifiers |= 0x1;
                    else if (p == "win" || p == "windows") modifiers |= 0x8;
                    else return false;
                    continue;
                }
                string name = p;
                if (name == "leertaste" || name == "leer") name = "space";
                else if (name == "rollen") name = "scroll";
                else if (name == "einfg") name = "insert";
                else if (name == "entf") name = "delete";
                else if (name == "pos1") name = "home";
                else if (name == "ende") name = "end";
                else if (name.Length == 1 && char.IsDigit(name[0])) name = "d" + name;
                if (name.All(char.IsDigit)) return false;
                Keys key;
                if (!Enum.TryParse(name, true, out key)) return false;
                vk = (uint)(key & Keys.KeyCode);
            }
            return vk != 0;
        }
    }

    // ------------------------------------------------------------------
    // Einstellungen: workplace-startup.ini neben der .exe
    // (oder in %APPDATA%\WorkplaceStartup, falls dort nicht schreibbar)
    // ------------------------------------------------------------------
    class Config
    {
        public const string FileName = "workplace-startup.ini";
        public const string DefaultHotkey = "Strg+Umschalt+J";

        public string Ort = "";
        public string Taste = DefaultHotkey;
        public List<string> Befehle = new List<string>();
        public List<AppEntry> Apps = new List<AppEntry>();

        const string DefaultText =
            "# Workplace Startup – Einstellungen\r\n" +
            "# Nach dem Speichern sofort gültig, kein Neustart nötig.\r\n" +
            "\r\n" +
            "# Tastenkürzel zum Zuhören. Beispiele: Strg+Umschalt+J, Alt+F9, F8, Strg+Alt+Leertaste\r\n" +
            "# Erlaubt: Strg, Umschalt, Alt, Win + eine Taste (A-Z, 0-9, F1-F24, Leertaste, Pause ...)\r\n" +
            "Taste=" + DefaultHotkey + "\r\n" +
            "\r\n" +
            "# Was du sagen kannst, durch Komma getrennt\r\n" +
            "Sprachbefehle=Guten Morgen, Moin, Morgen\r\n" +
            "\r\n" +
            "# Ort fürs Wetter (leer lassen = kein Wetter)\r\n" +
            "Ort=Hamburg\r\n" +
            "\r\n" +
            "# Apps, die starten sollen:\r\n" +
            "# App=Name | Pfad oder Befehl | Prozessname im Task-Manager (ohne .exe)\r\n" +
            "# Läuft der Prozess schon, wird die App übersprungen. Zeile mit # davor = aus.\r\n" +
            "App=Docker Desktop | C:\\Program Files\\Docker\\Docker\\Docker Desktop.exe | Docker Desktop\r\n" +
            "App=Teams | msteams: | ms-teams\r\n" +
            "App=Outlook | outlook.exe | OUTLOOK\r\n" +
            "App=VS Code | %LOCALAPPDATA%\\Programs\\Microsoft VS Code\\Code.exe | Code\r\n" +
            "# App=GitHub im Browser | https://github.com |\r\n";

        static string path;

        public static string FilePath
        {
            get
            {
                if (path != null) return path;
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string beside = Path.Combine(dir, FileName);
                if (File.Exists(beside)) return path = beside;
                try
                {
                    string old = Path.Combine(dir, "jarvis.ini"); // ältere Version übernehmen
                    if (File.Exists(old)) File.Copy(old, beside);
                    else File.WriteAllText(beside, DefaultText, new UTF8Encoding(true));
                    return path = beside;
                }
                catch
                {
                    string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WorkplaceStartup");
                    Directory.CreateDirectory(appData);
                    path = Path.Combine(appData, FileName);
                    if (!File.Exists(path)) File.WriteAllText(path, DefaultText, new UTF8Encoding(true));
                    return path;
                }
            }
        }

        public static Config Load()
        {
            var c = new Config();
            foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string val = line.Substring(eq + 1).Trim();
                if (key == "ort")
                {
                    c.Ort = val;
                }
                else if (key == "taste")
                {
                    if (val.Length > 0) c.Taste = val;
                }
                else if (key == "sprachbefehle")
                {
                    foreach (string b in val.Split(','))
                        if (b.Trim().Length > 0) c.Befehle.Add(b.Trim());
                }
                else if (key == "app")
                {
                    string[] p = val.Split('|');
                    if (p.Length >= 2 && p[1].Trim().Length > 0)
                    {
                        c.Apps.Add(new AppEntry
                        {
                            Name = p[0].Trim(),
                            Start = p[1].Trim(),
                            Proc = p.Length > 2 ? p[2].Trim() : ""
                        });
                    }
                }
            }
            if (c.Befehle.Count == 0) c.Befehle.AddRange(new[] { "Guten Morgen", "Moin", "Morgen" });
            return c;
        }
    }

    // ------------------------------------------------------------------
    // Wetter über open-meteo.com (kostenlos, kein Schlüssel)
    // ------------------------------------------------------------------
    static class Weather
    {
        static double D(object o)
        {
            return Convert.ToDouble(o, CultureInfo.InvariantCulture);
        }

        static string Desc(int code)
        {
            if (code == 0) return "klar";
            if (code == 1) return "überwiegend klar";
            if (code == 2) return "teils bewölkt";
            if (code == 3) return "bedeckt";
            if (code == 45 || code == 48) return "neblig";
            if (code >= 51 && code <= 57) return "es nieselt";
            if (code == 61 || code == 63) return "es regnet";
            if (code == 65) return "es regnet stark";
            if (code == 66 || code == 67) return "es gibt gefrierenden Regen";
            if (code >= 71 && code <= 77) return "es schneit";
            if (code >= 80 && code <= 82) return "es gibt Regenschauer";
            if (code == 85 || code == 86) return "es gibt Schneeschauer";
            if (code >= 95) return "es gewittert";
            return "wechselhaft";
        }

        public static string Get(string ort)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    if (wc.Proxy != null) wc.Proxy.Credentials = CredentialCache.DefaultCredentials; // Firmen-Proxy
                    var js = new JavaScriptSerializer();

                    var geo = js.Deserialize<Dictionary<string, object>>(wc.DownloadString(
                        "https://geocoding-api.open-meteo.com/v1/search?count=1&language=de&name=" + Uri.EscapeDataString(ort)));
                    object results;
                    if (!geo.TryGetValue("results", out results) || results == null || ((IList)results).Count == 0)
                        return "Den Ort " + ort + " habe ich fürs Wetter nicht gefunden.";
                    var place = (Dictionary<string, object>)((IList)results)[0];

                    string url = string.Format(CultureInfo.InvariantCulture,
                        "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}" +
                        "&current=temperature_2m,weather_code&daily=temperature_2m_max,precipitation_probability_max" +
                        "&forecast_days=1&timezone=auto",
                        D(place["latitude"]), D(place["longitude"]));
                    var w = js.Deserialize<Dictionary<string, object>>(wc.DownloadString(url));
                    var cur = (Dictionary<string, object>)w["current"];
                    var day = (Dictionary<string, object>)w["daily"];

                    int temp = (int)Math.Round(D(cur["temperature_2m"]));
                    int code = (int)D(cur["weather_code"]);
                    int max = (int)Math.Round(D(((IList)day["temperature_2m_max"])[0]));
                    object rainObj = ((IList)day["precipitation_probability_max"])[0];
                    int rain = rainObj == null ? 0 : (int)D(rainObj);
                    string name = place.ContainsKey("name") ? Convert.ToString(place["name"]) : ort;

                    string s = "In " + name + " sind es " + temp + " Grad und " + Desc(code) + ", heute bis " + max + " Grad.";
                    if (rain >= 50) s += " Nimm lieber einen Schirm mit.";
                    return s;
                }
            }
            catch
            {
                return "Das Wetter konnte ich gerade nicht abrufen.";
            }
        }
    }

    // ------------------------------------------------------------------
    // Die eigentliche App: Taskleisten-Symbol, Zuhören, Startroutine
    // ------------------------------------------------------------------
    class StartupContext : ApplicationContext
    {
        readonly NotifyIcon tray;
        readonly HotkeyWindow hotkey;
        readonly Control ui;
        readonly FileSystemWatcher watcher;
        readonly System.Windows.Forms.Timer reloadTimer;
        readonly ToolStripMenuItem listenItem;
        string hotkeyText = Config.DefaultHotkey;
        bool hotkeyOk;
        int busy; // 0 = frei, 1 = beschäftigt

        public StartupContext()
        {
            ui = new Control();
            ui.CreateControl();
            IntPtr forceHandle = ui.Handle;

            var menu = new ContextMenuStrip();
            listenItem = new ToolStripMenuItem("Zuhören", null, delegate { Listen(); });
            menu.Items.Add(listenItem);
            menu.Items.Add("Apps jetzt starten (ohne Sprachbefehl)", null, delegate { RunInBackground(Routine); });
            menu.Items.Add("Einstellungen öffnen", null, delegate { OpenConfig(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Beenden", null, delegate { ExitThread(); });

            tray = new NotifyIcon();
            tray.Icon = MakeIcon();
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Listen(); };

            hotkey = new HotkeyWindow();
            hotkey.Pressed += Listen;

            string file = Config.FilePath; // legt die Einstellungsdatei beim ersten Start an
            ApplyConfig(false);
            Balloon(hotkeyOk
                ? "Ich laufe im Hintergrund. Drück " + hotkeyText + " und sag „Guten Morgen“."
                : "Ich laufe, aber das Tastenkürzel " + hotkeyText + " geht nicht. Klick auf mein Symbol unten rechts oder ändere die Taste in den Einstellungen.");

            // Einstellungen beobachten: nach dem Speichern sofort übernehmen
            reloadTimer = new System.Windows.Forms.Timer();
            reloadTimer.Interval = 700;
            reloadTimer.Tick += delegate { reloadTimer.Stop(); ApplyConfig(true); };
            watcher = new FileSystemWatcher(Path.GetDirectoryName(file), Path.GetFileName(file));
            watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size;
            watcher.SynchronizingObject = ui;
            FileSystemEventHandler changed = delegate { reloadTimer.Stop(); reloadTimer.Start(); };
            watcher.Changed += changed;
            watcher.Created += changed;
            watcher.Renamed += delegate { reloadTimer.Stop(); reloadTimer.Start(); };
            watcher.EnableRaisingEvents = true;
        }

        void ApplyConfig(bool announce)
        {
            Config cfg;
            try { cfg = Config.Load(); }
            catch { return; } // Datei wird gerade gespeichert – der nächste Durchlauf klappt

            uint mods, vk;
            string wanted = cfg.Taste;
            bool valid = HotkeyWindow.Parse(wanted, out mods, out vk);
            if (!valid)
            {
                if (announce) Balloon("Das Tastenkürzel „" + wanted + "“ verstehe ich nicht. Beispiel: Strg+Umschalt+J oder Alt+F9.");
                if (hotkeyOk) return; // altes Kürzel behalten
                wanted = Config.DefaultHotkey;
                HotkeyWindow.Parse(wanted, out mods, out vk);
            }

            if (announce && hotkeyOk && string.Equals(wanted, hotkeyText, StringComparison.OrdinalIgnoreCase)) return;

            hotkeyOk = hotkey.Set(mods, vk);
            hotkeyText = wanted;
            listenItem.Text = "Zuhören (" + hotkeyText + ")";
            string tip = Program.Title + " – " + hotkeyText;
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            if (announce)
                Balloon(hotkeyOk
                    ? "Neues Tastenkürzel: " + hotkeyText
                    : "Das Tastenkürzel " + hotkeyText + " ist schon von einem anderen Programm belegt. Nimm ein anderes.");
        }

        protected override void ExitThreadCore()
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
            hotkey.Dispose();
            tray.Visible = false;
            tray.Dispose();
            base.ExitThreadCore();
        }

        void Ui(Action a)
        {
            try { ui.BeginInvoke(a); } catch { }
        }

        void Balloon(string text)
        {
            if (text.Length > 250) text = text.Substring(0, 250);
            tray.ShowBalloonTip(6000, Program.Title, text, ToolTipIcon.None);
        }

        void SetTip(string text)
        {
            Ui(delegate { tray.Text = text.Length > 63 ? text.Substring(0, 63) : text; });
        }

        void RunInBackground(Action work)
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            var t = new Thread(delegate()
            {
                try { work(); }
                catch (Exception ex) { string m = ex.Message; Ui(delegate { Balloon("Fehler: " + m); }); }
                finally { SetTip(Program.Title + " – " + hotkeyText); Interlocked.Exchange(ref busy, 0); }
            });
            t.IsBackground = true;
            t.Start();
        }

        void Listen()
        {
            RunInBackground(delegate
            {
                Config cfg = Config.Load();
                RecognizerInfo info = SpeechRecognitionEngine.InstalledRecognizers()
                    .FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == "de");
                if (info == null)
                {
                    Ui(delegate { Balloon("Keine deutsche Windows-Spracherkennung gefunden. Einstellungen > Zeit und Sprache > Sprache > Deutsch > Optionen > Spracherkennung."); });
                    return;
                }

                string heard = null;
                using (var engine = new SpeechRecognitionEngine(info))
                {
                    var gb = new GrammarBuilder();
                    gb.Culture = info.Culture;
                    gb.Append(new Choices(cfg.Befehle.ToArray()));
                    engine.LoadGrammar(new Grammar(gb));
                    engine.SetInputToDefaultAudioDevice();
                    engine.InitialSilenceTimeout = TimeSpan.FromSeconds(5);
                    engine.EndSilenceTimeout = TimeSpan.FromMilliseconds(600);
                    engine.BabbleTimeout = TimeSpan.FromSeconds(6);

                    SetTip("Hört zu …");
                    Tone(true);
                    RecognitionResult result = engine.Recognize(TimeSpan.FromSeconds(8));
                    if (result != null && result.Confidence >= 0.45f) heard = result.Text;
                }

                if (heard == null)
                {
                    Tone(false);
                    string first = cfg.Befehle[0];
                    Ui(delegate { Balloon("Nichts verstanden. Drück noch mal und sag „" + first + "“."); });
                    return;
                }
                Routine();
            });
        }

        void Routine()
        {
            SetTip("Starte deine Apps …");
            Config cfg = Config.Load();
            var started = new List<string>();
            var failed = new List<string>();

            foreach (AppEntry app in cfg.Apps)
            {
                try
                {
                    if (app.Proc.Length > 0 && Process.GetProcessesByName(app.Proc).Length > 0) continue; // läuft schon
                    var psi = new ProcessStartInfo(Environment.ExpandEnvironmentVariables(app.Start));
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    started.Add(app.Name);
                }
                catch
                {
                    failed.Add(app.Name);
                }
            }

            int hour = DateTime.Now.Hour;
            var sb = new StringBuilder(hour < 11 ? "Guten Morgen!" : hour < 18 ? "Hallo!" : "Guten Abend!");
            if (cfg.Ort.Length > 0)
            {
                SetTip("Schaue nach dem Wetter …");
                sb.Append(" ").Append(Weather.Get(cfg.Ort));
            }
            if (failed.Count > 0)
                sb.Append(" ").Append(string.Join(" und ", failed)).Append(failed.Count == 1 ? " konnte" : " konnten").Append(" ich nicht starten.");
            else
                sb.Append(started.Count > 0 ? " Deine Apps starten." : " Deine Apps laufen schon.");

            string text = sb.ToString();
            Ui(delegate { Balloon(text); });
            Speak(text);
        }

        static void Speak(string text)
        {
            try
            {
                using (var synth = new SpeechSynthesizer())
                {
                    InstalledVoice voice = synth.GetInstalledVoices()
                        .FirstOrDefault(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "de");
                    if (voice != null) synth.SelectVoice(voice.VoiceInfo.Name);
                    synth.SetOutputToDefaultAudioDevice();
                    synth.Speak(text);
                }
            }
            catch { }
        }

        static void Tone(bool up)
        {
            try
            {
                if (up) { Console.Beep(660, 80); Console.Beep(880, 110); }
                else { Console.Beep(700, 80); Console.Beep(520, 110); }
            }
            catch { }
        }

        static void OpenConfig()
        {
            try { Process.Start("notepad.exe", "\"" + Config.FilePath + "\""); } catch { }
        }

        // Kleiner orangefarbener Stern als Taskleisten-Symbol
        static Icon MakeIcon()
        {
            var bmp = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var pen = new Pen(Color.FromArgb(224, 122, 82), 3.2f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float[] len = { 14, 11, 13, 10.5f, 12.5f, 11.5f, 14, 10.5f, 13, 11, 13.5f, 10.5f };
                for (int i = 0; i < 12; i++)
                {
                    double a = 0.1 + i * Math.PI / 6;
                    g.DrawLine(pen, 16f, 16f, 16f + (float)Math.Cos(a) * len[i], 16f + (float)Math.Sin(a) * len[i]);
                }
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }
}
