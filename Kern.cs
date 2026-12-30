using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace DL9LAZeit
{
    /// <summary>Das Herz des Dienstes: fragt regelmäßig die Server, führt die Uhr nach, merkt sich den Verlauf.</summary>
    class Kern
    {
        struct Punkt { public DateTime Wann; public double Abstand; }

        readonly object schloss = new object();
        readonly AutoResetEvent wecker = new AutoResetEvent(false);
        readonly IUhr uhr; readonly Regler regler = new Regler();
        readonly string protokollDatei;
        readonly List<string> protokoll = new List<string>();
        readonly List<Punkt> verlauf = new List<Punkt>();
        Einstellungen stand;
        Thread faden; volatile bool ende, neuLaden, sofort, aufgewacht;
        List<Messung> ergebnis; bool misst;
        List<Messung> letzte = new List<Messung>();
        string meldung = "", uhrFehler = "";
        double unsicher, letzteGut = -1, letzteFrage = -1000, naechste; int fehlversuche; bool bestaetigen;
        DateTime letzteGutUtc;

        public Kern(IUhr uhr, string protokollDatei) { this.uhr = uhr; this.protokollDatei = protokollDatei; }

        static double Mono { get { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; } }

        public void Start()
        {
            stand = Einstellungen.Laden();
            using (var k = Registry.LocalMachine.OpenSubKey(Einstellungen.Ort))
            {
                double d;
                if (k != null && double.TryParse(k.GetValue("Drift") as string, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && Math.Abs(d) < 300e-6) regler.Drift = d;
            }
            Schreibe("Dienst gestartet, Version " + Programm.Version);
            naechste = Mono;
            faden = new Thread(Schleife) { IsBackground = true, Name = "Uhr", Priority = ThreadPriority.AboveNormal };
            faden.Start();
        }
        public void Stopp()
        {
            ende = true; wecker.Set();
            if (faden != null) faden.Join(5000);
            uhr.Freigeben();
            Schreibe("Dienst beendet");
        }
        public void Jetzt() { sofort = true; wecker.Set(); }
        public void NeuLaden() { neuLaden = true; wecker.Set(); }
        public void Aufgewacht() { aufgewacht = true; wecker.Set(); }

        void Schleife()
        {
            double vor = Mono; var ankerAlt = Anker.Grob();
            while (!ende)
            {
                try
                {
                    double jetzt = Mono, dt = jetzt - vor; vor = jetzt;
                    var a = Anker.Grob();
                    lock (schloss)
                    {
                        // Ist die Uhr von allein gelaufen, oder hat jemand sie verstellt?
                        double erwartet = (a.Stopp - ankerAlt.Stopp) / (double)Stopwatch.Frequency * (1 + regler.Gang * 1e-6);
                        double sprung = (a.Utc - ankerAlt.Utc) / 1e7 - erwartet;
                        ankerAlt = a;
                        double ppm = regler.Takt(dt, misst);
                        if (aufgewacht || Math.Abs(sprung) > 0.1)
                        {
                            regler.Verstellt(sprung);
                            Schreibe(aufgewacht ? "PC ist aufgewacht, Uhr wird neu geprüft" : "Uhr wurde von außen um " + Text.Dauer(sprung) + " verstellt (oder der PC hat geschlafen)");
                            aufgewacht = false; ergebnis = null; fehlversuche = 0;
                            naechste = jetzt + (misst ? 12 : 1);        // eine laufende Messung zählt nicht mehr
                            entwertet = misst;
                        }
                        Gang(misst ? 0 : ppm);
                        if (neuLaden) { neuLaden = false; stand = Einstellungen.Laden(); letzte.Clear(); fehlversuche = 0; Schreibe("Neue Einstellungen übernommen"); sofort = true; }
                        if (sofort) { sofort = false; naechste = Math.Min(naechste, Math.Max(jetzt, letzteFrage + 10)); }    // nicht öfter als alle 10 Sekunden fragen
                        if (ergebnis != null) { var e = ergebnis; ergebnis = null; misst = false; if (entwertet) entwertet = false; else if (Auswerten(e, jetzt)) ankerAlt = Anker.Grob(); }
                        if (!misst && jetzt >= naechste) Messen(jetzt);
                    }
                }
                catch (Exception x) { lock (schloss) { Schreibe("Unerwarteter Fehler: " + x.Message); misst = false; naechste = Mono + 60; } }
                wecker.WaitOne(1000, false);
            }
        }
        bool entwertet;

        void Gang(double ppm)
        {
            try { regler.Gesetzt(uhr.Gang(ppm)); if (uhrFehler.StartsWith("Nachführen")) uhrFehler = ""; }
            catch (Win32Exception x)
            {
                regler.Gesetzt(0);
                if (uhrFehler == "") { uhrFehler = "Nachführen der Uhr abgelehnt: " + x.Message; Schreibe(uhrFehler); }
            }
        }

        void Messen(double jetzt)
        {
            misst = true; entwertet = false; letzteFrage = jetzt; Gang(0);
            var server = stand.Server.ToArray();
            regler.SprungAb = stand.SprungAb;
            new Thread(() =>
            {
                var antworten = new Messung[server.Length];
                var faeden = new Thread[server.Length];
                for (int i = 0; i < server.Length; i++)
                {
                    int n = i;
                    faeden[n] = new Thread(() =>
                    {
                        Messung m;
                        try { m = Ntp.Frage(server[n], uhr, 4, 700); }
                        catch (Exception x) { m = new Messung { Server = server[n], Fehler = x.Message }; }
                        lock (antworten) antworten[n] = m;
                    }) { IsBackground = true };
                    faeden[n].Start();
                }
                var bis = Mono + 11;
                foreach (var f in faeden) f.Join((int)Math.Max(1, (bis - Mono) * 1000));
                var liste = new List<Messung>();
                lock (antworten) for (int i = 0; i < server.Length; i++) liste.Add(antworten[i] ?? new Messung { Server = server[i], Fehler = "keine Antwort" });
                lock (schloss) ergebnis = liste;
                wecker.Set();
            }) { IsBackground = true }.Start();
        }

        /// <summary>true, wenn die Uhr dabei gestellt wurde</summary>
        bool Auswerten(List<Messung> alle, double jetzt)
        {
            string grund;
            double? erwartet = letzteGut >= 0 && jetzt - letzteGut < 7200 ? regler.Rest : (double?)null;
            var m = Auswahl.Waehle(alle, stand.Server.Count, erwartet, out grund);
            letzte = alle;
            if (m == null)
            {
                fehlversuche++;
                naechste = jetzt + Math.Min(stand.Minuten * 60, fehlversuche < 4 ? 10 * fehlversuche : 60 * Math.Min(fehlversuche - 3, 10));
                if (grund != meldung) Schreibe(grund);
                meldung = grund;
                return false;
            }
            bool stellen = regler.Neu(m.Abstand), gestellt = false;
            string wie = "";
            if (stellen)
            {
                try
                {
                    bool stur = regler.Stur;
                    uhr.Stellen(m.Abstand); regler.Gestellt(); gestellt = true;
                    wie = stur ? ", Nachführen wirkt nicht, Uhr gestellt" : ", Uhr gestellt";
                    uhrFehler = bestaetigen || stur ? "Die Uhr bleibt nicht, wie sie gestellt wird. Vermutlich stellt ein anderes Programm sie auch" : "";
                }
                catch (Win32Exception x) { uhrFehler = "Stellen der Uhr abgelehnt: " + x.Message; wie = ", " + uhrFehler; }
            }
            else if (Math.Abs(m.Abstand) >= 0.002) wie = ", wird sanft nachgeführt";
            Schreibe("Abgleich mit " + m.Server + ": PC-Uhr ging " + Text.VorNach(m.Abstand) + wie);
            if (!gestellt && !stellen && Math.Abs(m.Abstand) < 0.015 && uhrFehler.StartsWith("Die Uhr")) uhrFehler = "";
            meldung = ""; unsicher = m.Unsicher;
            bool frueh = letzteGut < 0 || gestellt || bestaetigen;
            letzteGut = jetzt; letzteGutUtc = DateTime.UtcNow; fehlversuche = 0;
            verlauf.Add(new Punkt { Wann = letzteGutUtc, Abstand = m.Abstand });
            while (verlauf.Count > 400 || verlauf.Count > 1 && letzteGutUtc - verlauf[0].Wann > TimeSpan.FromHours(24)) verlauf.RemoveAt(0);
            // nach dem Start und nach dem Stellen bald noch einmal nachsehen, danach im gewohnten Abstand
            naechste = jetzt + (gestellt && !bestaetigen ? 15 : frueh && !gestellt ? 300 : stand.Minuten * 60);
            bestaetigen = gestellt;
            try { using (var k = Registry.LocalMachine.CreateSubKey(Einstellungen.Ort)) k.SetValue("Drift", regler.Drift.ToString("R", CultureInfo.InvariantCulture)); }
            catch (UnauthorizedAccessException) { }
            return gestellt;
        }

        void Schreibe(string s)
        {
            string z = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss") + "  " + s.Replace("\r", "").Replace("\n", " ");
            lock (schloss)
            {
                protokoll.Add(z);
                if (protokoll.Count > 200) protokoll.RemoveAt(0);
                try
                {
                    if (protokollDatei == null) return;
                    var f = new FileInfo(protokollDatei);
                    if (f.Exists && f.Length > 500000) { File.Delete(protokollDatei + ".alt"); File.Move(protokollDatei, protokollDatei + ".alt"); }
                    File.AppendAllText(protokollDatei, z + "\r\n", Encoding.UTF8);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>Alles, was das Fenster anzeigt, als Zeilen "name=wert".</summary>
        public string Lage()
        {
            var c = CultureInfo.InvariantCulture; var b = new StringBuilder();
            lock (schloss)
            {
                double j = Mono;
                b.Append("version=").Append(Programm.Version).Append('\n');
                b.Append("abgeglichen=").Append(letzteGut >= 0 ? "1" : "0").Append('\n');
                b.Append("misst=").Append(misst ? "1" : "0").Append('\n');
                b.Append("abstand=").Append(regler.Rest.ToString("R", c)).Append('\n');
                b.Append("unsicher=").Append((unsicher + (letzteGut >= 0 ? (j - letzteGut) * 2e-6 : 0)).ToString("R", c)).Append('\n');
                b.Append("alter=").Append((letzteGut >= 0 ? j - letzteGut : -1).ToString("F0", c)).Append('\n');
                b.Append("naechste=").Append(Math.Max(0, naechste - j).ToString("F0", c)).Append('\n');
                b.Append("drift=").Append((regler.Drift * 1e6).ToString("F2", c)).Append('\n');
                b.Append("gang=").Append(regler.Gang.ToString("F1", c)).Append('\n');
                b.Append("meldung=").Append(meldung).Append('\n');
                b.Append("uhrfehler=").Append(uhrFehler.Replace("\n", " ").Replace("\r", "")).Append('\n');
                foreach (var m in letzte)
                    b.Append("server=").Append(string.Join("\t", new[] { m.Server, m.Gut ? "1" : "0", m.Einig ? "1" : "0", m.Genommen ? "1" : "0", m.Abstand.ToString("R", c), m.Laufzeit.ToString("R", c), m.Stratum.ToString(c), m.Fehler.Replace("\n", " ").Replace("\r", "").Replace("\t", " ") })).Append('\n');
                foreach (var p in verlauf) b.Append("punkt=").Append(((p.Wann - new DateTime(1970, 1, 1)).TotalSeconds).ToString("F0", c)).Append('\t').Append(p.Abstand.ToString("F6", c)).Append('\n');
                foreach (var z in protokoll) b.Append("zeile=").Append(z).Append('\n');
            }
            return b.ToString();
        }
    }

    static class Text
    {
        public static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
        /// <summary>0,4 ms / 33 ms / 1,25 s / 3 min / 2 h</summary>
        public static string Dauer(double s)
        {
            s = Math.Abs(s);
            if (s < 0.00995) return (s * 1000).ToString("0.0", De) + " ms";
            if (s < 0.9995) return (s * 1000).ToString("0", De) + " ms";
            if (s < 90) return s.ToString("0.00", De) + " s";
            if (s < 5400) return (s / 60).ToString("0", De) + " min";
            if (s < 172800) return (s / 3600).ToString("0", De) + " h";
            return (s / 86400).ToString("0", De) + " Tage";
        }
        public static string VorNach(double abstand) { return Dauer(abstand) + (abstand > 0 ? " nach" : " vor"); }
        public static string Rund(double s)
        {
            if (s < 60) return s.ToString("0", De) + " s";
            if (s < 3600) return Math.Floor(s / 60).ToString("0", De) + " min";
            return Math.Floor(s / 3600).ToString("0", De) + " h " + Math.Floor(s % 3600 / 60).ToString("00", De) + " min";
        }
    }
}
