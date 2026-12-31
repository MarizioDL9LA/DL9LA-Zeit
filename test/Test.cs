using System; using System.Collections.Generic; using System.Diagnostics;
using DL9LAZeit;
namespace DL9LAZeit { static class Programm { public static string Hier = ""; } }     // Ersatz, sonst hinge das ganze Fenster mit dran
class U : IUhr { public Anker Anker() { long alt = DateTime.UtcNow.Ticks; while (DateTime.UtcNow.Ticks == alt) { } return new Anker { Utc = DateTime.UtcNow.Ticks, Stopp = Stopwatch.GetTimestamp() }; } public double Gang(double p) { return p; } public void Stellen(double s) { } public void Freigeben() { } }
static class T
{
    static int fehler;
    static void Ist(bool ok, string was) { Console.WriteLine((ok ? "ok     " : "FEHLER ") + was); if (!ok) fehler++; }
    static Messung M(string n, double ab, double lz = 0.02, bool gut = true) { return new Messung { Server = n, Abstand = ab, Laufzeit = lz, Gut = gut, Grund = 0.001 }; }
    static string W(double? erw, params Messung[] m) { string g; var x = Auswahl.Waehle(m, m.Length, erw, out g); return x == null ? "-" : x.Server; }

    /// Rechnet Tage in Sekunden durch: eine Uhr, die driftet und gestellt werden kann.
    static void Lauf(string name, double start, double drift, bool grob, double rauschen, bool reagiert, double stunden, double grenzeEnde, int maxSpruenge, double rueck = 0)
    {
        var r = new Regler(); var z = new Random(1); double fehlt = start, gang = 0, max = 0, schlimm = 0; int spruenge = 0; double t = 0, naechste = 0; bool erste = true; double einschwing = 0;
        while (t < stunden * 3600)
        {
            fehlt += (drift - (reagiert ? gang : 0) * 1e-6);
            double ppm = r.Takt(1, false); int e = (int)Math.Round(ppm * 0.15625); if (grob) e = (int)Math.Round(e / 16.0) * 16;
            gang = e / 0.15625; r.Gesetzt(gang); max = Math.Max(max, Math.Abs(gang));
            if (t >= naechste)
            {
                if (r.Neu(fehlt + (z.NextDouble() - 0.5) * 2 * rauschen)) { spruenge++; fehlt = 0; r.Gestellt(); }
                naechste = t + (erste ? 300 : 900); erste = false;
            }
            if (Math.Abs(fehlt) > 0.01) einschwing = t;
            if (t > 6 * 3600) schlimm = Math.Max(schlimm, Math.Abs(fehlt));
            t++;
        }
        Ist(schlimm <= grenzeEnde && spruenge <= maxSpruenge && max <= 5010, string.Format("{0}: nach 6 h höchstens {1:0.0} ms, unter 10 ms nach {2:0} s, Sprünge {3}, schnellster Gang {4:0} ppm, gelernt {5:0.0} ppm, stur {6}", name, schlimm * 1000, einschwing, spruenge, max, r.Drift * 1e6, r.Stur));
    }
    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Lauf("33 ms daneben, normal", 0.033, 20e-6, false, 0.001, true, 24, 0.004, 0);
        Lauf("33 ms daneben, Windows 7", 0.033, 20e-6, true, 0.001, true, 24, 0.004, 0);
        Lauf("Uhr geht vor, Drift -80 ppm", -0.15, -80e-6, false, 0.002, true, 24, 0.008, 0);
        Lauf("Drift -80 ppm, Windows 7", -0.15, -80e-6, true, 0.002, true, 24, 0.008, 0);
        Lauf("10 Minuten daneben", 600, 10e-6, false, 0.001, true, 24, 0.004, 1);
        Lauf("Jahre daneben", 1e8, 10e-6, false, 0.001, true, 24, 0.004, 1);
        Lauf("schlechtes Internet, 15 ms Streuung", 0.02, 15e-6, false, 0.015, true, 24, 0.045, 0);
        Lauf("Nachführen wirkt nicht: dann stellen", 0.15, 60e-6, false, 0.001, false, 24, 0.25, 100);     // dann reicht: bleibt für FT8 brauchbar
        Ist(W(null, M("a", 0.01), M("b", 0.012), M("c", 0.009)) == "a", "alle einig: der oberste");
        Ist(W(null, M("a", 5), M("b", 0.012), M("c", 0.009)) == "b", "der oberste spinnt: der nächste");
        Ist(W(null, M("a", 5), M("b", 0.012)) == "-", "zwei uneins: nichts tun");
        Ist(W(0.01, M("a", 5), M("b", 0.012)) == "b", "zwei uneins, einer passt zur bisherigen Zeit: der");
        Ist(W(null, M("a", 5), M("b", 0.012), M("c", 9)) == "-", "drei uneins: nichts tun");
        Ist(W(null, M("a", 5), M("b", 5.001), M("c", 0), M("d", 0.001)) == "-", "zwei gegen zwei: nichts tun");
        Ist(W(null, M("a", 0, 0.02, false), M("b", 0.012)) == "b", "nur einer antwortet");
        Ist(W(null, M("a", 0, 0.02, false), M("b", 7200)) == "-", "nur einer antwortet und liegt 2 h daneben: nichts tun");
        Ist(W(null, M("a", 7200)) == "a", "nur einer eingetragen: dem folgen");
        Ist(W(null, M("a", 0.2, 0.9), M("b", 0.012), M("c", 0.01)) == "b", "der oberste ist viel zu langsam: der nächste");
        Ist(W(null, M("a", 1e8), M("b", 1e8), M("c", 1e8 + 0.001)) == "a", "leere BIOS-Batterie, alle einig: stellen");
        string n; int p;
        Ist(Ntp.Zerlege("zeit.dl9la.de:1234", out n, out p) && p == 1234 && n == "zeit.dl9la.de", "Name mit Port");
        Ist(Ntp.Zerlege("[2001:db8::1]:99", out n, out p) && p == 99 && n == "2001:db8::1" && Ntp.Zerlege("2001:db8::1", out n, out p) && p == 123, "IPv6");
        Ist(!Ntp.Zerlege("a b", out n, out p) && !Ntp.Zerlege("a;b", out n, out p) && !Ntp.Zerlege("a:0", out n, out p) && !Ntp.Zerlege("", out n, out p), "Unsinn wird abgelehnt");
        var ein = Einstellungen.Lesen(new Einstellungen().Schreiben()); Ist(ein != null && ein.Server.Count == 5 && ein.Server[0] == "zeit.dl9la.de" && ein.Minuten == 15 && ein.SprungAb == 1, "Einstellungen hin und zurück");
        Ist(Einstellungen.Lesen("minuten=1;server=a") == null && Einstellungen.Lesen("minuten=15;server=") == null, "falsche Einstellungen abgelehnt");
        // Zeitstempel über den Überlauf 2036
        var b = new byte[48]; b[0] = 0x24; b[1] = 1; b[35] = 10; b[43] = 10; var m0 = new Messung(); var t = new DateTime(2036, 2, 7, 6, 28, 26, DateTimeKind.Utc).Ticks;
        Ntp.Lesen(m0, b, t, t); Ist(m0.Gut && Math.Abs(m0.Abstand) < 1e-6, "Überlauf im Februar 2036 (" + m0.Abstand + ")");
        // echte Pakete gegen die Testserver
        Func<int, Messung> F = port => Ntp.Frage("127.0.0.1:" + port, new U(), 2, 50);
        var q = F(9021); Ist(q.Gut && Math.Abs(q.Abstand - 0.25) < 0.003, "Paket: 250 ms erkannt (" + q.Abstand + ", Laufzeit " + q.Laufzeit + ")");
        q = F(9022); Ist(!q.Gut, "Server lehnt ab: " + q.Fehler);
        q = F(9023); Ist(!q.Gut, "Server ohne Zeit: " + q.Fehler);
        q = F(9024); Ist(!q.Gut, "gefälschte Antwort verworfen: " + q.Fehler);
        q = F(9999); Ist(!q.Gut, "nichts da: " + q.Fehler);
        q = Ntp.Frage("gibtesnicht.invalid", new U(), 1, 1); Ist(!q.Gut, "Name fehlt: " + q.Fehler);
        Console.WriteLine(fehler == 0 ? "ALLES GUT" : fehler + " FEHLER"); return fehler;
    }
}
