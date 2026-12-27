# Installa davvero i programmi del catalogo su un Windows pulito, e scrive come si chiamano nel menu Start.
# Serve a tenere giusto "avvio" in catalogo.json. Si lancia da GitHub: Actions, "Censimento dei programmi".
param([int]$Parte = 0, [int]$Parti = 1, [string]$Solo = '')

$ErrorActionPreference = 'Continue'
$catalogo = Get-Content "$PSScriptRoot/../src/Motore/catalogo.json" -Raw -Encoding utf8 | ConvertFrom-Json
$programmi = @($catalogo.sezioni.gruppi.programmi | Where-Object winget)
if ($Solo) { $programmi = @($programmi | Where-Object { $_.id -in $Solo.Split(',') }) }
$programmi = @(for ($i = $Parte; $i -lt $programmi.Count; $i += $Parti) { $programmi[$i] })

function Menu { Get-StartApps | ForEach-Object { "$($_.Name)`t$($_.AppID)" } }

winget source update --disable-interactivity | Out-Null
$esito = foreach ($p in $programmi) {
    $prima = @(Menu)
    $orologio = [Diagnostics.Stopwatch]::StartNew()
    $registro = "$env:TEMP\$($p.id).txt"
    $lavoro = Start-Process winget -ArgumentList "install --id $($p.winget) --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity" -PassThru -NoNewWindow -RedirectStandardOutput $registro
    $finito = $lavoro.WaitForExit(600000)
    if (-not $finito) { taskkill /PID $lavoro.Id /T /F | Out-Null }
    $codice = if ($finito) { '0x{0:X8}' -f $lavoro.ExitCode } else { 'troppo lento' }
    Start-Sleep 6
    $nuove = @(Menu | Where-Object { $_ -notin $prima })
    $comandi = @(Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Links", "$env:ProgramFiles\WinGet\Links" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name) -join ' '
    Write-Host ("{0,-14} {1,-12} {2,4} s   {3}" -f $p.id, $codice, [int]$orologio.Elapsed.TotalSeconds, ($nuove -join ' | '))
    if ($codice -ne '0x00000000') { Get-Content $registro -Encoding utf8 | Where-Object { $_ -match '\w' } | Select-Object -Last 6 | ForEach-Object { Write-Host "      $_" } }
    [pscustomobject]@{ id = $p.id; codice = $codice; secondi = [int]$orologio.Elapsed.TotalSeconds; menu = $nuove; comandi = $comandi }
}
New-Item -ItemType Directory -Force risultati | Out-Null
$esito | ConvertTo-Json -Depth 4 | Set-Content "risultati/censimento-$Parte.json" -Encoding utf8
