using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DL9LAZeit
{
    /// <summary>Farben und Schriften, hell und dunkel, im Stil von APRS-Bake und der Live-Seite.</summary>
    static class Stil
    {
        public static float S = 1;
        public static bool Dunkel = true;
        public static Color Grund, Karte, Rand, Schrift, Leise, Feld, Schwebe;
        public static readonly Color Tuerkis = Color.FromArgb(23, 150, 134), Blau = Color.FromArgb(42, 112, 176);
        public static Color Akzent, Gruen, Gelb, Rot;
        public static Font Normal, Fett, Klein, Titel, Riesig, Uhr;

        public static void Waehle(bool dunkel)
        {
            Dunkel = dunkel;
            if (dunkel)
            {
                Grund = C(0x141C24); Karte = C(0x1D2832); Rand = C(0x2B3946); Schrift = C(0xEAF0F4); Leise = C(0x93A5B3); Feld = C(0x16202A); Schwebe = C(0x273542);
                Akzent = C(0x3CCFBB); Gruen = C(0x4CD38A); Gelb = C(0xF2B84B); Rot = C(0xFF7566);
            }
            else
            {
                Grund = C(0xEEF2F5); Karte = C(0xFFFFFF); Rand = C(0xD8E0E6); Schrift = C(0x1A2530); Leise = C(0x5B6C7A); Feld = C(0xF6F8FA); Schwebe = C(0xE7EDF1);
                Akzent = C(0x0F7F72); Gruen = C(0x1C8A50); Gelb = C(0xB06F00); Rot = C(0xC8392B);
            }
        }
        static Color C(int rgb) { return Color.FromArgb(255, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255); }

        public static void Schriften()
        {
            Normal = F(14, FontStyle.Regular); Fett = F(14, FontStyle.Bold); Klein = F(12, FontStyle.Regular);
            Titel = F(20, FontStyle.Bold); Riesig = new Font("Segoe UI Light", 50 * S, FontStyle.Regular, GraphicsUnit.Pixel); Uhr = new Font("Segoe UI Light", 52 * S, FontStyle.Regular, GraphicsUnit.Pixel);
        }
        static Font F(float px, FontStyle s) { return new Font("Segoe UI", px * S, s, GraphicsUnit.Pixel); }
        public static int P(double v) { return (int)Math.Round(v * S); }
        public static Color Misch(Color a, Color b, double t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }

        public static GraphicsPath Rund(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            var p = new GraphicsPath();
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
        public static void Flaeche(Graphics g, RectangleF r, float radius, Color fuell, Color? rand)
        {
            r.Width -= 1; r.Height -= 1;
            using (var p = Rund(r, radius))
            {
                using (var b = new SolidBrush(fuell)) g.FillPath(b, p);
                if (rand.HasValue) using (var s = new Pen(rand.Value)) g.DrawPath(s, p);
            }
        }
        /// <summary>Stück eines Rings als gefüllte Fläche. Nicht DrawArc nehmen: das wirft bei sehr kleinen Winkeln "Nicht genügend Arbeitsspeicher".</summary>
        public static void Ringstueck(Graphics g, Color c, float mx, float my, float r, float dick, double von, double weit)
        {
            if (!(weit > 0.05)) return;
            int n = Math.Max(1, (int)Math.Ceiling(weit / 1.5)); var p = new PointF[2 * n + 2];
            for (int i = 0; i <= n; i++)
            {
                double w = (von + weit * i / n) * Math.PI / 180, co = Math.Cos(w), si = Math.Sin(w);
                p[i] = new PointF((float)(mx + (r + dick / 2) * co), (float)(my + (r + dick / 2) * si));
                p[2 * n + 1 - i] = new PointF((float)(mx + (r - dick / 2) * co), (float)(my + (r - dick / 2) * si));
            }
            using (var b = new SolidBrush(c)) g.FillPolygon(b, p);
        }
        /// <summary>lage: -1 links, 0 Mitte, 1 rechts; senkrecht immer mittig</summary>
        public static void Schreibe(Graphics g, string t, Font f, Color c, RectangleF r, int lage)
        {
            using (var b = new SolidBrush(c))
            using (var s = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                s.Alignment = lage < 0 ? StringAlignment.Near : lage > 0 ? StringAlignment.Far : StringAlignment.Center;
                s.LineAlignment = StringAlignment.Center; s.Trimming = StringTrimming.EllipsisCharacter; s.FormatFlags |= StringFormatFlags.NoWrap; s.FormatFlags &= ~StringFormatFlags.LineLimit;
                g.DrawString(t, f, b, r, s);
            }
        }
        public static void Absatz(Graphics g, string t, Font f, Color c, RectangleF r)
        {
            using (var b = new SolidBrush(c)) using (var s = (StringFormat)StringFormat.GenericTypographic.Clone()) { s.FormatFlags &= ~StringFormatFlags.NoWrap; g.DrawString(t, f, b, r, s); }
        }
        public static float Breite(Graphics g, string t, Font f) { return g.MeasureString(t, f, 9999, StringFormat.GenericTypographic).Width; }
        public static void Fein(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; }

        /// <summary>Das Zeichen des Programms: Zifferblatt mit Funkwellen.</summary>
        public static void Zeichen(Graphics g, RectangleF r, Color c, Color? grund)
        {
            var z = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.X, r.Y); g.ScaleTransform(r.Width / 32f, r.Height / 32f);
            if (grund.HasValue) using (var b = new SolidBrush(grund.Value)) g.FillEllipse(b, 0.5f, 0.5f, 31, 31);
            using (var s = new Pen(c, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawEllipse(s, 8.5f, 8.5f, 15, 15);
                g.DrawLines(s, new[] { new PointF(16, 11.8f), new PointF(16, 16), new PointF(19, 17.8f) });
                g.DrawArc(s, 3.5f, 3.5f, 25, 25, -38, 76); g.DrawArc(s, 3.5f, 3.5f, 25, 25, 142, 76);
            }
            g.Restore(z);
        }
    }

    /// <summary>Ein Fehler beim Zeichnen darf das Fenster nicht anhalten: Windows zeigt sonst für immer ein rotes Kreuz. Er kommt in eine Datei, das nächste Bild versucht es neu.</summary>
    static class Fehler
    {
        static readonly System.Collections.Generic.List<string> bekannt = new System.Collections.Generic.List<string>();
        public static readonly string Datei = System.IO.Path.Combine(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DL9LA-Zeit"), "fehler.txt");
        public static void Merke(Exception x)
        {
            string t = x.ToString();
            if (bekannt.Count > 20 || bekannt.Contains(t)) return;
            bekannt.Add(t);
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Datei));
                System.IO.File.AppendAllText(Datei, DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss") + "  Version " + Programm.Version + "\r\n" + t + "\r\n\r\n");
            }
            catch (System.IO.IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Grundlage aller eigenen Bedienelemente: flackerfrei, mit Maus und Tastatur bedienbar.</summary>
    class Teil : Control
    {
        protected bool drauf, gedrueckt;
        protected virtual void Zeichne(PaintEventArgs e) { }
        protected sealed override void OnPaint(PaintEventArgs e) { try { Zeichne(e); } catch (Exception x) { Fehler.Merke(x); } }
        public Teil()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent; TabStop = true; Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { drauf = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { drauf = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { gedrueckt = true; if (TabStop) Focus(); Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { gedrueckt = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { gedrueckt = false; Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
            base.OnKeyDown(e);
        }
        protected override bool IsInputKey(Keys k) { return k == Keys.Enter || base.IsInputKey(k); }
        protected bool Fokus { get { return Focused && ShowFocusCues; } }
        protected void Fokusrand(Graphics g, float radius) { if (Fokus) using (var p = Stil.Rund(new RectangleF(1, 1, Width - 3, Height - 3), radius)) using (var s = new Pen(Stil.Akzent, 2 * Stil.S)) g.DrawPath(s, p); }
    }

    enum Art { Haupt, Neben, Kopf, Reiter, Zeichen }

    class Knopf : Teil
    {
        public Art Art; public bool An; public string Bild;
        public Knopf() { AccessibleRole = AccessibleRole.PushButton; }
        protected override void Zeichne(PaintEventArgs e)
        {
            var g = e.Graphics; Stil.Fein(g);
            var r = new RectangleF(0, 0, Width, Height); float rad = 9 * Stil.S;
            Color text = Enabled ? Stil.Schrift : Stil.Misch(Stil.Schrift, Stil.Karte, 0.6);
            if (Art == Art.Haupt)
            {
                using (var p = Stil.Rund(new RectangleF(0, 0, Width - 1, Height - 1), rad))
                using (var b = new LinearGradientBrush(new RectangleF(-1, -1, Width + 2, Height + 2), Farbe(Stil.Tuerkis), Farbe(Stil.Blau), 0f)) g.FillPath(b, p);
                text = Enabled ? Color.White : Stil.Leise;
            }
            else if (Art == Art.Neben) Stil.Flaeche(g, r, rad, drauf && Enabled ? Stil.Schwebe : Stil.Karte, Stil.Rand);
            else if (Art == Art.Zeichen) { if (drauf && Enabled) Stil.Flaeche(g, r, 7 * Stil.S, Stil.Schwebe, null); text = Enabled ? Stil.Leise : Stil.Rand; }
            else
            {
                if (An || drauf) Stil.Flaeche(g, r, rad, Color.FromArgb(An ? 60 : 28, 255, 255, 255), null);
                text = Color.White;
            }
            if (Bild != null) Male(g, text);
            else Stil.Schreibe(g, Text, Art == Art.Haupt || An ? Stil.Fett : Stil.Normal, text, r, 0);
            Fokusrand(g, rad);
        }
        Color Farbe(Color c)
        {
            if (!Enabled) return Stil.Misch(c, Stil.Karte, 0.75);
            return gedrueckt ? Stil.Misch(c, Color.Black, 0.15) : drauf ? Stil.Misch(c, Color.White, 0.12) : c;
        }
        void Male(Graphics g, Color c)
        {
            float m = Math.Min(Width, Height); var z = g.Save();
            g.TranslateTransform((Width - 20 * Stil.S) / 2, (Height - 20 * Stil.S) / 2); g.ScaleTransform(Stil.S, Stil.S);
            using (var s = new Pen(c, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                switch (Bild)
                {
                    case "hoch": g.DrawLines(s, new[] { new PointF(5, 12), new PointF(10, 7), new PointF(15, 12) }); break;
                    case "runter": g.DrawLines(s, new[] { new PointF(5, 8), new PointF(10, 13), new PointF(15, 8) }); break;
                    case "weg": g.DrawLine(s, 6, 6, 14, 14); g.DrawLine(s, 14, 6, 6, 14); break;
                    case "mond":
                        using (var p = new GraphicsPath()) { p.AddArc(3, 3, 14, 14, 13.5f, 243); p.AddArc(7, 1, 12, 12, 219.4f, -168.8f); p.CloseFigure(); g.DrawPath(s, p); }
                        break;
                    case "sonne":
                        g.DrawEllipse(s, 6.5f, 6.5f, 7, 7);
                        for (int i = 0; i < 8; i++) { double w = i * Math.PI / 4; g.DrawLine(s, (float)(10 + 6 * Math.Cos(w)), (float)(10 + 6 * Math.Sin(w)), (float)(10 + 8 * Math.Cos(w)), (float)(10 + 8 * Math.Sin(w))); }
                        break;
                }
            g.Restore(z);
        }
    }

    /// <summary>Mehrere Möglichkeiten nebeneinander, genau eine gilt.</summary>
    class Wahlreihe : Teil
    {
        public string[] Worte = new string[0]; int stelle; int ueber = -1;
        public event EventHandler Gewaehlt;
        public Wahlreihe() { AccessibleRole = AccessibleRole.RadioButton; }
        public int Stelle { get { return stelle; } set { stelle = value; AccessibleDescription = value >= 0 && value < Worte.Length ? Worte[value] : ""; Invalidate(); } }
        int Bei(int x) { return Math.Max(0, Math.Min(Worte.Length - 1, x * Worte.Length / Math.Max(1, Width))); }
        void Nimm(int i) { if (i < 0 || i >= Worte.Length || i == stelle) return; Stelle = i; if (Gewaehlt != null) Gewaehlt(this, EventArgs.Empty); }
        protected override void OnMouseMove(MouseEventArgs e) { int u = Bei(e.X); if (u != ueber) { ueber = u; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { ueber = -1; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Nimm(Bei(e.X)); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Left) Nimm(stelle - 1); else if (e.KeyCode == Keys.Right) Nimm(stelle + 1); base.OnKeyDown(e); }
        protected override void Zeichne(PaintEventArgs e)
        {
            var g = e.Graphics; Stil.Fein(g);
            Stil.Flaeche(g, new RectangleF(0, 0, Width, Height), 9 * Stil.S, Stil.Feld, Stil.Rand);
            float b = Width / (float)Math.Max(1, Worte.Length), l = 3 * Stil.S;
            for (int i = 0; i < Worte.Length; i++)
            {
                var r = new RectangleF(i * b + l, l, b - 2 * l, Height - 2 * l);
                if (i == stelle)
                    using (var p = Stil.Rund(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), 7 * Stil.S))
                    using (var f = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Stil.Tuerkis, Stil.Blau, 0f)) g.FillPath(f, p);
                else if (i == ueber) Stil.Flaeche(g, r, 7 * Stil.S, Stil.Schwebe, null);
                Stil.Schreibe(g, Worte[i], i == stelle ? Stil.Fett : Stil.Normal, i == stelle ? Color.White : Stil.Schrift, r, 0);
            }
            Fokusrand(g, 9 * Stil.S);
        }
    }

    class Schalter : Teil
    {
        bool an; public event EventHandler Umgelegt;
        public Schalter() { AccessibleRole = AccessibleRole.CheckButton; }
        public bool An { get { return an; } set { an = value; AccessibleDescription = value ? "an" : "aus"; Invalidate(); } }
        protected override void OnClick(EventArgs e) { An = !an; if (Umgelegt != null) Umgelegt(this, e); base.OnClick(e); }
        protected override void Zeichne(PaintEventArgs e)
        {
            var g = e.Graphics; Stil.Fein(g);
            var r = new RectangleF(0, 0, Width, Height);
            Stil.Flaeche(g, r, Height / 2f, an ? Stil.Tuerkis : Stil.Feld, an ? Stil.Tuerkis : Stil.Rand);
            float k = Height - 8 * Stil.S;
            using (var b = new SolidBrush(an ? Color.White : Stil.Leise)) g.FillEllipse(b, an ? Width - k - 4 * Stil.S : 4 * Stil.S, 4 * Stil.S - 0.5f, k, k);
            Fokusrand(g, Height / 2f);
        }
    }

    /// <summary>Eine Seite des Fensters. Zeichnet ihren Inhalt über das Ereignis Malen.</summary>
    class Seite : Panel
    {
        public event PaintEventHandler Malen;
        public Seite() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Stil.Grund); }
        protected override void OnPaint(PaintEventArgs e) { OnPaintBackground(e); Stil.Fein(e.Graphics); try { if (Malen != null) Malen(this, e); } catch (Exception x) { Fehler.Merke(x); } }
    }
}
