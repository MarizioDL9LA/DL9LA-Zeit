# Prüft den fertigen Installer auf echtem Windows (GitHub Actions): installieren, nachführen, Fenster, deinstallieren.
param([string]$Setup, [string]$Aus)
$ErrorActionPreference = 'Stop'
$ordner = "$env:ProgramFiles\DL9LA Zeit"; $fehler = 0
function Pruefe($ok, $was) { if ($ok) { "ok      $was" } else { "FEHLER  $was"; $script:fehler++ } }
function Startart($n) { (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Services\$n" -ErrorAction SilentlyContinue).Start }
New-Item -ItemType Directory -Force $Aus | Out-Null
"Windows: $((Get-CimInstance Win32_OperatingSystem).Caption)"

# Die Zeitserver der Vorgabe zeigen auf Testserver, die 80 ms vorgehen
Stop-Service w32time -Force -ErrorAction SilentlyContinue
$vorher = Startart W32Time
Add-Content "$env:windir\System32\drivers\etc\hosts" ''
$n = 1; foreach ($s in 'zeit.dl9la.de','ptbtime1.ptb.de','ptbtime2.ptb.de','ptbtime3.ptb.de','time.cloudflare.com') { Add-Content "$env:windir\System32\drivers\etc\hosts" "127.0.1.$n $s"; $n++ }
$srv = Start-Process python -ArgumentList "$PSScriptRoot\ntpfake.py",'1:0.0800:2:0:0.012','2:0.0803:1:0:0.018','3:0.0798:1:0:0.018','4:0.0801:1:0:0.019','5:0.0804:3:0:0.010' -PassThru -WindowStyle Hidden
Start-Sleep 2

$p = Start-Process $Setup '/S' -Wait -PassThru
Pruefe ($p.ExitCode -eq 0) "Installer endet ohne Fehler ($($p.ExitCode))"
Pruefe ((Get-Service DL9LA-Zeit).Status -eq 'Running') 'Dienst läuft'
Pruefe ((Startart DL9LA-Zeit) -eq 2) 'Dienst startet mit dem PC'
$q = (Get-CimInstance Win32_Service -Filter "Name='DL9LA-Zeit'").PathName; Pruefe ($q -eq "`"$ordner\DL9LA-Zeit.exe`" --dienst") "Pfad des Dienstes in Anführungszeichen: $q"
$a = Start-Process "$ordner\DL9LA-Zeit.exe" '--abschalten windows' -Wait -PassThru
Pruefe ($a.ExitCode -eq 0 -and (Startart W32Time) -eq 4) 'Windows-Zeitdienst abgeschaltet'
Start-Process "$ordner\DL9LA-Zeit.exe"
# nach dem Start fragt der Dienst nach 5 Minuten noch einmal, bis dahin muss die Uhr nachgeführt sein
Start-Sleep 320
Get-Content "$ordner\protokoll.txt" -Encoding UTF8 | Tee-Object "$Aus\protokoll.txt"
$ms = @(Select-String -Path "$ordner\protokoll.txt" -Encoding UTF8 -Pattern 'ging ([\d,]+) ms' | ForEach-Object { [double]($_.Matches[0].Groups[1].Value -replace ',','.') })
Pruefe ($ms.Count -ge 2) "mindestens zwei Abgleiche ($($ms.Count))"
Pruefe ($ms.Count -ge 2 -and $ms[0] -gt 60 -and $ms[-1] -lt 20) "Uhr sanft nachgeführt: erst $($ms[0]) ms daneben, dann $($ms[-1]) ms"
Pruefe (-not (Select-String -Path "$ordner\protokoll.txt" -Encoding UTF8 -Pattern 'abgelehnt|gestellt' -Quiet)) 'ohne Sprung und ohne Ablehnung'

Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type 'using System; using System.Runtime.InteropServices; public static class F { [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f); [DllImport("user32")] public static extern bool GetClientRect(IntPtr h, out R r); public struct R { public int L, T, Re, U; } }'
$f = Get-Process DL9LA-Zeit | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
Pruefe ($null -ne $f) 'Fenster ist nach über 5 Minuten noch da'
if ($f) {
  $r = New-Object F+R; [F]::GetClientRect($f.MainWindowHandle, [ref]$r) | Out-Null
  $b = New-Object Drawing.Bitmap $r.Re, $r.U; $g = [Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc()
  [F]::PrintWindow($f.MainWindowHandle, $dc, 3) | Out-Null; $g.ReleaseHdc($dc); $b.Save("$Aus\fenster.png")
}
Pruefe (-not (Test-Path "$env:LOCALAPPDATA\DL9LA-Zeit\fehler.txt")) 'keine Zeichenfehler'
if (Test-Path "$env:LOCALAPPDATA\DL9LA-Zeit\fehler.txt") { Get-Content "$env:LOCALAPPDATA\DL9LA-Zeit\fehler.txt" }
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
Pruefe ($null -ne (Get-ItemProperty $run).'DL9LA-Zeit') 'Symbol startet beim Anmelden'

# noch einmal drüber, wie bei einer neuen Version, mit offenem Fenster
$p = Start-Process $Setup '/S' -Wait -PassThru
Pruefe ($p.ExitCode -eq 0 -and (Get-Service DL9LA-Zeit).Status -eq 'Running') 'Drüberinstallieren'

# der Deinstaller kopiert sich selbst und läuft dann weiter, darum auf das Ergebnis warten
Start-Process "$ordner\Deinstallieren.exe" '/S' -Wait
for ($i = 0; $i -lt 60 -and (Test-Path $ordner); $i++) { Start-Sleep 1 }
Pruefe (-not (Test-Path $ordner)) 'Ordner weg'
Pruefe ($null -eq (Get-Service DL9LA-Zeit -ErrorAction SilentlyContinue)) 'Dienst weg'
Pruefe (-not (Test-Path 'HKLM:\SOFTWARE\DL9LA-Zeit')) 'Einstellungen weg'
Pruefe ($null -eq (Get-ItemProperty $run -ErrorAction SilentlyContinue).'DL9LA-Zeit') 'Autostart weg'
Pruefe ((Startart W32Time) -eq $vorher) "Windows-Zeitdienst wieder wie vorher ($vorher)"
Stop-Process $srv -ErrorAction SilentlyContinue
if ($fehler) { "$fehler FEHLER"; exit 1 } else { 'ALLES GUT' }
