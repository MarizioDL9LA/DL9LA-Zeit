using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace DL9LAZeit
{
    /// <summary>Antwort eines Zeitservers. Zeiten in Sekunden. Abstand = richtige Zeit minus PC-Uhr (positiv: der PC geht nach).</summary>
    class Messung
    {
        public string Server = "", Fehler = "";
        public double Abstand, Laufzeit, Grund;             // Grund = was der Server über seine eigene Ungenauigkeit sagt
        public int Stratum;
        public bool Gut, Einig, Genommen;
        public double Unsicher { get { return Laufzeit / 2 + Grund; } }
    }

    static class Ntp
    {
        const long Basis1900 = 599266080000000000L;         // DateTime-Ticks am 1.1.1900

        /// <summary>Fragt einen Server mehrmals und nimmt die Antwort mit der kürzesten Laufzeit, die ist am genauesten.</summary>
        public static Messung Frage(string eintrag, IUhr uhr, int mal, int pause)
        {
            var beste = new Messung { Server = eintrag, Fehler = "keine Antwort" };
            string name; int port;
            if (!Zerlege(eintrag, out name, out port)) { beste.Fehler = "Name ungültig"; return beste; }
            IPAddress[] alle;
            try { alle = Dns.GetHostAddresses(name); }
            catch (SocketException) { beste.Fehler = "Name nicht gefunden"; return beste; }
            catch (ArgumentException) { beste.Fehler = "Name ungültig"; return beste; }
            var reihe = new List<IPAddress>();
            foreach (var a in alle) if (a.AddressFamily == AddressFamily.InterNetwork && reihe.Count < 2) reihe.Add(a);
            foreach (var a in alle) if (a.AddressFamily == AddressFamily.InterNetworkV6) { reihe.Add(a); break; }
            foreach (var ip in reihe)
            {
                for (int i = 0; i < mal; i++)
                {
                    if (i > 0) System.Threading.Thread.Sleep(pause);
                    var m = Einmal(eintrag, ip, port, uhr);
                    if (m.Gut) { if (!beste.Gut || m.Laufzeit < beste.Laufzeit) beste = m; }
                    else if (!beste.Gut) { beste.Fehler = m.Fehler; if (m.Fehler != "keine Antwort" || i > 0) break; }
                }
                if (beste.Gut) break;
            }
            return beste;
        }

        public static bool Zerlege(string eintrag, out string name, out int port)
        {
            name = (eintrag ?? "").Trim(); port = 123;
            if (name.StartsWith("["))                       // [IPv6]:Port
            {
                int z = name.IndexOf(']');
                if (z < 0) return false;
                string rest = name.Substring(z + 1); name = name.Substring(1, z - 1);
                if (rest.Length > 0 && (rest[0] != ':' || !int.TryParse(rest.Substring(1), out port))) return false;
            }
            else
            {
                int d = name.IndexOf(':');
                if (d >= 0 && d == name.LastIndexOf(':')) { if (!int.TryParse(name.Substring(d + 1), out port)) return false; name = name.Substring(0, d); }
            }
            if (port < 1 || port > 65535 || name.Length == 0 || name.Length > 253) return false;
            foreach (char c in name) if (!(c < 128 && (char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' || c == ':' || c == '%'))) return false;
            return true;
        }

        static Messung Einmal(string eintrag, IPAddress ip, int port, IUhr uhr)
        {
            var m = new Messung { Server = eintrag };
            var raus = new byte[48]; var rein = new byte[512]; var zufall = new byte[8];
            raus[0] = 0x23;                                 // Version 4, Client
            new RNGCryptoServiceProvider().GetBytes(zufall);
            Array.Copy(zufall, 0, raus, 40, 8);             // Zufallszahl statt der eigenen Uhrzeit, daran erkennen wir die echte Antwort
            try
            {
                using (var s = new Socket(ip.AddressFamily, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(new IPEndPoint(ip, port));
                    var anker = uhr.Anker();
                    long t1 = anker.Jetzt();
                    s.Send(raus);
                    long ende = t1 + 15000000;
                    while (true)
                    {
                        long rest = (ende - anker.Jetzt()) / 10000;
                        if (rest <= 0) { m.Fehler = "keine Antwort"; return m; }
                        s.ReceiveTimeout = (int)rest;
                        int n = s.Receive(rein);
                        long t4 = anker.Jetzt();
                        bool meine = n >= 48;
                        for (int i = 0; meine && i < 8; i++) meine = rein[24 + i] == zufall[i];
                        if (meine) return Lesen(m, rein, t1, t4);
                    }
                }
            }
            catch (SocketException x) { m.Fehler = x.SocketErrorCode == SocketError.TimedOut || x.SocketErrorCode == SocketError.WouldBlock ? "keine Antwort" : "nicht erreichbar"; return m; }
        }

        public static Messung Lesen(Messung m, byte[] p, long t1, long t4)
        {
            int li = p[0] >> 6, art = p[0] & 7;
            m.Stratum = p[1];
            m.Grund = Kurz(p, 4) / 2 + Kurz(p, 8);
            if (art != 4) { m.Fehler = "falsche Antwort"; return m; }
            if (m.Stratum == 0) { m.Fehler = "lehnt ab (" + Kennung(p) + ")"; return m; }
            if (li == 3 || m.Stratum > 15) { m.Fehler = "hat selbst keine Zeit"; return m; }
            long t2, t3;
            if (!Stempel(p, 32, out t2) || !Stempel(p, 40, out t3) || t3 < t2) { m.Fehler = "falsche Antwort"; return m; }
            m.Abstand = ((t2 - t1) / 2.0 + (t3 - t4) / 2.0) / 1e7;
            m.Laufzeit = Math.Max(0, ((t4 - t1) - (t3 - t2)) / 1e7);
            if (m.Grund > 1 || m.Laufzeit > 1.5) { m.Fehler = "zu ungenau"; return m; }
            m.Gut = true;
            return m;
        }

        static string Kennung(byte[] p) { string s = ""; for (int i = 12; i < 16; i++) if (p[i] > 32 && p[i] < 127) s += (char)p[i]; return s; }
        static uint Zahl(byte[] p, int o) { return (uint)(p[o] << 24 | p[o + 1] << 16 | p[o + 2] << 8 | p[o + 3]); }
        static double Kurz(byte[] p, int o) { return Zahl(p, o) / 65536.0; }
        static bool Stempel(byte[] p, int o, out long ticks)
        {
            uint s = Zahl(p, o), b = Zahl(p, o + 4);
            long sek = s < 0x80000000u ? s + 0x100000000L : s;     // ab Februar 2036 fängt der Zähler von vorn an
            ticks = Basis1900 + sek * 10000000L + (long)(b * 1e7 / 4294967296.0);
            return s != 0 || b != 0;
        }
    }

    static class Auswahl
    {
        /// <summary>Sucht die größte Gruppe von Servern, die sich einig ist, und nimmt daraus den, der in der Liste am weitesten oben steht.
        /// erwartet: wie weit die Uhr nach unserer Rechnung daneben liegt, wenn der letzte Abgleich noch frisch ist (bricht ein Unentschieden).
        /// Liefert null und einen Grund, wenn keinem zu trauen ist.</summary>
        public static Messung Waehle(IList<Messung> alle, int eingestellt, double? erwartet, out string grund)
        {
            grund = "";
            var gut = new List<Messung>();
            foreach (var m in alle) { m.Einig = m.Genommen = false; if (m.Gut) gut.Add(m); }
            if (gut.Count == 0) { grund = "Kein Zeitserver antwortet"; return null; }

            List<Messung> gruppe = null;
            foreach (var kante in gut)                      // die beste Überdeckung beginnt immer an der linken Kante eines Bereichs
            {
                double x = kante.Abstand - Spanne(kante);
                var g = new List<Messung>();
                foreach (var m in gut) if (m.Abstand - Spanne(m) <= x + 1e-9 && x <= m.Abstand + Spanne(m)) g.Add(m);
                if (gruppe == null || g.Count > gruppe.Count) gruppe = g;
            }
            if (gruppe.Count * 2 <= gut.Count)
            {
                // keine Mehrheit: nur weiter, wenn einer genau das sagt, was wir ohnehin erwarten
                var passend = new List<Messung>();
                if (erwartet.HasValue) foreach (var m in gut) if (Math.Abs(m.Abstand - erwartet.Value) <= Spanne(m) + 0.05) passend.Add(m);
                if (passend.Count == 0) { grund = "Die Zeitserver sind sich nicht einig, die Uhr bleibt, wie sie ist"; return null; }
                gruppe = passend;
            }
            if (gut.Count == 1 && eingestellt > 1 && Math.Abs(gut[0].Abstand) > 3600)
            { grund = "Nur ein Server antwortet, und der liegt über eine Stunde daneben. Zur Sicherheit wird nichts gestellt"; return null; }

            double eng = double.MaxValue;
            foreach (var m in gruppe) { m.Einig = true; eng = Math.Min(eng, m.Unsicher); }
            foreach (var m in alle) if (m.Einig && m.Unsicher <= eng * 3 + 0.03) { m.Genommen = true; return m; }
            return null;
        }
        static double Spanne(Messung m) { return m.Unsicher + 0.005; }
    }
}
