using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading;
using Microsoft.Win32;

namespace DL9LAZeit
{
    class Dienst : ServiceBase
    {
        public const string Kurz = "DL9LA-Zeit";
        Kern kern; Leitung leitung;
        public Dienst() { ServiceName = Kurz; CanHandlePowerEvent = true; CanShutdown = true; CanStop = true; AutoLog = false; }
        protected override void OnStart(string[] args)
        {
            kern = new Kern(new WindowsUhr(true), Path.Combine(Programm.Ordner, "protokoll.txt"));
            kern.Start();
            leitung = new Leitung(kern); leitung.Start();
        }
        protected override void OnStop() { leitung.Stopp(); kern.Stopp(); }
        protected override void OnShutdown() { OnStop(); }
        protected override bool OnPowerEvent(PowerBroadcastStatus s)
        {
            if (s == PowerBroadcastStatus.ResumeAutomatic || s == PowerBroadcastStatus.ResumeCritical) kern.Aufgewacht();
            return true;
        }

        /// <summary>true, wenn der Dienst danach im gewünschten Zustand ist (oder es ihn nicht gibt und er aus sein soll)</summary>
        public static bool Schalte(string name, bool an, int sekunden)
        {
            try
            {
                using (var s = new ServiceController(name))
                {
                    var ziel = an ? ServiceControllerStatus.Running : ServiceControllerStatus.Stopped;
                    if (s.Status != ziel) { if (an) s.Start(); else if (s.Status != ServiceControllerStatus.StopPending) s.Stop(); }
                    s.WaitForStatus(ziel, TimeSpan.FromSeconds(sekunden));
                    return true;
                }
            }
            catch (InvalidOperationException) { return !an && !Gibt(name); }
            catch (System.ServiceProcess.TimeoutException) { return false; }
        }
        public static bool Gibt(string name) { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name)) return k != null; }
        public static bool Laeuft(string name)
        {
            try { using (var s = new ServiceController(name)) return s.Status == ServiceControllerStatus.Running || s.Status == ServiceControllerStatus.StartPending; }
            catch (InvalidOperationException) { return false; }
        }
        /// <summary>start: 2 automatisch, 3 bei Bedarf, 4 aus. pfad null = unverändert</summary>
        public static bool Aendern(string name, uint start, string pfad)
        {
            IntPtr m = OpenSCManager(null, null, 1), d = IntPtr.Zero;
            if (m == IntPtr.Zero) return false;
            try
            {
                d = OpenService(m, name, 2);
                return d != IntPtr.Zero && ChangeServiceConfig(d, 0xffffffff, start, 0xffffffff, pfad, null, IntPtr.Zero, null, null, null, null);
            }
            finally { if (d != IntPtr.Zero) CloseServiceHandle(d); CloseServiceHandle(m); }
        }
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManager(string rechner, string datenbank, uint rechte);
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenService(IntPtr m, string name, uint rechte);
        [DllImport("advapi32")] static extern bool CloseServiceHandle(IntPtr h);
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool ChangeServiceConfig(IntPtr d, uint art, uint start, uint fehler, string pfad, string gruppe, IntPtr nummer, string braucht, string konto, string kennwort, string anzeige);

        public static bool Anlegen(string pfad)
        {
            IntPtr m = OpenSCManager(null, null, 3), d = IntPtr.Zero;
            if (m == IntPtr.Zero) return false;
            try
            {
                d = CreateService(m, Kurz, "DL9LA Zeit", 0xF01FF, 0x10, 2, 1, pfad, null, IntPtr.Zero, "Tcpip\0\0", null, null);
                return d != IntPtr.Zero;
            }
            finally { if (d != IntPtr.Zero) CloseServiceHandle(d); CloseServiceHandle(m); }
        }
        /// <summary>Text in der Diensteliste, und nach einem Absturz startet Windows den Dienst neu.</summary>
        public static void Beschreiben(string text)
        {
            IntPtr m = OpenSCManager(null, null, 1), d = IntPtr.Zero, liste = IntPtr.Zero;
            if (m == IntPtr.Zero) return;
            try
            {
                d = OpenService(m, Kurz, 0x12);
                if (d == IntPtr.Zero) return;
                var b = new BESCHREIBUNG { Text = text };
                ChangeServiceConfig2(d, 1, ref b);
                liste = Marshal.AllocHGlobal(24);
                int[] w = { 1, 5000, 1, 30000, 1, 300000 };         // 1 = neu starten, danach die Wartezeit in ms
                Marshal.Copy(w, 0, liste, 6);
                var f = new NEUSTART { Zurueck = 86400, Anzahl = 3, Liste = liste };
                ChangeServiceConfig2(d, 2, ref f);
            }
            finally { if (liste != IntPtr.Zero) Marshal.FreeHGlobal(liste); if (d != IntPtr.Zero) CloseServiceHandle(d); CloseServiceHandle(m); }
        }
        public static bool Loeschen()
        {
            IntPtr m = OpenSCManager(null, null, 1), d = IntPtr.Zero;
            if (m == IntPtr.Zero) return false;
            try { d = OpenService(m, Kurz, 0x10000); return d != IntPtr.Zero && DeleteService(d); }
            finally { if (d != IntPtr.Zero) CloseServiceHandle(d); CloseServiceHandle(m); }
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct BESCHREIBUNG { [MarshalAs(UnmanagedType.LPWStr)] public string Text; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct NEUSTART { public uint Zurueck; public IntPtr Meldung, Befehl; public uint Anzahl; public IntPtr Liste; }
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateService(IntPtr m, string name, string anzeige, uint rechte, uint art, uint start, uint fehler, string pfad, string gruppe, IntPtr nummer, string braucht, string konto, string kennwort);
        [DllImport("advapi32", CharSet = CharSet.Unicode, EntryPoint = "ChangeServiceConfig2W", SetLastError = true)] static extern bool ChangeServiceConfig2(IntPtr d, uint was, ref BESCHREIBUNG b);
        [DllImport("advapi32", CharSet = CharSet.Unicode, EntryPoint = "ChangeServiceConfig2W", SetLastError = true)] static extern bool ChangeServiceConfig2(IntPtr d, uint was, ref NEUSTART b);
        [DllImport("advapi32", SetLastError = true)] static extern bool DeleteService(IntPtr d);
    }

    /// <summary>Andere Programme, die auch an der Uhr drehen. Zwei gleichzeitig geht nicht gut.</summary>
    class Anderer
    {
        public string Kennung, Name, Dienst; public bool Firma;
        public bool Schaltbar { get { return Dienst != null && !Firma; } }

        const string NetTime = "NetTimeSvc", Run = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", Run32 = @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Run";

        static int Startart(string d) { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + d)) { object o = k == null ? null : k.GetValue("Start"); return o is int ? (int)o : -1; } }
        static bool Aktiv(string d) { int s = Startart(d); return s >= 0 && (s != 4 || Laeuft(d)); }
        static bool Laeuft(string d) { return DL9LAZeit.Dienst.Laeuft(d); }
        static bool Programm_(string p) { var l = Process.GetProcessesByName(p); foreach (var x in l) x.Dispose(); return l.Length > 0; }

        public static List<Anderer> Finden()
        {
            var l = new List<Anderer>();
            if (Aktiv(NetTime) || Programm_("NetTime")) l.Add(new Anderer { Kennung = "nettime", Name = "NetTime", Dienst = NetTime });
            if (Aktiv("W32Time"))
            {
                string art;
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\W32Time\Parameters")) art = k == null ? null : k.GetValue("Type") as string;
                bool firma = art == "NT5DS";
                if (art != "NoSync") l.Add(new Anderer { Kennung = "windows", Name = "Windows-Zeitdienst", Dienst = "W32Time", Firma = firma && Domaene() });
            }
            if (Aktiv("NTP")) l.Add(new Anderer { Kennung = "ntp", Name = "Meinberg NTP", Dienst = "NTP" });
            foreach (var p in new[] { new[] { "D4", "Dimension 4" }, new[] { "BktTimeSync", "BktTimeSync" } })
                if (Programm_(p[0])) l.Add(new Anderer { Kennung = p[0].ToLowerInvariant(), Name = p[1] });
            return l;
        }
        static bool Domaene()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters"))
                return k != null && !string.IsNullOrEmpty(k.GetValue("Domain") as string) && !string.IsNullOrEmpty(k.GetValue("NV Domain") as string);
        }

        /// <summary>Schaltet ab, löscht nichts, und merkt sich den alten Zustand für die Deinstallation.</summary>
        public static bool Abschalten(string kennung)
        {
            var a = Finden().Find(x => x.Kennung == kennung);
            if (a == null) return true;
            if (!a.Schaltbar) return false;
            using (var m = Registry.LocalMachine.CreateSubKey(Einstellungen.Ort + @"\Vorher"))
            {
                int s = Startart(a.Dienst);
                if (s >= 0)
                {
                    if (m.GetValue(a.Dienst) == null) m.SetValue(a.Dienst, s + (Laeuft(a.Dienst) ? " an" : " aus"));
                    DL9LAZeit.Dienst.Schalte(a.Dienst, false, 20);
                    DL9LAZeit.Dienst.Aendern(a.Dienst, 4, null);
                }
                if (kennung == "nettime")
                {
                    foreach (var o in new[] { Run, Run32 })
                        using (var k = Registry.LocalMachine.OpenSubKey(o, true))
                        {
                            string w = k == null ? null : k.GetValue("NetTime") as string;
                            if (w == null) continue;
                            m.SetValue(o == Run ? "NetTimeRun" : "NetTimeRun32", w); k.DeleteValue("NetTime", false);
                        }
                    // ohne seinen Dienst würde das NetTime-Symbol die Uhr selbst stellen
                    foreach (var p in Process.GetProcessesByName("NetTime")) using (p) try { p.Kill(); p.WaitForExit(5000); } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
                }
            }
            return !Finden().Exists(x => x.Kennung == kennung);
        }

        /// <summary>Beim Deinstallieren: alles wieder so wie vorher.</summary>
        public static void Zurueck()
        {
            using (var m = Registry.LocalMachine.OpenSubKey(Einstellungen.Ort + @"\Vorher"))
            {
                if (m == null) return;
                foreach (var n in m.GetValueNames())
                {
                    string w = m.GetValue(n) as string;
                    if (w == null) continue;
                    if (n == "NetTimeRun" || n == "NetTimeRun32") { using (var k = Registry.LocalMachine.OpenSubKey(n == "NetTimeRun" ? Run : Run32, true)) if (k != null) k.SetValue("NetTime", w); continue; }
                    if (Startart(n) < 0) continue;
                    int s; if (!int.TryParse(w.Split(' ')[0], out s)) continue;
                    if (s < 2 || s > 4) continue;
                    DL9LAZeit.Dienst.Aendern(n, (uint)s, null);
                    if (w.EndsWith(" an") && s != 4) DL9LAZeit.Dienst.Schalte(n, true, 15);
                }
            }
        }
    }
}
