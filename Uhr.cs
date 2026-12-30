using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace DL9LAZeit
{
    /// <summary>Ein Moment, an dem PC-Uhr und Stoppuhr zusammen abgelesen wurden. Von da an zählt die Stoppuhr weiter, die ist viel feiner.</summary>
    struct Anker
    {
        public long Utc, Stopp;
        /// <summary>Nur auf etwa 16 ms genau, kostet dafür keine Rechenzeit.</summary>
        public static Anker Grob() { return new Anker { Utc = DateTime.UtcNow.Ticks, Stopp = Stopwatch.GetTimestamp() }; }
        public long Jetzt() { return Utc + (long)((Stopwatch.GetTimestamp() - Stopp) * 1e7 / Stopwatch.Frequency); }
    }

    interface IUhr
    {
        Anker Anker();
        /// <summary>Lässt die Uhr um so viele Millionstel schneller (oder langsamer) laufen und sagt, wie viel es wirklich geworden ist.</summary>
        double Gang(double ppm);
        void Stellen(double sekunden);
        void Freigeben();
    }

    class WindowsUhr : IUhr
    {
        static readonly object schloss = new object();
        readonly uint schritt = 156250;
        readonly bool grob = Environment.OSVersion.Version < new Version(6, 2);   // Windows 7 verliert Schritte unter 16 Einheiten
        uint zuletzt; bool gesetzt;

        public WindowsUhr(bool darfStellen)
        {
            uint a, inc; bool aus;
            if (GetSystemTimeAdjustment(out a, out inc, out aus) && inc > 1000) schritt = inc;
            if (darfStellen) Recht();
        }

        /// <summary>Die Uhr von Windows 7 springt nur alle 1 bis 16 ms weiter. Darum genau auf so einen Sprung warten.</summary>
        public Anker Anker()
        {
            lock (schloss)
            {
                var a = new Anker(); long eng = long.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    long start = Stopwatch.GetTimestamp(), alt = DateTime.UtcNow.Ticks, vor, nach, neu;
                    do { vor = Stopwatch.GetTimestamp(); neu = DateTime.UtcNow.Ticks; nach = Stopwatch.GetTimestamp(); }
                    while (neu == alt && nach - start < Stopwatch.Frequency / 20);
                    if (nach - vor < eng) { eng = nach - vor; a.Utc = neu; a.Stopp = vor + (nach - vor) / 2; }
                    if (eng < Stopwatch.Frequency / 10000) break;
                }
                return a;
            }
        }

        public double Gang(double ppm)
        {
            int e = (int)Math.Round(ppm * schritt / 1e6);
            if (grob) e = (int)Math.Round(e / 16.0) * 16;
            uint neu = (uint)(schritt + e);
            if (!gesetzt || neu != zuletzt)
            {
                if (!SetSystemTimeAdjustment(neu, false)) throw new Win32Exception(Marshal.GetLastWin32Error());
                zuletzt = neu; gesetzt = true;
            }
            return e * 1e6 / schritt;
        }

        public void Stellen(double sekunden)
        {
            var t = new DateTime(Anker().Jetzt() + (long)(sekunden * 1e7) + 5000, DateTimeKind.Utc);     // auf ganze Millisekunden gerundet
            var s = new SYSTEMTIME { Jahr = (ushort)t.Year, Monat = (ushort)t.Month, Tag = (ushort)t.Day, Stunde = (ushort)t.Hour, Minute = (ushort)t.Minute, Sekunde = (ushort)t.Second, Milli = (ushort)t.Millisecond };
            if (!SetSystemTime(ref s)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        /// <summary>Gibt Windows die Uhr zurück, wenn der Dienst endet.</summary>
        public void Freigeben() { if (gesetzt) SetSystemTimeAdjustment(0, true); gesetzt = false; }

        static void Recht()
        {
            IntPtr token;
            if (!OpenProcessToken(GetCurrentProcess(), 0x28, out token)) throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var p = new TOKEN_PRIVILEGES { Anzahl = 1, Attribute = 2 };
                if (!LookupPrivilegeValue(null, "SeSystemtimePrivilege", out p.Luid)) throw new Win32Exception(Marshal.GetLastWin32Error());
                bool ok = AdjustTokenPrivileges(token, false, ref p, 0, IntPtr.Zero, IntPtr.Zero);
                int f = Marshal.GetLastWin32Error();
                if (!ok || f != 0) throw new Win32Exception(f);
            }
            finally { CloseHandle(token); }
        }

        [StructLayout(LayoutKind.Sequential)] struct SYSTEMTIME { public ushort Jahr, Monat, Wochentag, Tag, Stunde, Minute, Sekunde, Milli; }
        [StructLayout(LayoutKind.Sequential)] struct LUID { public uint Tief; public int Hoch; }
        [StructLayout(LayoutKind.Sequential)] struct TOKEN_PRIVILEGES { public uint Anzahl; public LUID Luid; public uint Attribute; }
        [DllImport("kernel32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool SetSystemTime(ref SYSTEMTIME t);
        [DllImport("kernel32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool SetSystemTimeAdjustment(uint wert, [MarshalAs(UnmanagedType.Bool)] bool aus);
        [DllImport("kernel32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool GetSystemTimeAdjustment(out uint wert, out uint schritt, [MarshalAs(UnmanagedType.Bool)] out bool aus);
        [DllImport("kernel32")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool OpenProcessToken(IntPtr p, uint rechte, out IntPtr token);
        [DllImport("advapi32", SetLastError = true, CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool LookupPrivilegeValue(string rechner, string name, out LUID l);
        [DllImport("advapi32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool AdjustTokenPrivileges(IntPtr t, [MarshalAs(UnmanagedType.Bool)] bool alleAus, ref TOKEN_PRIVILEGES p, uint l, IntPtr vorher, IntPtr laenge);
    }

    /// <summary>Entscheidet, wie schnell die Uhr laufen muss. Kennt weder Netz noch Windows, damit man es durchrechnen und testen kann.</summary>
    class Regler
    {
        public double Rest;                 // so viel fehlt der Uhr gerade (Sekunden, positiv: sie geht nach)
        public double Drift;                // so viel verliert die Uhr von allein je Sekunde
        public bool Laeuft;                 // schon mindestens einmal abgeglichen
        public double SprungAb = 1;
        double gang, seit = -1, gefuehrt; int stur;
        public bool Stur { get { return stur >= 2; } }      // die Uhr reagiert nicht auf Nachführen
        public double Gang { get { return gang; } }

        /// <summary>Jede Sekunde. dt = vergangene Zeit. Liefert den gewünschten Gang in Millionstel.</summary>
        public double Takt(double dt, bool pause)
        {
            Rest += (Drift - gang * 1e-6) * dt; gefuehrt += gang * 1e-6 * dt;
            if (seit >= 0) seit += dt;
            if (pause || !Laeuft) return 0;
            double grenze = Math.Max(500e-6, Math.Min(5000e-6, Math.Abs(Rest) / 60));
            return Math.Max(-grenze, Math.Min(grenze, Rest / 10)) * 1e6;
        }
        public void Gesetzt(double ppm) { gang = ppm; }

        /// <summary>Neuer Messwert. true = die Uhr muss gestellt werden, sanft geht es nicht mehr.</summary>
        public bool Neu(double abstand)
        {
            bool erste = !Laeuft;
            double daneben = abstand - Rest;
            if (!erste)
            {
                // Hat die letzte Korrektur überhaupt gewirkt?
                // Wenn nicht, liegen wir jetzt um genau das daneben, was wir nachgeführt zu haben glauben
                if (Math.Abs(gefuehrt) >= 0.02 && seit > 30)
                {
                    stur = Math.Abs(daneben - gefuehrt) < 0.4 * Math.Abs(gefuehrt) ? stur + 1 : 0;
                    if (stur == 2) Drift = 0;               // dann war auch der gelernte Gang falsch
                }
                // Gangfehler lernen, aber nur aus längeren Abständen und nicht aus Ausreißern
                if (seit >= 240 && stur == 0 && Math.Abs(daneben / seit) < 500e-6) Drift = Math.Max(-300e-6, Math.Min(300e-6, Drift + 0.4 * daneben / seit));
            }
            Rest = abstand; gefuehrt = 0; seit = 0; Laeuft = true;
            return Math.Abs(abstand) > (erste ? Math.Min(0.2, SprungAb) : Stur ? 0.02 : SprungAb);
        }
        /// <summary>Danach wird Nachführen wieder probiert, vielleicht war das andere Programm nur kurz da.</summary>
        public void Gestellt() { if (Stur) stur = 1; Rest = 0; gefuehrt = 0; seit = 0; }
        /// <summary>Jemand anders hat die Uhr verstellt.</summary>
        public void Verstellt(double um) { Rest -= um; gefuehrt = 0; seit = -1; }
    }
}
