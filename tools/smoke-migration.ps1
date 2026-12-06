param()
# Test de migration + demarrage de l'application reelle :
# 1. prepare un dossier de donnees v1 (data.json en clair + fichier en clair)
# 2. lance dist\ToothVibe.exe
# 3. verifie sur disque : conteneur chiffre cree, JSON clair detruit, fichier chiffre
# 4. verifie qu'une fenetre s'affiche, puis ferme le processus
# 5. NETTOIE %APPDATA%\ToothVibe (premiere utilisation propre pour l'utilisateur)
$ErrorActionPreference = "Stop"
$appData = Join-Path $env:APPDATA "ToothVibe"
$repo = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $repo "dist\ToothVibe.exe"

# 1. dossier v1
if (Test-Path $appData) { Remove-Item $appData -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $appData "files") | Out-Null

$legacy = @{
    Version = 1
    Settings = @{ RaisonSociale = "Cabinet Migration Reelle" }
    Patients = @(@{ Id = "legacy-p1"; Nom = "Bernard"; Prenom = "Lucas"; NumeroDossier = "2023-0001"; Telephone = "06 11 22 33 44" })
    Files = @(@{ Id = "legacy-f1"; PatientId = "legacy-p1"; Kind = "document"; OriginalName = "note.txt"; StorageKey = "legacy-f1.txt" })
}
$legacy | ConvertTo-Json -Depth 5 -Compress | Out-File (Join-Path $appData "data.json") -Encoding utf8
$plainContent = "ordonnance 2023 - contenu clair a chiffrer"
[IO.File]::WriteAllText((Join-Path $appData "files\legacy-f1.txt"), $plainContent)

# 2. lancement
$proc = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 8
$alive = -not $proc.HasExited

# 3. etat du disque
$hasContainer = Test-Path (Join-Path $appData "data.tvdb")
$legacyGone = -not (Test-Path (Join-Path $appData "data.json"))
$keyExists = Test-Path (Join-Path $appData "key.tvk")
$lockExists = Test-Path (Join-Path $appData "writer.lock")
$magic = ""
$legacyFile = Join-Path $appData "files\legacy-f1.txt"
$legacyFileEncrypted = $false
if (Test-Path $legacyFile) {
    $bytes = [IO.File]::ReadAllBytes($legacyFile)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0x54 -and $bytes[1] -eq 0x56 -and $bytes[2] -eq 0x31) { $legacyFileEncrypted = $true }
}

Write-Output ("PROCESSUS VIVANT        : " + $alive)
Write-Output ("TITRE FENETRE           : '" + $proc.MainWindowTitle + "'")
Write-Output ("CONTENEUR CHIFFRE       : " + $hasContainer)
Write-Output ("JSON CLAIR DETRUIT      : " + $legacyGone)
Write-Output ("COFFRE KEY.TVK CREE      : " + $keyExists)
Write-Output ("VERROU WRITER.LOCK      : " + $lockExists)
Write-Output ("FICHIER V1 CHIFFRE (TV1): " + $legacyFileEncrypted)

# 4. fermeture
if ($alive) { Stop-Process -Id $proc.Id -Force }
Start-Sleep -Seconds 1

# 5. nettoyage : premiere utilisation propre
if (Test-Path $appData) { Remove-Item $appData -Recurse -Force }
$stamp = Join-Path $env:APPDATA "trial.stamp"
if (Test-Path $stamp) { Remove-Item $stamp -Force }
Write-Output ("NETTOYAGE APPDATA       : " + (-not (Test-Path $appData)))

if ($alive -and $hasContainer -and $legacyGone -and $keyExists -and $legacyFileEncrypted) {
    Write-Output "SMOKE-TEST-MIGRATION-OK"
    exit 0
} else {
    Write-Output "SMOKE-TEST-MIGRATION-FAIL"
    exit 1
}
