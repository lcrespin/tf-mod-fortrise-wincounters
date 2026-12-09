# Fabrique une photo de test du jour, au format envoye par le mod (id, date, value v4),
# pour l'envoyer a une instance towerstats de TEST avec SignatureCheck --send.
#
#   powershell -ExecutionPolicy Bypass -File tests\SignatureCheck\make-test-body.ps1 -Matches 2 -Out corps.json
#
# Joueurs LOUIS et DAVID, mode HeadHunters. Matchs fictifs : LOUIS gagne le 1er 8-3,
# DAVID le 2e 8-5, LOUIS le 3e 8-6. Les compteurs sont coherents avec ces matchs.

param(
  [ValidateRange(1, 3)][int]$Matches = 1,
  [Parameter(Mandatory = $true)][string]$Out,
  # Jour de la photo (aujourd'hui par defaut ; le serveur accepte aussi la veille).
  [datetime]$Day = (Get-Date).Date,
  # Heure de value.date : une heure plus ancienne donne une photo "depassee" (superseded).
  [ValidateRange(0, 23)][int]$Hour = (Get-Date).Hour,
  # Score de DAVID au 1er match (3 par defaut). Le changer donne un fil qui ne prolonge
  # pas les photos deja recues ce jour-la : le serveur repart de zero (comme un reset).
  [ValidateRange(0, 7)][int]$FirstScore = 3
)

$ErrorActionPreference = "Stop"
$all = @(
  @{ winner = "LOUIS"; scores = [ordered]@{ LOUIS = 8; DAVID = $FirstScore } },
  @{ winner = "DAVID"; scores = [ordered]@{ LOUIS = 5; DAVID = 8 } },
  @{ winner = "LOUIS"; scores = [ordered]@{ LOUIS = 8; DAVID = 6 } }
)
$played = $all[0..($Matches - 1)]

function New-Stats($name) {
  $wins = @($played | Where-Object { $_.winner -eq $name }).Count
  $kills = ($played | ForEach-Object { $_.scores[$name] } | Measure-Object -Sum).Sum
  $other = if ($name -eq "LOUIS") { "DAVID" } else { "LOUIS" }
  $deaths = ($played | ForEach-Object { $_.scores[$other] } | Measure-Object -Sum).Sum
  [ordered]@{
    win = $wins; kill = $kills; death = $deaths; self = 0
    killFrom = [ordered]@{ Arrow = $deaths }
    killBy = [ordered]@{ $other = $deaths }
  }
}

$now = $Day.Date.AddHours($Hour)
$today = $now.ToString("yyyy-MM-dd")
$wins = [ordered]@{
  DAVID = @($played | Where-Object { $_.winner -eq "DAVID" }).Count
  LOUIS = @($played | Where-Object { $_.winner -eq "LOUIS" }).Count
}
$stats = [ordered]@{ DAVID = (New-Stats "DAVID"); LOUIS = (New-Stats "LOUIS") }

$value = [ordered]@{
  version = "v4"
  date = $now.ToString("yyyy-MM-dd-HH")
  mode = "HeadHunters"
  matchsResults = @($played | ForEach-Object { $_.scores })
  todayWin = $wins
  totalWin = $wins
  today = $stats
  total = $stats
}

$body = [ordered]@{
  id = "HeadHunters-DAVID-LOUIS"
  date = $today
  value = ($value | ConvertTo-Json -Depth 10 -Compress)
}

$json = $body | ConvertTo-Json -Depth 3 -Compress
[IO.File]::WriteAllText($Out, $json, (New-Object Text.UTF8Encoding $false))
Write-Host "Photo de test ($Matches match(s), $today) : $Out"
