# Fabrique ModFile/towerstats-sample.json : quatre reponses POST d'exemple (2, 3, 4 et 8 joueurs),
# au format du contrat (evening, season, snapshot, group), avec des NOMS FICTIFS.
# Sert a l'apercu F9 (F10 passe de l'une a l'autre) et aux tests de SignatureCheck.
#
#   powershell -ExecutionPolicy Bypass -File tests\SignatureCheck\make-sample.ps1
#
# Les chiffres sont tires au hasard avec une graine fixe : le fichier est reproductible.
# Ce fichier est en UTF-8 AVEC BOM : sans BOM, PowerShell 5.1 le lit en ANSI et les
# accents des titres sortent abimes dans l'exemple (serie -> SAARIE en jeu).

$ErrorActionPreference = "Stop"
# PowerShell 5.1 ecrit sinon les tableaux imbriques en {"value":[...],"Count":n}.
Remove-TypeData System.Array -ErrorAction SilentlyContinue
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$rand = New-Object System.Random 42
# Prenoms courts (6 lettres au plus) : le design suppose des prenoms de joueurs.
$all = @("ALPHA", "BRAVO", "DELTA", "ECHO", "KILO", "LIMA", "OSCAR", "TANGO")

function New-Response([string[]]$names, [int]$matches, [int]$historyLength) {
  $sorted = $names | Sort-Object

  # La soiree : victoires (somme = matchs), combat, titres.
  $today = [ordered]@{}
  foreach ($n in $names) { $today[$n] = 0 }
  for ($i = 0; $i -lt $matches; $i++) { $today[$names[$rand.Next($names.Count)]]++ }
  $players = @()
  $rank = 0; $prev = -1; $pos = 0
  foreach ($n in ($names | Sort-Object { - $today[$_] }, { $_ })) {
    $pos++
    if ($today[$n] -ne $prev) { $rank = $pos; $prev = $today[$n] }
    $players += [ordered]@{ rank = $rank; name = $n; today = $today[$n]; total = $today[$n] * 9 }
  }
  $combat = [ordered]@{}
  foreach ($n in $names) {
    $combat[$n] = [ordered]@{ kill = 10 + $rand.Next(40); death = 10 + $rand.Next(40); self = $rand.Next(5); killFrom = @{}; killBy = [ordered]@{} }
  }
  # Qui a tue qui : un tirage a part, pour ne pas changer les autres chiffres.
  $duels = New-Object System.Random ($names.Count)
  foreach ($victim in $names) {
    foreach ($killer in ($names | Where-Object { $_ -ne $victim })) { $combat[$victim].killBy[$killer] = 1 + $duels.Next(12) }
  }
  $best = $names | Sort-Object { - $combat[$_].kill } | Select-Object -First 1
  $kamikaze = $names | Sort-Object { - $combat[$_].self } | Select-Object -First 1
  $awards = @(
    [ordered]@{ emoji = ""; title = "Meilleur tueur"; value = $combat[$best].kill; unit = "kills"; holders = @(, @($best)) },
    [ordered]@{ emoji = ""; title = "Meilleure série"; value = 3; unit = "victoires d'affilée"; holders = @(, @($names[0])) },
    [ordered]@{ emoji = ""; title = "Bourreau"; value = 9; unit = "kills sur la même cible"; holders = @(, @($names[1], $names[0])) },
    [ordered]@{ emoji = ""; title = "Kamikaze"; value = $combat[$kamikaze].self; unit = "auto-kills"; holders = @(, @($kamikaze)) },
    [ordered]@{ emoji = ""; title = "Clutch"; value = 2; unit = "matchs serrés"; holders = @(@($names[0]), @($names[$names.Count - 1])) },
    [ordered]@{ emoji = ""; title = "Comeback"; value = 2; unit = "victoires de plus en 2e mi-temps"; holders = @(, @($names[$names.Count - 1])) }
  )

  # Les titres du soir (bloc titles) : de quoi voir 1, 2 et 3 titres, et un texte sur 2 lignes.
  $pool = @(
    @(@("TUEUR", "49 KILLS"), @("SERIE", "3 VICT."), @("SNIPER", "K/M 1.32")),
    @(@("BOURREAU", "$($names[0]) x41"), @("KAMIKAZE", "6 FOIS")),
    @(@("CLUTCH", "4 FOIS"), @("COMEBACK", "+2 VICT.")),
    @(, @("CIBLE", "102 MORTS")), @(, @("PAILLASS", "26 FOIS")),
    @(@("POULIDOR", "5 FOIS"), @("CREPE", "2 FOIS")), @(, @("GRILLADE", "3 FOIS")), @(, @("REGULIER", "RAS"))
  )
  $titles = [ordered]@{}
  for ($i = 0; $i -lt $names.Count; $i++) {
    $titles[$names[$i]] = @($pool[$i] | ForEach-Object { [ordered]@{ title = $_[0]; text = $_[1] } })
  }

  # Le bandeau (bloc ticker) : une phrase par joueur, et une phrase sans nom glissee au milieu.
  $quips = @("Tout en controle", "Encore trop bu", "Frais comme un gardon", "Dash 2 en 1 ?", "Rebranche la manette",
    "Touriste professionnel", "Énergie de lundi matin", "Je me casse....")
  $ticker = [System.Collections.ArrayList]::new()
  for ($i = 0; $i -lt $names.Count; $i++) {
    [void]$ticker.Add([ordered]@{ player = $names[$i]; text = $quips[$i] })
    if ($i -eq 0) { [void]$ticker.Add([ordered]@{ player = $null; text = "Clair net précis mais quel connard" }) }
  }

  # Le groupe : 2 saisons officielles, tous les temps (soirees d'avant la S1 comprises), historique.
  function New-Period([int]$evenings, [int]$perEvening) {
    $m = $evenings * $perEvening
    $p = [ordered]@{}
    $left = $m
    foreach ($n in $sorted) { $p[$n] = [ordered]@{ wins = 0; evenings_won = 0; kills = 0; deaths = 0; self_kills = 0 } }
    for ($i = 0; $i -lt $m; $i++) { $p[$names[$rand.Next($names.Count)]].wins++ }
    for ($i = 0; $i -lt $evenings; $i++) { $p[$names[$rand.Next($names.Count)]].evenings_won++ }
    foreach ($n in $sorted) { $p[$n].kills = $m * 3 + $rand.Next($m * 2 + 1); $p[$n].deaths = $m * 3 + $rand.Next($m * 2 + 1); $p[$n].self_kills = $rand.Next($m / 4 + 1) }
    [ordered]@{ evenings = $evenings; matches = $m; detailed_matches = $m; players = $p }
  }
  $s2 = New-Period 6 14; $s2.Insert(0, "end", $null); $s2.Insert(0, "start", "2026-08-15"); $s2.Insert(0, "label", "Saison 2"); $s2.Insert(0, "id", "2")
  $s2.Insert(4, "first_evening", "2026-08-26"); $s2.Insert(5, "last_evening", "2026-12-09")
  $s1 = New-Period 9 12; $s1.Insert(0, "end", "2026-08-14"); $s1.Insert(0, "start", "2025-06-01"); $s1.Insert(0, "label", "Saison 1"); $s1.Insert(0, "id", "1")
  $s1.Insert(4, "first_evening", "2025-06-12"); $s1.Insert(5, "last_evening", "2026-07-30"); $s1.detailed_matches = [int]($s1.matches / 2)
  $allTime = New-Period 60 (13 * [math]::Max(1, $names.Count / 3)); $allTime.Insert(0, "first_evening", "2024-10-03"); $allTime.Insert(1, "last_evening", "2026-12-09")

  $history = @()
  $day = [datetime]"2026-12-09"
  for ($i = 0; $i -lt $historyLength; $i++) {
    $w = [ordered]@{}
    foreach ($n in $sorted) { $w[$n] = $rand.Next(6) }
    $top = ($w.Values | Measure-Object -Maximum).Maximum
    $winners = @($sorted | Where-Object { $top -gt 0 -and $w[$_] -eq $top })
    $total = ($w.Values | Measure-Object -Sum).Sum
    $history += [ordered]@{ date = $day.ToString("yyyy-MM-dd"); matches = $total; wins = $w; winners = $winners }
    $day = $day.AddDays(-7 - $rand.Next(10))
  }

  $id = ($sorted -join "-")
  [ordered]@{
    ok = $true; reason = "stored"; match_number = $matches
    evening = [ordered]@{
      id = $id; group = $id; date = "2026-12-09"; formatted_date = "09/12/2026"
      game_mode = "HeadHunters"; game_mode_label = "Head Hunters"
      players = $players
      details = [ordered]@{ match_count = $matches; combat = $combat; awards = $awards }
    }
    season = [ordered]@{ id = "2"; label = "Saison 2" }
    snapshot = [ordered]@{ id = "HeadHunters-$id"; date = "2026-12-09"; matches = $matches }
    group = [ordered]@{
      id = $id; mode = "HeadHunters"; mode_label = "Head Hunters"; players = $sorted; current_season = "2"
      seasons = @($s2, $s1); all_time = $allTime; history = $history; history_truncated = $false
    }
    titles = $titles
    ticker = @($ticker)
  }
}

$sample = [ordered]@{
  two = New-Response @("ALPHA", "BRAVO") 9 6
  three = New-Response @("ALPHA", "BRAVO", "DELTA") 11 9
  four = New-Response @("ALPHA", "BRAVO", "DELTA", "ECHO") 12 10
  eight = New-Response $all 14 14
}

$out = Join-Path $repo "ModFile\towerstats-sample.json"
$json = $sample | ConvertTo-Json -Depth 12
[IO.File]::WriteAllText($out, $json, (New-Object Text.UTF8Encoding $false))
Write-Host "Exemple ecrit : $out"
