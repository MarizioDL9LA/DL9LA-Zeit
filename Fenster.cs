using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DL9LAZeit
{
    class Fenster : ApplicationContext
    {
        const int B = 940, H = 620, Kopf = 64;
        readonly Form f = new Form();
        readonly NotifyIcon ablage = new NotifyIcon();
        readonly Icon[] symbole = new Icon[4];
        readonly System.Windows.Forms.Timer bildtakt = new System.Windows.Forms.Timer { Interval = 40 };
        readonly ToolTip tipp = new ToolTip();
        readonly Seite[] seiten = new Seite[4];
        readonly Knopf[] reiter = new Knopf[4];
        readonly EventWaitHandle zeigen, beenden;
        readonly AutoResetEvent holen = new AutoResetEvent(false);
        readonly object schloss = new object();
        Panel kopf; Knopf mond, jetzt, dienstStart, abschalten;
        Lage lage; List<Anderer> andere = new List<Anderer>(); bool gefragt;
        string auftrag = "status"; volatile bool schluss, sichtbar;
        int stufeAlt = -1, seite; string protokollAlt = ""; bool rotGemeldet; DateTime angestossen;

        // Seite Zeitserver und Einstellungen
        Einstellungen stand;
        readonly TextBox[] namen = new TextBox[Einstellungen.MaxServer];
        readonly Knopf[] hoch = new Knopf[Einstellungen.MaxServer], runter = new Knopf[Einstellungen.MaxServer], weg = new Knopf[Einstellungen.MaxServer];
        Knopf dazu, vorgabe, speichern, speichern2; Wahlreihe minuten, sprung, farben; Schalter symbol; TextBox protokoll;
        static readonly int[] MinutenWerte = { 5, 10, 15, 30, 60 };
        static readonly double[] SprungWerte = { 0.5, 1, 2, 5 };
        string hinweis = ""; bool hinweisGut; DateTime hinweisBis;

        static int P(double v) { return Stil.P(v); }
        static RectangleF R(double x, double y, double w, double h) { return new RectangleF((float)x * Stil.S, (float)y * Stil.S, (float)w * Stil.S, (float)h * Stil.S); }

        public Fenster(bool still, EventWaitHandle zeigen, EventWaitHandle beenden)
        {
            this.zeigen = zeigen; this.beenden = beenden;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Stil.S = g.DpiX / 96;
            var platz = Screen.PrimaryScreen.WorkingArea;
            Stil.S = Math.Max(0.75f, Math.Min(Stil.S, Math.Min(platz.Width / (B + 20f), platz.Height / (H + 45f))));
            Stil.Schriften(); FarbenWaehlen();
            stand = Einstellungen.Laden();
            f.AutoScaleMode = AutoScaleMode.None; f.Font = Stil.Normal;
            f.Text = "DL9LA Zeit"; f.FormBorderStyle = FormBorderStyle.FixedSingle; f.MaximizeBox = false;
            f.ClientSize = new Size(P(B), P(H)); f.StartPosition = FormStartPosition.CenterScreen;
            try { f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            Aufbau();
            f.FormClosing += (o, e) => { if (e.CloseReason == CloseReason.UserClosing && !schluss) { e.Cancel = true; f.Hide(); } };
            f.VisibleChanged += (o, e) => Sichtbar();
            f.Resize += (o, e) => Sichtbar();
            var griff = f.Handle;                           // damit BeginInvoke auch ohne sichtbares Fenster geht
            f.HandleCreated += (o, e) => Titelleiste();

            for (int i = 0; i < 4; i++) symbole[i] = Symbol(new[] { Color.FromArgb(110, 120, 130), Color.FromArgb(30, 150, 85), Color.FromArgb(214, 140, 20), Color.FromArgb(200, 55, 42) }[i]);
            var m = new ContextMenuStrip { ShowImageMargin = false };
            m.Items.Add("Öffnen", null, (o, e) => Zeige()).Font = new Font(m.Font, FontStyle.Bold);
            m.Items.Add("Jetzt abgleichen", null, (o, e) => Jetzt());
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Symbol ausblenden (Dienst läuft weiter)", null, (o, e) => Schluss());
            ablage.ContextMenuStrip = m; ablage.Icon = symbole[0]; ablage.Text = "DL9LA Zeit";
            ablage.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) Zeige(); };
            ablage.BalloonTipClicked += (o, e) => Zeige();
            ablage.Visible = true;

            bildtakt.Tick += (o, e) => { if (seite == 0) seiten[0].Invalidate(new Rectangle(P(16), P(16), P(360), P(400))); };
            new Thread(Zuhoeren) { IsBackground = true }.Start();
            new Thread(Holen) { IsBackground = true }.Start();
            Seite_(0); Felder();
            if (!still) Zeige();
            Neu();
        }

        void Sichtbar()
        {
            sichtbar = f.Visible && f.WindowState != FormWindowState.Minimized;
            bildtakt.Enabled = sichtbar;
            if (sichtbar) holen.Set();
        }
        void Zeige()
        {
            f.Show();
            if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
            f.Activate(); Titelleiste();
        }
        void Schluss() { if (schluss) return; schluss = true; bildtakt.Stop(); ablage.Visible = false; f.Close(); ExitThread(); }

        // -- im Hintergrund: Zurufe von anderen Starts und die Meldungen des Dienstes
        void Zuhoeren()
        {
            while (!schluss)
            {
                int n = WaitHandle.WaitAny(new WaitHandle[] { zeigen, beenden });
                Los(n == 0 ? (MethodInvoker)Zeige : Schluss);
                if (n == 1) return;
            }
        }
        void Los(MethodInvoker was) { try { f.BeginInvoke(was); } catch (InvalidOperationException) { } }
        void Holen()
        {
            DateTime suche = DateTime.MinValue; int fehlt = 0;
            while (!schluss)
            {
                string was; lock (schloss) { was = auftrag; auftrag = "status"; }
                var l = Leitung.Frage(was, 1500);
                fehlt = l == null ? fehlt + 1 : 0;
                List<Anderer> a = null;
                if (Math.Abs((DateTime.UtcNow - suche).TotalSeconds) > 60) { try { a = Anderer.Finden(); } catch (Exception) { } suche = DateTime.UtcNow; }
                bool weg_ = fehlt >= 2;
                if (l != null || weg_) Los(() => { lage = l; gefragt = true; if (a != null) andere = a; Neu(); });
                else if (a != null) Los(() => { andere = a; Neu(); });
                holen.WaitOne(sichtbar ? 1000 : 5000, false);
                if (neuSuchen) { neuSuchen = false; suche = DateTime.MinValue; }
            }
        }
        volatile bool neuSuchen;
        void Jetzt() { angestossen = DateTime.UtcNow; lock (schloss) auftrag = "jetzt"; holen.Set(); }

        // -- Einschätzung für FT8: 0 unbekannt, 1 gut, 2 mäßig, 3 schlecht
        int Stufe()
        {
            if (lage == null || !lage.Abgeglichen) return 0;
            double a = Math.Abs(lage.Abstand);
            if (a > 1) return 3;
            return a > 0.25 || lage.Alter > Math.Max(3 * stand.Minuten * 60, 7200) ? 2 : 1;
        }
        string Urteil()
        {
            if (lage == null) return gefragt ? "Dienst läuft nicht" : "Einen Moment";
            if (!lage.Abgeglichen) return lage.Meldung == "" ? "Erster Abgleich läuft" : "Noch kein Abgleich";
            double a = Math.Abs(lage.Abstand);
            string alt = lage.Alter > Math.Max(3 * stand.Minuten * 60, 7200) ? "Lange kein Abgleich" : null;
            return a > 1 ? "Zu ungenau für FT8" : a > 0.5 ? "Grenzwertig für FT8" : alt ?? (a > 0.1 ? "Gut für FT8" : "Perfekt für FT8");
        }
        Color StufenFarbe(int s) { return s == 1 ? Stil.Gruen : s == 2 ? Stil.Gelb : s == 3 ? Stil.Rot : Stil.Leise; }

        void Neu()
        {
            int s = Stufe();
            if (s != stufeAlt) { stufeAlt = s; ablage.Icon = symbole[s]; }
            string t = "DL9LA Zeit: " + Urteil() + (s > 0 ? "\nPC-Uhr geht " + Text.VorNach(lage.Abstand) : "");
            ablage.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            if (s == 3 && !rotGemeldet) { rotGemeldet = true; ablage.ShowBalloonTip(8000, "PC-Uhr zu ungenau für FT8", "Sie geht " + Text.VorNach(lage.Abstand) + ".", ToolTipIcon.Warning); }
            if (s == 1) rotGemeldet = false;
            bool misst = lage != null && lage.Misst || (DateTime.UtcNow - angestossen).TotalSeconds < 2;
            jetzt.Enabled = lage != null && !misst; jetzt.Text = misst ? "Gleicht ab" : "Jetzt abgleichen";
            jetzt.Visible = lage != null || !gefragt; dienstStart.Visible = !jetzt.Visible;
            abschalten.Visible = Stoerer() != null;
            if (lage != null)
            {
                string p = string.Join("\r\n", lage.Protokoll.ToArray());
                if (p != protokollAlt) { protokollAlt = p; protokoll.Text = p; protokoll.SelectionStart = p.Length; protokoll.ScrollToCaret(); }
            }
            if (sichtbar) seiten[seite].Invalidate(false);
        }
        Anderer Stoerer() { return lage == null ? null : andere.Find(x => x.Schaltbar); }

        // -- Aufbau
        T Setze<T>(Control in_, T c, double x, double y, double w, double h) where T : Control { c.SetBounds(P(x), P(y), P(w), P(h)); in_.Controls.Add(c); return c; }
        Knopf Druck(Control in_, string t, Art art, double x, double y, double w, double h, MethodInvoker tut, string hilfe)
        {
            var k = Setze(in_, new Knopf { Text = t, Art = art, AccessibleName = hilfe ?? t }, x, y, w, h);
            k.Click += (o, e) => tut();
            if (hilfe != null) tipp.SetToolTip(k, hilfe);
            return k;
        }

        void Aufbau()
        {
            var k = new Seite(); kopf = Setze(f, k, 0, 0, B, Kopf);
            k.Malen += (o, e) =>
            {
                var g = e.Graphics; var r = new Rectangle(0, 0, kopf.Width, kopf.Height);
                using (var b = new LinearGradientBrush(new Rectangle(-1, -1, r.Width + 2, r.Height + 2), Color.FromArgb(20, 128, 115), Color.FromArgb(38, 100, 165), 0f)) g.FillRectangle(b, r);
                Stil.Zeichen(g, R(16, 12, 40, 40), Color.White, null);
                Stil.Schreibe(g, "DL9LA Zeit", Stil.Titel, Color.White, R(68, 9, 200, 28), -1);
                Stil.Schreibe(g, "made by DL9LA, Version " + Programm.Version, Stil.Klein, Color.FromArgb(215, 236, 240), R(69, 35, 220, 18), -1);
            };
            string[] t = { "Übersicht", "Zeitserver", "Einstellungen", "Protokoll" };
            int[] breit = { 100, 104, 118, 94 }; double x = 446;
            for (int i = 0; i < 4; i++)
            {
                int n = i; seiten[i] = Setze(f, new Seite { Visible = false }, 0, Kopf, B, H - Kopf);
                reiter[i] = Druck(kopf, t[i], Art.Reiter, x, 14, breit[i], 36, () => Seite_(n), null); x += breit[i] + 4;
            }
            mond = Druck(kopf, "", Art.Kopf, 890, 14, 36, 36, () => { Ansicht.Farben = Stil.Dunkel ? 1 : 2; farben.Stelle = Ansicht.Farben; FarbenWaehlen(); Einfaerben(); }, "Hell oder dunkel");

            seiten[0].Malen += (o, e) => MaleUebersicht(e.Graphics);
            jetzt = Druck(seiten[0], "Jetzt abgleichen", Art.Haupt, 740, 32, 168, 38, Jetzt, null);
            dienstStart = Druck(seiten[0], "Dienst starten", Art.Haupt, 740, 32, 168, 38, () => { Hinweis(Programm.AlsAdmin("--dienst-start"), "Dienst läuft", "Der Dienst ließ sich nicht starten"); holen.Set(); }, null);
            abschalten = Druck(seiten[0], "Abschalten", Art.Neben, 788, 503, 120, 32, Abschalten, "Schaltet das andere Programm ab, es wird nichts gelöscht");
            abschalten.Visible = dienstStart.Visible = false;

            // Zeitserver
            seiten[1].Malen += (o, e) => MaleServer(e.Graphics);
            for (int i = 0; i < namen.Length; i++)
            {
                int n = i; double y = 82 + i * 42;
                namen[i] = Setze(seiten[1], new TextBox { BorderStyle = BorderStyle.None, MaxLength = 200, AccessibleName = "Zeitserver " + (i + 1) }, 78, y + 9, 250, 22);
                namen[i].TextChanged += (o, e) => Pruefen();
                hoch[i] = Druck(seiten[1], "", Art.Zeichen, 798, y + 4, 30, 30, () => Tausche(n, n - 1), "Nach oben"); hoch[i].Bild = "hoch";
                runter[i] = Druck(seiten[1], "", Art.Zeichen, 830, y + 4, 30, 30, () => Tausche(n, n + 1), "Nach unten"); runter[i].Bild = "runter";
                weg[i] = Druck(seiten[1], "", Art.Zeichen, 868, y + 4, 30, 30, () => { var l = Eingaben(); l.RemoveAt(n); Zeigen(l); }, "Entfernen"); weg[i].Bild = "weg";
            }
            dazu = Druck(seiten[1], "Server hinzufügen", Art.Neben, 32, 474, 160, 36, () => { var l = Eingaben(); l.Add(""); Zeigen(l); namen[l.Count - 1].Focus(); }, null);
            vorgabe = Druck(seiten[1], "Vorgabe", Art.Neben, 202, 474, 100, 36, () => Zeigen(new List<string>(Einstellungen.Vorgabe)), "Die mitgelieferte Liste wieder eintragen");
            speichern = Druck(seiten[1], "Speichern", Art.Haupt, 768, 474, 140, 36, Speichern, null);

            // Einstellungen
            seiten[2].Malen += (o, e) => MaleEinstellungen(e.Graphics);
            minuten = Setze(seiten[2], new Wahlreihe { Worte = new[] { "5 min", "10 min", "15 min", "30 min", "60 min" }, AccessibleName = "Abgleich alle" }, 528, 77, 380, 36);
            sprung = Setze(seiten[2], new Wahlreihe { Worte = new[] { "0,5 s", "1 s", "2 s", "5 s" }, AccessibleName = "Uhr stellen ab" }, 528, 145, 380, 36);
            minuten.Gewaehlt += (o, e) => Pruefen(); sprung.Gewaehlt += (o, e) => Pruefen();
            speichern2 = Druck(seiten[2], "Speichern", Art.Haupt, 768, 207, 140, 36, Speichern, null);
            farben = Setze(seiten[2], new Wahlreihe { Worte = new[] { "Wie Windows", "Hell", "Dunkel" }, AccessibleName = "Farben", Stelle = Ansicht.Farben }, 528, 325, 380, 36);
            farben.Gewaehlt += (o, e) => { Ansicht.Farben = farben.Stelle; FarbenWaehlen(); Einfaerben(); };
            symbol = Setze(seiten[2], new Schalter { An = Ansicht.Symbol, AccessibleName = "Symbol beim Anmelden zeigen" }, 856, 395, 52, 28);
            symbol.Umgelegt += (o, e) => Ansicht.Symbol = symbol.An;

            seiten[3].Malen += (o, e) => { Stil.Flaeche(e.Graphics, R(16, 16, 908, 524), 14 * Stil.S, Stil.Karte, Stil.Rand); Stil.Schreibe(e.Graphics, "Protokoll", Stil.Titel, Stil.Schrift, R(32, 26, 400, 32), -1); };
            protokoll = Setze(seiten[3], new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, WordWrap = true, AccessibleName = "Protokoll" }, 32, 68, 876, 456);
            Einfaerben();
        }

        void Seite_(int n)
        {
            seite = n;
            for (int i = 0; i < 4; i++) { seiten[i].Visible = i == n; reiter[i].An = i == n; reiter[i].Invalidate(); }
            if (n == 1 || n == 2) Pruefen();
        }
        static void FarbenWaehlen() { int w = Ansicht.Farben; Stil.Waehle(w == 2 || w == 0 && Ansicht.WindowsDunkel); }
        void Einfaerben()
        {
            mond.Bild = Stil.Dunkel ? "sonne" : "mond";
            f.BackColor = Stil.Grund;
            foreach (var s in seiten) s.BackColor = Stil.Grund;
            foreach (var n in namen) { n.BackColor = Stil.Feld; n.ForeColor = Stil.Schrift; n.Font = Stil.Normal; }
            protokoll.BackColor = Stil.Karte; protokoll.ForeColor = Stil.Schrift; protokoll.Font = Stil.Klein;
            Titelleiste(); f.Invalidate(true);
        }
        void Titelleiste()
        {
            int an = Stil.Dunkel ? 1 : 0;
            if (Environment.OSVersion.Version.Major < 10 && Environment.OSVersion.Version < new Version(6, 2) || !f.IsHandleCreated) return;
            try { if (DwmSetWindowAttribute(f.Handle, 20, ref an, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref an, 4); }
            catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int was, ref int wert, int laenge);
        [DllImport("user32")] static extern bool DestroyIcon(IntPtr h);

        static Icon Symbol(Color c)
        {
            int n = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (var b = new Bitmap(n, n))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; float e = n / 16f;
                    using (var p = new SolidBrush(c)) g.FillEllipse(p, 0, 0, n - 0.5f, n - 0.5f);
                    using (var s = new Pen(Color.White, 1.9f * e) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        g.DrawLines(s, new[] { new PointF(7.8f * e, 3.6f * e), new PointF(7.8f * e, 8.2f * e), new PointF(11 * e, 10 * e) });
                }
                IntPtr h = b.GetHicon();
                try { using (var i = Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { DestroyIcon(h); }
            }
        }

        // -- Übersicht
        void MaleUebersicht(Graphics g)
        {
            var c = StufenFarbe(Stufe());
            Stil.Flaeche(g, R(16, 16, 360, 400), 14 * Stil.S, Stil.Karte, Stil.Rand);
            MaleUhr(g);

            // Urteil und Abweichung
            Stil.Flaeche(g, R(392, 16, 532, 208), 14 * Stil.S, Stil.Karte, Stil.Rand);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, R(412, 43, 14, 14));
            Stil.Schreibe(g, Urteil(), Stil.Titel, c, R(436, 34, 296, 32), -1);
            bool da = lage != null && lage.Abgeglichen;
            string zahl = da ? Text.Dauer(lage.Abstand) : "\u2013";
            Stil.Schreibe(g, zahl, Stil.Riesig, Stil.Schrift, R(410, 76, 230, 62), -1);
            if (da)
            {
                float x = 410 + Stil.Breite(g, zahl, Stil.Riesig) / Stil.S + 16;
                Stil.Schreibe(g, Math.Abs(lage.Abstand) < 0.0005 ? "daneben, genauer geht es kaum" : "geht die PC-Uhr " + (lage.Abstand > 0 ? "nach" : "vor"), Stil.Normal, Stil.Schrift, R(x, 90, 900 - x, 20), -1);
                Stil.Schreibe(g, "gemessen auf ± " + Text.Dauer(lage.Unsicher) + " genau", Stil.Klein, Stil.Leise, R(x, 110, 900 - x, 20), -1);
            }
            else Stil.Schreibe(g, lage == null ? gefragt ? "Der Dienst im Hintergrund antwortet nicht." : "" : lage.Meldung != "" ? lage.Meldung : "Die Zeitserver werden gerade gefragt.", Stil.Normal, Stil.Leise, R(460, 96, 440, 24), -1);
            MaleSkala(g, da ? (double?)-lage.Abstand : null);

            // drei Angaben
            string wer = "\u2013"; if (lage != null) foreach (var m in lage.Server) if (m.Genommen) wer = m.Server;
            Angabe(g, 392, 168, "Letzter Abgleich", da ? "vor " + Text.Rund(lage.Alter) : "\u2013");
            Angabe(g, 568, 168, "Nächster Abgleich", lage == null ? "\u2013" : lage.Misst ? "läuft gerade" : "in " + Text.Rund(lage.Naechste));
            Angabe(g, 744, 180, "Zeitserver", wer);

            MaleVerlauf(g);
            MaleLeiste(g);
        }
        void Angabe(Graphics g, double x, double w, string t, string wert)
        {
            Stil.Flaeche(g, R(x, 236, w, 66), 12 * Stil.S, Stil.Karte, Stil.Rand);
            Stil.Schreibe(g, t, Stil.Klein, Stil.Leise, R(x + 14, 246, w - 20, 18), -1);
            Stil.Schreibe(g, wert, Stil.Fett, Stil.Schrift, R(x + 14, 268, w - 20, 22), -1);
        }

        /// <summary>Uhr mit dem 15-Sekunden-Takt von FT8 als Ring.</summary>
        void MaleUhr(Graphics g)
        {
            var u = DateTime.UtcNow; double s = u.TimeOfDay.TotalSeconds % 15; bool gerade = (int)(u.TimeOfDay.TotalSeconds % 30 / 15) == 0;
            float mx = 196 * Stil.S, my = 196 * Stil.S, r = 146 * Stil.S, d = 13 * Stil.S;
            float luecke = 3.2f, teil = 24;
            for (int i = 0; i < 15; i++)
            {
                double voll = Math.Max(0, Math.Min(1, s - i));
                float a = -90 + i * teil + luecke / 2, w = teil - luecke;
                Stil.Ringstueck(g, Stil.Schwebe, mx, my, r, d, a, w);
                Stil.Ringstueck(g, Stil.Misch(Stil.Tuerkis, Stil.Dunkel ? Color.FromArgb(70, 160, 235) : Stil.Blau, i / 14.0), mx, my, r, d, a, w * voll);
            }
            Stil.Schreibe(g, "UTC", Stil.Fett, Stil.Akzent, R(96, 118, 200, 22), 0);
            Ziffern(g, u.ToString("HH:mm:ss"), Stil.Uhr, Stil.Schrift, mx, 178 * Stil.S);
            var o = u.ToLocalTime();
            Stil.Schreibe(g, o.ToString("HH:mm:ss") + " Ortszeit", Stil.Normal, Stil.Schrift, R(96, 214, 200, 22), 0);
            Stil.Schreibe(g, o.ToString("ddd, d. MMMM yyyy", Text.De), Stil.Klein, Stil.Leise, R(96, 236, 200, 20), 0);
            Stil.Schreibe(g, "FT8-Takt: Sekunde " + ((int)s + 1) + " von 15", Stil.Normal, Stil.Schrift, R(36, 360, 320, 22), 0);
            Stil.Schreibe(g, gerade ? "erster Durchgang (gerade)" : "zweiter Durchgang (ungerade)", Stil.Klein, Stil.Leise, R(36, 382, 320, 20), 0);
        }
        /// <summary>Jede Ziffer bekommt gleich viel Platz, sonst zappelt die Uhr.</summary>
        static void Ziffern(Graphics g, string t, Font f, Color c, float mx, float my)
        {
            float z = Stil.Breite(g, "0", f), p = z * 0.5f, b = 0, h = f.Size * 1.5f;
            foreach (char x in t) b += x == ':' ? p : z;
            float l = mx - b / 2;
            foreach (char x in t) { float w = x == ':' ? p : z; Stil.Schreibe(g, x.ToString(), f, c, new RectangleF(l - z, my - h / 2 - (x == ':' ? h * 0.04f : 0), w + 2 * z, h), 0); l += w; }
        }

        /// <summary>Skala von einer Sekunde nach bis eine Sekunde vor, zur Mitte hin gespreizt.</summary>
        void MaleSkala(Graphics g, double? wert)
        {
            float x0 = 416, b = 484, y = 164;
            Func<double, float> X = v => x0 + b / 2 + b / 2 * (float)(Math.Sign(v) * Math.Sqrt(Math.Min(1, Math.Abs(v))));
            Color grund = Stil.Karte;
            foreach (var z in new[] { new { V = 1.0, C = Stil.Rot }, new { V = 0.5, C = Stil.Gelb }, new { V = 0.1, C = Stil.Gruen } })
                using (var p = Stil.Rund(R(X(-z.V), y, X(z.V) - X(-z.V), 10), z.V == 1 ? 5 * Stil.S : 0)) using (var f_ = new SolidBrush(Stil.Misch(z.C, grund, 0.45))) g.FillPath(f_, p);
            foreach (var m in new[] { new { V = -1.0, T = "1 s nach" }, new { V = -0.1, T = "0,1 s" }, new { V = 0.0, T = "0" }, new { V = 0.1, T = "0,1 s" }, new { V = 1.0, T = "1 s vor" } })
                Stil.Schreibe(g, m.T, Stil.Klein, Stil.Leise, m.V == -1 ? R(x0, y + 18, 80, 18) : m.V == 1 ? R(x0 + b - 80, y + 18, 80, 18) : R(X(m.V) - 40, y + 18, 80, 18), m.V == -1 ? -1 : m.V == 1 ? 1 : 0);
            if (wert.HasValue)
            {
                float x = X(wert.Value) * Stil.S;
                using (var h = new SolidBrush(Stil.Karte)) g.FillEllipse(h, x - 11 * Stil.S, (y - 6) * Stil.S, 22 * Stil.S, 22 * Stil.S);
                using (var h = new SolidBrush(Stil.Schrift)) g.FillEllipse(h, x - 8 * Stil.S, (y - 3) * Stil.S, 16 * Stil.S, 16 * Stil.S);
            }
        }

        void MaleVerlauf(Graphics g)
        {
            Stil.Flaeche(g, R(392, 314, 532, 170), 14 * Stil.S, Stil.Karte, Stil.Rand);
            Stil.Schreibe(g, "Abweichung bei jedem Abgleich", Stil.Fett, Stil.Schrift, R(412, 324, 300, 24), -1);
            var l = lage == null ? new List<Lage.Punkt>() : lage.Verlauf;
            if (l.Count < 2) { Stil.Schreibe(g, "Hier entsteht der Verlauf der letzten 24 Stunden.", Stil.Normal, Stil.Leise, R(412, 380, 492, 40), 0); return; }
            double jetzt = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds, von = l[0].Wann, bis = Math.Max(jetzt, von + 60), max = 0.002;
            // Der erste Abgleich und einzelnes Stellen dürfen das Bild nicht platt drücken: Maßstab nach dem Großteil der Punkte
            var werte = new List<double>(); foreach (var p in l) werte.Add(Math.Abs(p.Abstand)); werte.Sort();
            max = Math.Max(max, werte[(int)((werte.Count - 1) * 0.95)] * 1.15);
            foreach (var stufe in new[] { 0.002, 0.005, 0.01, 0.02, 0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10, 60, 600, 3600, 86400 }) if (stufe >= max) { max = stufe; break; }
            float x0 = 476, b = 428, y0 = 358, h = 92;
            using (var p = new Pen(Stil.Rand)) foreach (var v in new[] { -1, 0, 1 })
                {
                    float y = (y0 + h / 2 - v * h / 2) * Stil.S; g.DrawLine(p, x0 * Stil.S, y, (x0 + b) * Stil.S, y);
                    string dauer = max < 1 ? (max * 1000).ToString("0", Text.De) + " ms" : Text.Dauer(max);
                    Stil.Schreibe(g, v == 0 ? "0" : dauer + (v > 0 ? " vor" : " nach"), Stil.Klein, Stil.Leise, R(396, y0 + h / 2 - v * h / 2 - 9, 72, 18), 1);
                }
            var punkte = new PointF[l.Count];
            for (int i = 0; i < l.Count; i++) punkte[i] = new PointF((float)(x0 + (l[i].Wann - von) / (bis - von) * b) * Stil.S, (float)(y0 + h / 2 + Math.Max(-1, Math.Min(1, l[i].Abstand / max)) * h / 2) * Stil.S);
            using (var p = new Pen(Stil.Akzent, 1.8f * Stil.S) { LineJoin = LineJoin.Round }) g.DrawLines(p, punkte);
            if (l.Count < 50) using (var f_ = new SolidBrush(Stil.Akzent)) foreach (var q in punkte) g.FillEllipse(f_, q.X - 3 * Stil.S, q.Y - 3 * Stil.S, 6 * Stil.S, 6 * Stil.S);
            Func<double, string> Zeit = t => new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(t).ToLocalTime().ToString("HH:mm");
            Stil.Schreibe(g, Zeit(von) + " Uhr", Stil.Klein, Stil.Leise, R(x0, 458, 100, 18), -1);
            Stil.Schreibe(g, "jetzt", Stil.Klein, Stil.Leise, R(x0 + b - 100, 458, 100, 18), 1);
        }

        void MaleLeiste(Graphics g)
        {
            // links unter der Uhr: Zustand der Server
            Stil.Flaeche(g, R(16, 428, 360, 56), 12 * Stil.S, Stil.Karte, Stil.Rand);
            int gut = 0, einig = 0; if (lage != null) foreach (var m in lage.Server) { if (m.Gut) gut++; if (m.Einig) einig++; }
            Stil.Schreibe(g, lage == null || lage.Server.Count == 0 ? "Zeitserver" : gut + " von " + lage.Server.Count + " Zeitservern antworten" + (gut > 1 ? ", " + einig + " sind sich einig" : ""), Stil.Normal, Stil.Schrift, R(32, 435, 330, 20), -1);
            Stil.Schreibe(g, lage == null || !lage.Abgeglichen ? "" : Math.Abs(lage.Drift) < 0.05 ? "Eigener Gangfehler wird noch gelernt" : "PC-Uhr läuft " + Math.Abs(lage.Drift * 0.0864).ToString("0.0", Text.De) + " s am Tag zu " + (lage.Drift > 0 ? "langsam" : "schnell") + ", wird ausgeglichen", Stil.Klein, Stil.Leise, R(32, 456, 336, 18), -1);

            // unten: Hinweis oder Warnung
            string t; Color c;
            var a = Stoerer();
            if (hinweis != "" && DateTime.UtcNow < hinweisBis) { t = hinweis; c = hinweisGut ? Stil.Gruen : Stil.Rot; }
            else if (a != null) { t = "Noch jemand stellt die Uhr: " + a.Name + ". Zwei gleichzeitig arbeiten gegeneinander."; c = Stil.Gelb; }
            else if (lage != null && lage.UhrFehler != "") { t = lage.UhrFehler; c = Stil.Rot; }
            else if (lage != null && lage.Meldung != "") { t = lage.Meldung; c = Stil.Gelb; }
            else if (lage != null && lage.Abgeglichen) { t = "Alles in Ordnung. Die Uhr wird im Hintergrund genau gehalten, auch wenn dieses Fenster zu ist."; c = Stil.Gruen; }
            else return;
            Stil.Flaeche(g, R(16, 496, 908, 46), 12 * Stil.S, Stil.Misch(c, Stil.Karte, 0.86), Stil.Misch(c, Stil.Karte, 0.55));
            using (var b = new SolidBrush(c)) g.FillEllipse(b, R(32, 514, 10, 10));
            Stil.Schreibe(g, t, Stil.Normal, Stil.Schrift, R(54, 506, abschalten.Visible ? 720 : 850, 26), -1);
        }

        void Abschalten()
        {
            var a = Stoerer(); if (a == null) return;
            if (MessageBox.Show(f, a.Name + " abschalten?\n\nEs wird nichts gelöscht. Wenn du DL9LA Zeit deinstallierst, wird alles wieder so eingeschaltet, wie es vorher war.", "DL9LA Zeit", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Hinweis(Programm.AlsAdmin("--abschalten " + a.Kennung), "Abgeschaltet: " + a.Name, "Nicht abgeschaltet: " + a.Name);
            neuSuchen = true; holen.Set();
        }
        void Hinweis(bool ok, string gut, string schlecht) { hinweis = ok ? gut : schlecht; hinweisGut = ok; hinweisBis = DateTime.UtcNow.AddSeconds(8); f.Invalidate(true); }

        // -- Zeitserver
        List<string> Eingaben() { var l = new List<string>(); foreach (var n in namen) if (n.Visible || n.Tag != null) l.Add(n.Text.Trim()); return l; }
        void Zeigen(List<string> l)
        {
            for (int i = 0; i < namen.Length; i++)
            {
                bool da = i < l.Count;
                namen[i].Tag = da ? "da" : null; namen[i].Text = da ? l[i] : "";
                namen[i].Visible = hoch[i].Visible = runter[i].Visible = weg[i].Visible = da;
                hoch[i].Enabled = i > 0; runter[i].Enabled = i < l.Count - 1; weg[i].Enabled = l.Count > 1;
            }
            dazu.Enabled = l.Count < namen.Length;
            Pruefen(); seiten[1].Invalidate();
        }
        void Tausche(int a, int b) { var l = Eingaben(); if (b < 0 || b >= l.Count) return; string t = l[a]; l[a] = l[b]; l[b] = t; Zeigen(l); }
        void Felder()
        {
            Zeigen(stand.Server);
            minuten.Stelle = Array.IndexOf(MinutenWerte, stand.Minuten); sprung.Stelle = Array.IndexOf(SprungWerte, stand.SprungAb);
            Pruefen();
        }
        Einstellungen Gewollt()
        {
            var e = new Einstellungen { Minuten = minuten.Stelle < 0 ? stand.Minuten : MinutenWerte[minuten.Stelle], SprungAb = sprung.Stelle < 0 ? stand.SprungAb : SprungWerte[sprung.Stelle] };
            e.Server = Eingaben().FindAll(x => x != "");
            return Einstellungen.Lesen(e.Schreiben());
        }
        void Pruefen() { if (sprung == null || speichern2 == null) return; var e = Gewollt(); speichern.Enabled = speichern2.Enabled = e != null && e.Schreiben() != stand.Schreiben(); seiten[seite].Invalidate(false); }
        void Speichern()
        {
            var e = Gewollt(); if (e == null) return;
            bool ok = Programm.SpeichernAlsAdmin(e);
            if (ok) { stand = Einstellungen.Laden(); Felder(); }
            Hinweis(ok, "Gespeichert, der Dienst arbeitet schon damit", "Nicht gespeichert"); holen.Set();
        }

        void MaleServer(Graphics g)
        {
            Stil.Flaeche(g, R(16, 16, 908, 508), 14 * Stil.S, Stil.Karte, Stil.Rand);
            Stil.Schreibe(g, "Zeitserver", Stil.Titel, Stil.Schrift, R(32, 24, 200, 30), -1);
            Stil.Schreibe(g, "Alle werden gefragt. Genommen wird der oberste, der mit der Mehrheit übereinstimmt.", Stil.Klein, Stil.Leise, R(160, 28, 740, 24), -1);
            string[] t = { "Name oder Adresse", "Zustand", "PC-Uhr geht", "Laufzeit", "Stratum" }; double[] x = { 78, 366, 534, 640, 730 };
            for (int i = 0; i < 5; i++) Stil.Schreibe(g, t[i], Stil.Klein, Stil.Leise, R(x[i], 58, 150, 20), -1);
            var l = Eingaben();
            for (int i = 0; i < l.Count; i++)
            {
                double y = 82 + i * 42; string n; int p; bool ok = l[i] == "" || Ntp.Zerlege(l[i], out n, out p);
                Stil.Schreibe(g, (i + 1).ToString(), Stil.Fett, Stil.Leise, R(32, y, 24, 38), 0);
                Stil.Flaeche(g, R(66, y + 1, 280, 36), 8 * Stil.S, Stil.Feld, ok ? Stil.Rand : Stil.Rot);
                Messung m = lage == null ? null : lage.Server.Find(s => s.Server == l[i]);
                string z = !ok ? "Name ungültig" : m == null ? (l[i] == "" ? "" : "noch nicht gefragt") : !m.Gut ? m.Fehler : m.Genommen ? "wird genommen" : m.Einig ? "stimmt überein" : "weicht ab";
                Color c = !ok || m != null && !m.Gut ? Stil.Rot : m == null ? Stil.Leise : m.Einig ? Stil.Gruen : Stil.Gelb;
                if (z != "") using (var b = new SolidBrush(c)) g.FillEllipse(b, R(366, y + 14, 10, 10));
                Stil.Schreibe(g, z, m != null && m.Genommen ? Stil.Fett : Stil.Normal, Stil.Schrift, R(384, y, 146, 38), -1);
                if (m == null || !m.Gut || !ok) continue;
                Stil.Schreibe(g, Text.VorNach(m.Abstand), Stil.Normal, Stil.Schrift, R(534, y, 104, 38), -1);
                Stil.Schreibe(g, Text.Dauer(m.Laufzeit), Stil.Normal, Stil.Schrift, R(640, y, 86, 38), -1);
                Stil.Schreibe(g, m.Stratum.ToString(), Stil.Normal, Stil.Schrift, R(730, y, 40, 38), -1);
            }
            Fuss(g, 316, 474, 440);
        }
        void Fuss(Graphics g, double x, double y, double w)
        {
            bool frisch = hinweis != "" && DateTime.UtcNow < hinweisBis;
            Stil.Schreibe(g, frisch ? hinweis : "Beim Speichern fragt Windows nach Administratorrechten.", Stil.Klein, frisch ? hinweisGut ? Stil.Gruen : Stil.Rot : Stil.Leise, R(x, y, w, 36), 1);
        }

        // -- Einstellungen
        void MaleEinstellungen(Graphics g)
        {
            Stil.Flaeche(g, R(16, 16, 908, 244), 14 * Stil.S, Stil.Karte, Stil.Rand);
            Stil.Schreibe(g, "Dienst", Stil.Titel, Stil.Schrift, R(32, 26, 400, 32), -1);
            Zeile(g, 74, "Abgleich alle", "So oft werden die Zeitserver gefragt.");
            Zeile(g, 142, "Uhr stellen ab", "Kleinere Abweichungen werden sanft nachgeführt, ohne Sprung.");
            Fuss(g, 32, 207, 716);
            Stil.Flaeche(g, R(16, 272, 908, 176), 14 * Stil.S, Stil.Karte, Stil.Rand);
            Stil.Schreibe(g, "Fenster", Stil.Titel, Stil.Schrift, R(32, 282, 400, 32), -1);
            Zeile(g, 322, "Farben", "Gilt sofort.");
            Zeile(g, 388, "Symbol neben der Uhr beim Anmelden zeigen", "Der Dienst selbst startet immer mit dem PC, auch ohne Symbol.");
        }
        static void Zeile(Graphics g, double y, string t, string u)
        {
            Stil.Schreibe(g, t, Stil.Normal, Stil.Schrift, R(32, y, 480, 22), -1);
            Stil.Schreibe(g, u, Stil.Klein, Stil.Leise, R(32, y + 22, 480, 20), -1);
        }

        protected override void Dispose(bool d) { if (d) { ablage.Dispose(); bildtakt.Dispose(); f.Dispose(); } base.Dispose(d); }
    }
}
