# Apercu de l'ecran de fin TowerStats sans jouer de partie.
#
# Compile, deploie (release_deploy.bat) DANS LE DOSSIER DU JEU, relance le jeu, ouvre
# l'apercu avec F9 depuis le menu principal et enregistre une capture de la fenetre.
# Dans l'apercu : gauche/droite changent de page, haut/bas font defiler, F10 bascule
# l'exemple entre 2 et 8 joueurs.
#
#   powershell -ExecutionPolicy Bypass -File script\preview_towerstats.ps1
#   powershell -ExecutionPolicy Bypass -File script\preview_towerstats.ps1 -NoBuild
#
# Prerequis, dans Options > Mods > WinCounters : "TowerStats end screen" et
# "TowerStats: F9 preview uses sample data" actifs. Rien n'est envoye ni ecrit.

param(
  [switch]$NoBuild,
  [int]$WaitGameSeconds = 35,
  [string]$Out = (Join-Path $env:TEMP "towerstats-preview.png")
)

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$fortRise = "C:\Program Files (x86)\Steam\steamapps\common\TowerFall\FortRise"

# Fermer le jeu s'il tourne : le mod n'est relu qu'au demarrage.
Get-Process FortRise -ErrorAction SilentlyContinue | ForEach-Object {
  $_.CloseMainWindow() | Out-Null
  if (-not $_.WaitForExit(8000)) { $_ | Stop-Process -Force }
}

if (-not $NoBuild) {
  dotnet build (Join-Path $repo "VSCode\TFModFortRiseWinCounters.csproj") -nologo -v q
  if ($LASTEXITCODE -ne 0) { throw "La compilation a echoue." }
}

cmd /c "cd /d `"$repo\script`" && release_deploy.bat" | Out-Null

Start-Process -FilePath "$fortRise\FortRise.exe" -WorkingDirectory $fortRise
Write-Host "Jeu lance, attente du menu ($WaitGameSeconds s)..."
Start-Sleep $WaitGameSeconds

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class TsWin {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
}
"@
# Sans cela, avec un zoom Windows a 125 %, la capture ne prend qu'un coin de la fenetre.
[TsWin]::SetProcessDPIAware() | Out-Null

$game = Get-Process FortRise -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $game) { throw "La fenetre du jeu est introuvable." }
$h = $game.MainWindowHandle

# Windows refuse de passer une fenetre au premier plan a la demande d'un autre
# processus... sauf si une touche vient d'etre frappee : d'ou l'appui bref sur Alt.
[TsWin]::ShowWindow($h, 9) | Out-Null
[TsWin]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
[TsWin]::SetForegroundWindow($h) | Out-Null
[TsWin]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 800

# F9 (code 0x78), envoye comme une vraie frappe : le jeu lit le clavier via SDL.
$scan = [byte][TsWin]::MapVirtualKey(0x78, 0)
[TsWin]::keybd_event(0x78, $scan, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 120
[TsWin]::keybd_event(0x78, $scan, 2, [UIntPtr]::Zero)

# Le temps de l'animation d'entree et de la reponse du site.
Start-Sleep 4

[TsWin]::ShowWindow($h, 9) | Out-Null
Start-Sleep -Milliseconds 300
$r = New-Object TsWin+RECT; [TsWin]::GetClientRect($h, [ref]$r) | Out-Null
if (($r.R - $r.L) -le 0 -or ($r.B - $r.T) -le 0) { throw "Fenetre du jeu reduite : capture impossible." }
$p = New-Object TsWin+POINT; [TsWin]::ClientToScreen($h, [ref]$p) | Out-Null
$bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
[System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen($p.X, $p.Y, 0, 0, $bmp.Size)
$bmp.Save($Out)
Write-Host "Capture : $Out"

$log = Get-ChildItem "$fortRise\Logs" | Sort-Object LastWriteTime | Select-Object -Last 1
Get-Content $log.FullName | Select-String "TowerStats|Exception|\[Error\]" | ForEach-Object { $_.Line }
