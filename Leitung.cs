using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace DL9LAZeit
{
    /// <summary>Verbindung zwischen Dienst und Fenster (Named Pipe, nur auf diesem PC). Über sie kann man nur lesen, einen Abgleich anstoßen
    /// und den Dienst die gespeicherten Einstellungen neu lesen lassen. Ändern geht nur mit Administratorrechten über die Registry.</summary>
    class Leitung
    {
        const string Name = "DL9LA-Zeit";
        readonly Kern kern; volatile bool ende;
        public Leitung(Kern k) { kern = k; }
        public void Start() { for (int i = 0; i < 2; i++) new Thread(Bedienen) { IsBackground = true, Name = "Leitung" }.Start(); }
        public void Stopp() { ende = true; }

        static NamedPipeServerStream Neu()
        {
            var r = new PipeSecurity();
            r.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            r.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            r.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            r.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
            return new NamedPipeServerStream(Name, PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 65536, r);
        }

        void Bedienen()
        {
            while (!ende)
            {
                try
                {
                    using (var p = Neu())
                    {
                        var w = p.BeginWaitForConnection(null, null);
                        w.AsyncWaitHandle.WaitOne();
                        p.EndWaitForConnection(w);
                        var b = new byte[64];
                        var l = p.BeginRead(b, 0, b.Length, null, null);
                        if (!l.AsyncWaitHandle.WaitOne(2000, false)) continue;      // wer nichts sagt, blockiert uns nicht
                        string was = Encoding.UTF8.GetString(b, 0, p.EndRead(l)).Trim();
                        if (was == "jetzt") kern.Jetzt();
                        else if (was == "neu") kern.NeuLaden();
                        var a = Encoding.UTF8.GetBytes(kern.Lage() + "ende=1\n");
                        var s = p.BeginWrite(a, 0, a.Length, null, null);
                        if (!s.AsyncWaitHandle.WaitOne(3000, false)) continue;
                        p.EndWrite(s);
                        // warten, bis das Fenster alles gelesen und aufgelegt hat, sonst geht der Rest verloren
                        var z = p.BeginRead(b, 0, 1, null, null);
                        if (z.AsyncWaitHandle.WaitOne(3000, false)) p.EndRead(z);
                    }
                }
                catch (IOException) { Thread.Sleep(50); }
                catch (ObjectDisposedException) { }
                catch (Exception) { Thread.Sleep(1000); }
            }
        }

        /// <summary>Seite des Fensters. null, wenn der Dienst nicht antwortet.</summary>
        public static Lage Frage(string was, int warten)
        {
            try
            {
                using (var p = new NamedPipeClientStream(".", Name, PipeDirection.InOut))
                {
                    p.Connect(warten);
                    var b = Encoding.UTF8.GetBytes(was + "\n");
                    p.Write(b, 0, b.Length); p.Flush();
                    var l = new StreamReader(p, Encoding.UTF8);
                    var zeilen = new List<string>(); string z;
                    while ((z = l.ReadLine()) != null && z != "ende=1") zeilen.Add(z);
                    return z == null ? null : new Lage(zeilen);
                }
            }
            catch (TimeoutException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }
    }

    /// <summary>Was der Dienst gemeldet hat.</summary>
    class Lage
    {
        public class Punkt { public double Wann, Abstand; }
        public readonly List<Messung> Server = new List<Messung>();
        public readonly List<Punkt> Verlauf = new List<Punkt>();
        public readonly List<string> Protokoll = new List<string>();
        public string Version = "", Meldung = "", UhrFehler = "";
        public bool Abgeglichen, Misst;
        public double Abstand, Unsicher, Alter, Naechste, Drift, Gang;

        public Lage(IEnumerable<string> zeilen)
        {
            foreach (var z in zeilen)
            {
                int i = z.IndexOf('=');
                if (i < 0) continue;
                string w = z.Substring(i + 1);
                switch (z.Substring(0, i))
                {
                    case "version": Version = w; break;
                    case "abgeglichen": Abgeglichen = w == "1"; break;
                    case "misst": Misst = w == "1"; break;
                    case "abstand": Abstand = Z(w); break;
                    case "unsicher": Unsicher = Z(w); break;
                    case "alter": Alter = Z(w); break;
                    case "naechste": Naechste = Z(w); break;
                    case "drift": Drift = Z(w); break;
                    case "gang": Gang = Z(w); break;
                    case "meldung": Meldung = w; break;
                    case "uhrfehler": UhrFehler = w; break;
                    case "zeile": Protokoll.Add(w); break;
                    case "punkt": { var t = w.Split('\t'); if (t.Length == 2) Verlauf.Add(new Punkt { Wann = Z(t[0]), Abstand = Z(t[1]) }); break; }
                    case "server":
                        {
                            var t = w.Split('\t');
                            if (t.Length == 8) Server.Add(new Messung { Server = t[0], Gut = t[1] == "1", Einig = t[2] == "1", Genommen = t[3] == "1", Abstand = Z(t[4]), Laufzeit = Z(t[5]), Stratum = (int)Z(t[6]), Fehler = t[7] });
                            break;
                        }
                }
            }
        }
        static double Z(string s) { double d; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; }
    }
}
