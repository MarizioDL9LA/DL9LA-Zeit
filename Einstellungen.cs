using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Microsoft.Win32;

namespace DL9LAZeit
{
    /// <summary>Einstellungen des Dienstes, stehen in HKLM\SOFTWARE\DL9LA-Zeit. Dort darf jeder lesen, aber nur ein Administrator schreiben.</summary>
    class Einstellungen
    {
        public const string Ort = @"SOFTWARE\DL9LA-Zeit";
        public const int MaxServer = 8;
        public static readonly string[] Vorgabe = { "zeit.dl9la.de", "ptbtime1.ptb.de", "ptbtime2.ptb.de", "ptbtime3.ptb.de", "time.cloudflare.com" };
        public List<string> Server = new List<string>(Vorgabe);
        public int Minuten = 15;
        public double SprungAb = 1;

        public static Einstellungen Laden()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(Ort))
            {
                var e = new Einstellungen();
                if (k == null) return e;
                return Lesen((k.GetValue("Einstellungen") as string) ?? "") ?? e;
            }
        }
        public void Speichern()
        {
            using (var k = Registry.LocalMachine.CreateSubKey(Ort)) k.SetValue("Einstellungen", Schreiben());
        }

        public string Schreiben()
        {
            return "minuten=" + Minuten + ";sprung=" + SprungAb.ToString(CultureInfo.InvariantCulture) + ";server=" + string.Join(",", Server.ToArray());
        }
        /// <summary>null, wenn etwas nicht stimmt</summary>
        public static Einstellungen Lesen(string text)
        {
            var e = new Einstellungen();
            bool server = false;
            foreach (var teil in text.Split(';'))
            {
                int i = teil.IndexOf('=');
                if (i < 0) continue;
                string was = teil.Substring(0, i), wert = teil.Substring(i + 1);
                if (was == "minuten") { if (!int.TryParse(wert, out e.Minuten) || e.Minuten < 5 || e.Minuten > 1440) return null; }
                else if (was == "sprung") { if (!double.TryParse(wert, NumberStyles.Float, CultureInfo.InvariantCulture, out e.SprungAb) || !(e.SprungAb >= 0.1 && e.SprungAb <= 60)) return null; }
                else if (was == "server")
                {
                    e.Server.Clear(); server = true;
                    foreach (var roh in wert.Split(','))
                    {
                        string s = roh.Trim(), n; int p;
                        if (s.Length == 0) continue;
                        if (!Ntp.Zerlege(s, out n, out p)) return null;
                        if (!e.Server.Contains(s) && e.Server.Count < MaxServer) e.Server.Add(s);
                    }
                }
            }
            return server && e.Server.Count > 0 ? e : null;
        }
    }

    /// <summary>Was nur das Fenster betrifft, gilt für den angemeldeten Benutzer und braucht keine Administratorrechte.</summary>
    static class Ansicht
    {
        const string Ort = @"Software\DL9LA-Zeit";
        static int Hole(string n, int sonst) { using (var k = Registry.CurrentUser.OpenSubKey(Ort)) { object o = k == null ? null : k.GetValue(n); return o is int ? (int)o : sonst; } }
        static void Setze(string n, int w) { using (var k = Registry.CurrentUser.CreateSubKey(Ort)) k.SetValue(n, w); }
        public static int Farben { get { return Hole("Farben", 0); } set { Setze("Farben", value); } }          // 0 wie Windows, 1 hell, 2 dunkel
        /// <summary>Symbol beim Anmelden: ein gewöhnlicher Autostart-Eintrag des Benutzers, auch im Task-Manager zu sehen. Aus heißt, der Eintrag ist weg.</summary>
        public static bool Symbol
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k != null && k.GetValue("DL9LA-Zeit") != null; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Run))
                    if (value) k.SetValue("DL9LA-Zeit", "\"" + Programm.Hier + "\" --ablage"); else k.DeleteValue("DL9LA-Zeit", false);
                Setze("Symbol", value ? 1 : 0);
            }
        }
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        /// <summary>Beim ersten Öffnen einschalten. Wer es schon einmal selbst gewählt hat, behält seine Wahl.</summary>
        public static void Erstmals() { if (Hole("Eingetragen", 0) != 0) return; if (Hole("Symbol", 1) != 0) Symbol = true; Setze("Eingetragen", 1); }
        public static bool WindowsDunkel
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                { object o = k == null ? null : k.GetValue("AppsUseLightTheme"); return !(o is int) || (int)o == 0; }     // Windows 7 kennt das nicht, dort dunkel
            }
        }
    }
}
