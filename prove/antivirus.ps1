# Cosa vede un antivirus in quello che si consegna: chi ha firmato i file, come si presentano, e cosa ne dice Microsoft Defender.
# Defender dice la sua solo su questi file e con le definizioni di oggi: SmartScreen è un'altra cosa, e guarda la firma e quanti li scaricano.
param([string]$Cartella = 'consegna')

$ErrorActionPreference = 'Stop'
$male = $false
function Segna($nome, $bene, $dettaglio) {
    Write-Host "[$(if ($bene) { 'ok' } else { 'NO' })] $nome  $dettaglio"
    if (-not $bene) { $script:male = $true }
}

# I pezzi non nostri devono avere ancora la firma di chi li ha fatti
$pezzi = @(Get-ChildItem "$Cartella/programma" -Recurse -Include *.exe, *.dll)
$senza = @($pezzi | Where-Object { (Get-AuthenticodeSignature $_).Status -ne 'Valid' } | Select-Object -ExpandProperty Name | Sort-Object)
Segna 'senza firma ci sono solo i nostri tre file' (($senza -join ' ') -eq 'GamingCenter.dll GamingCenter.exe GamingCenter.Motore.dll') "$($pezzi.Count) file, senza firma: $($senza -join ', ')"

$installatore = Get-Item "$Cartella/GamingCenter-Setup.exe"
foreach ($file in $installatore, (Get-Item "$Cartella/programma/GamingCenter.exe")) {
    $chi = $file.VersionInfo
    Segna "$($file.Name) dice chi è" ($chi.FileDescription.Trim() -and $chi.CompanyName.Trim() -and $chi.ProductName.Trim() -eq 'Gaming Center' -and $chi.FileVersion.Trim() -like '1.*') `
        "$($chi.FileDescription.Trim()) | $($chi.CompanyName.Trim()) | $($chi.FileVersion.Trim()) | $('{0:n1}' -f ($file.Length / 1MB)) MB"
}

$defender = "$env:ProgramFiles\Windows Defender\MpCmdRun.exe"
# Su una macchina appena accesa il suo servizio può essere ancora fermo: si aspetta che risponda
for ($volta = 1; $volta -le 12 -and -not (Get-MpComputerStatus -ErrorAction SilentlyContinue).AMServiceEnabled; $volta++) {
    Write-Host '   Defender non risponde ancora'
    Start-Service WinDefend -ErrorAction SilentlyContinue
    Start-Sleep 15
}
& $defender -SignatureUpdate | Out-Null
Write-Host "   definizioni: $((Get-MpComputerStatus).AntivirusSignatureVersion)"

# Finisce con 2 sia quando trova un virus sia quando non riesce a guardare: in quel caso però dà il numero dell'errore, e si riprova
function Guarda($cosa) {
    for ($volta = 1; $volta -le 4; $volta++) {
        $dice = & $defender -Scan -ScanType 3 -File $cosa -DisableRemediation 2>&1
        $codice = $LASTEXITCODE
        $dice | Out-Host
        if (-not ($dice -match 'hr = 0x')) { return $(if ($codice -eq 0) { 'niente' } else { 'qualcosa' }) }
        Start-Sleep 15
    }
    'non risponde'
}

# Prima si controlla che sia sveglio: è il finto virus che tutti gli antivirus conoscono, scritto a pezzi perché non trovi questo file
$finto = "$env:TEMP\finto.com"
[IO.File]::WriteAllText($finto, 'X5O!P%@AP[4\PZX54(P^)7CC)7}$' + 'EICAR-STANDARD-ANTIVIRUS-' + 'TEST-FILE!$H+H*')
$trova = Guarda $finto
Segna 'Defender è sveglio' ($trova -eq 'qualcosa') "nel finto virus trova: $trova"
Remove-Item $finto -Force -ErrorAction SilentlyContinue
$trova = Guarda $installatore.FullName
Segna "Defender non trova niente nell'installatore" ($trova -eq 'niente') "trova: $trova"
$trova = Guarda (Resolve-Path "$Cartella/programma").Path
Segna 'Defender non trova niente nel programma' ($trova -eq 'niente') "trova: $trova"
Write-Host "   sha256 $((Get-FileHash $installatore).Hash.ToLower())"
exit [int]$male
