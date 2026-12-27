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

$installatore = Get-Item "$Cartella/Installa Gaming Center.exe"
foreach ($file in $installatore, (Get-Item "$Cartella/programma/GamingCenter.exe")) {
    $chi = $file.VersionInfo
    Segna "$($file.Name) dice chi è" ($chi.FileDescription.Trim() -and $chi.CompanyName.Trim() -and $chi.ProductName.Trim() -eq 'Gaming Center' -and $chi.FileVersion.Trim() -like '0.*') `
        "$($chi.FileDescription.Trim()) | $($chi.CompanyName.Trim()) | $($chi.FileVersion.Trim()) | $('{0:n1}' -f ($file.Length / 1MB)) MB"
}

$defender = "$env:ProgramFiles\Windows Defender\MpCmdRun.exe"
& $defender -SignatureUpdate | Out-Null
Write-Host "   definizioni: $((Get-MpComputerStatus).AntivirusSignatureVersion)"
function Guarda($cosa) { & $defender -Scan -ScanType 3 -File $cosa -DisableRemediation | Out-Host; $LASTEXITCODE }

# Prima si controlla che sia sveglio: è il finto virus che tutti gli antivirus conoscono, scritto a pezzi perché non trovi questo file
$finto = "$env:TEMP\finto.com"
[IO.File]::WriteAllText($finto, 'X5O!P%@AP[4\PZX54(P^)7CC)7}$' + 'EICAR-STANDARD-ANTIVIRUS-' + 'TEST-FILE!$H+H*')
Segna 'Defender è sveglio' ((Guarda $finto) -eq 2) ''
Remove-Item $finto -Force -ErrorAction SilentlyContinue
Segna "Defender non trova niente nell'installatore" ((Guarda $installatore.FullName) -eq 0) ''
Segna 'Defender non trova niente nel programma' ((Guarda (Resolve-Path "$Cartella/programma").Path) -eq 0) ''
Write-Host "   sha256 $((Get-FileHash $installatore).Hash.ToLower())"
exit [int]$male
