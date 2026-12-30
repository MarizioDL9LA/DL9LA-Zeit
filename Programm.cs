using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DL9LAZeit
{
    static class Programm
    {
        public const string Version = "1.2";
        public static readonly string Hier = Assembly.GetExecutingAssembly().Location;
        public static readonly string Ordner = Path.GetDirectoryName(Hier);
        const string Zeigen = @"Local\DL9LA-Zeit-zeigen", Beenden = @"Local\DL9LA-Zeit-beenden", Einmal = @"Local\DL9LA-Zeit-Fenster";

        [STAThread]
        static int Main(string[] args)
        {
            string was = args.Length > 0 ? args[0] : "", mit = args.Length > 1 ? args[1] : "";
            switch (was)
            {
                case "--dienst": ServiceBase.Run(new Dienst()); return 0;
                case "--einrichten": return Einrichten();
                case "--entfernen": return Entfernen();
                case "--abschalten": return Anderer.Abschalten(mit) ? 0 : 1;
                case "--speichern": return Speichern(mit);
                case "--dienst-start": return Dienst.Schalte(Dienst.Kurz, true, 20) ? 0 : 1;
                case "--anhalten": return Dienst.Schalte(Dienst.Kurz, false, 20) ? 0 : 1;
                case "--beenden": Rufe(Beenden); Aufraeumen(); return 0;
                case "--ablage": break;
                default: Ansicht.Erstmals(); break;
            }
            bool neu;
            using (var m = new Mutex(true, Einmal, out neu))
            {
                if (!neu) { if (was != "--ablage") Rufe(Zeigen); return 0; }
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (o, e) => Fehler.Merke(e.Exception);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var zeigen = new EventWaitHandle(false, EventResetMode.AutoReset, Zeigen))
                using (var beenden = new EventWaitHandle(false, EventResetMode.AutoReset, Beenden))
                using (var f = new Fenster(was == "--ablage", zeigen, beenden)) Application.Run(f);
                GC.KeepAlive(m);
            }
            return 0;
        }
        static void Rufe(string was) { try { using (var e = EventWaitHandle.OpenExisting(was)) e.Set(); } catch (WaitHandleCannotBeOpenedException) { } catch (UnauthorizedAccessException) { } }

        /// <summary>Hängt ein Fenster noch (zum Beispiel an einer Fehlermeldung), wird es nach 3 Sekunden beendet. Der Dienst läuft in Sitzung 0 und bleibt unberührt.</summary>
        static void Aufraeumen()
        {
            int ich, sitzung; using (var p = Process.GetCurrentProcess()) { ich = p.Id; sitzung = p.SessionId; }
            foreach (var p in Process.GetProcessesByName("DL9LA-Zeit"))
                using (p)
                    try { if (p.Id != ich && p.SessionId == sitzung && sitzung != 0 && !p.WaitForExit(3000)) { p.Kill(); p.WaitForExit(3000); } }
                    catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
        }

        // -- mit Administratorrechten, vom Installer oder nach der Windows-Nachfrage
        static int Einrichten()
        {
            string pfad = "\"" + Hier + "\" --dienst";
            if (!(Dienst.Gibt(Dienst.Kurz) ? Dienst.Aendern(Dienst.Kurz, 2, pfad) : Dienst.Anlegen(pfad))) return 2;
            Dienst.Beschreiben("Hält die Uhr des PCs über Zeitserver genau, für FT8 und andere digitale Betriebsarten. made by DL9LA");
            return Dienst.Schalte(Dienst.Kurz, true, 25) ? 0 : 3;
        }
        static int Entfernen()
        {
            Dienst.Schalte(Dienst.Kurz, false, 20);
            Dienst.Loeschen();
            Anderer.Zurueck();
            try { Registry.LocalMachine.DeleteSubKeyTree(Einstellungen.Ort); } catch (ArgumentException) { }
            return 0;
        }
        static int Speichern(string mit)
        {
            Einstellungen e;
            try { e = Einstellungen.Lesen(Encoding.UTF8.GetString(Convert.FromBase64String(mit))); } catch (FormatException) { return 1; }
            if (e == null) return 1;
            try { e.Speichern(); } catch (UnauthorizedAccessException) { return 2; }
            Leitung.Frage("neu", 2000);
            return 0;
        }

        /// <summary>Startet dieses Programm noch einmal mit Administratorrechten. false, wenn der Benutzer ablehnt oder es schiefgeht.</summary>
        public static bool AlsAdmin(string argumente)
        {
            try
            {
                var i = new ProcessStartInfo(Hier, argumente) { UseShellExecute = true, Verb = "runas" };
                using (var p = Process.Start(i)) { p.WaitForExit(60000); return p.HasExited && p.ExitCode == 0; }
            }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }
        public static bool SpeichernAlsAdmin(Einstellungen e) { return AlsAdmin("--speichern " + Convert.ToBase64String(Encoding.UTF8.GetBytes(e.Schreiben()))); }
    }
}
