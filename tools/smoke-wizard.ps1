param()
# Smoke test complet de l'exe reel (UI Automation) :
# premier lancement -> boite d'essai -> assistant 3 etapes (cabinet, admin,
# code de recuperation) -> connexion -> ECRAN PRINCIPAL.
# Verifie au passage que le bug v1.0.1 (« Aucune session ouverte. ») est bien
# corrigé : l'assistant doit se terminer sans erreur.
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms

$repo = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $repo "dist\ToothVibe.exe"
$appData = Join-Path $env:APPDATA "ToothVibe"
$AdminPw = "Smoke2026fiable"
$Cabinet = "Cabinet Smoke Test"

if (-not (Test-Path $exe)) { Write-Output "EXE-MANQUANT"; exit 1 }

# 1. premiere utilisation propre
if (Test-Path $appData) { Remove-Item $appData -Recurse -Force }
Get-Process -Name "ToothVibe" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

function Get-Desktop { return [System.Windows.Automation.AutomationElement]::RootElement }

function Wait-Window([string]$exactName, [int]$timeoutSec) {
    $deadline = (Get-Date).AddSeconds($timeoutSec)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 400
        $cond = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::NameProperty, $exactName)
        $w = (Get-Desktop).FindFirst([System.Windows.Automation.TreeScope]::Children, $cond)
        if ($w -ne $null) { return $w }
    }
    return $null
}

function Wait-MessageBox([int]$timeoutSec) {
    $deadline = (Get-Date).AddSeconds($timeoutSec)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 400
        $kids = (Get-Desktop).FindAll([System.Windows.Automation.TreeScope]::Children,
            [System.Windows.Automation.Condition]::TrueCondition)
        foreach ($k in $kids) {
            if ($k.Current.ClassName -eq "#32770" -and $k.Current.Name -like "ToothVibe*") { return $k }
        }
    }
    return $null
}

function Find-Child($parent, $controlType, $name) {
    $c1 = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType)
    $c2 = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $cond = New-Object System.Windows.Automation.AndCondition($c1, $c2)
    return $parent.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Find-Edits($window) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Edit)
    return @($window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond))
}

function Set-EditValue($edit, [string]$value) {
    $vp = $edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $vp.SetValue($value)
}

function Invoke-Button($parent, [string]$name) {
    $b = Find-Child $parent ([System.Windows.Automation.ControlType]::Button) $name
    if ($b -eq $null) { return $false }
    $ip = $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $ip.Invoke()
    return $true
}

function Dump-AppState {
    Write-Output ("   APPDATA: " + ((Get-ChildItem $appData -ErrorAction SilentlyContinue | ForEach-Object { $_.Name }) -join ", "))
    $logs = Get-ChildItem (Join-Path $appData "logs") -ErrorAction SilentlyContinue
    foreach ($l in $logs) {
        Write-Output ("   CRASH LOG: " + $l.Name)
        Get-Content $l.FullName | Select-Object -First 8 | ForEach-Object { Write-Output ("     " + $_) }
    }
    $kids = (Get-Desktop).FindAll([System.Windows.Automation.TreeScope]::Children,
        [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($k in $kids) {
        if ($k.Current.ProcessId -eq $proc.Id) {
            Write-Output ("   FENETRE(pid): '" + $k.Current.Name + "' classe=" + $k.Current.ClassName)
            $sub = $k.FindAll([System.Windows.Automation.TreeScope]::Children,
                [System.Windows.Automation.Condition]::TrueCondition)
            foreach ($s in $sub) {
                Write-Output ("     ENFANT: '" + $s.Current.Name + "' classe=" + $s.Current.ClassName + " type=" + $s.Current.ControlType.ProgrammaticName)
            }
        }
    }
}

function Invoke-Checkbox($window, [string]$namePart) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::CheckBox)
    $boxes = @($window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond))
    foreach ($c in $boxes) {
        if ($c.Current.Name -like "*$namePart*") {
            $tp = $c.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
            $tp.Toggle()
            return $true
        }
    }
    return $false
}

Write-Output "1. Lancement de ToothVibe (premiere utilisation)..."
$proc = Start-Process -FilePath $exe -PassThru

# 2. boite d'information licence (essai) -> OK
$mb = Wait-MessageBox 30
if ($mb -eq $null) { Write-Output "FAIL: boite d'essai absente"; if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }; exit 1 }
Write-Output ("2. Boite d'essai affichee : '" + ($mb.Current.Name) + "' -> OK")
[void](Invoke-Button $mb "OK")

# 3. assistant, etape 1 : identite du cabinet
$wiz = Wait-Window "ToothVibe - premiere utilisation" 30
if ($wiz -eq $null) { Write-Output "FAIL: assistant absent"; if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }; exit 1 }
Write-Output "3. Assistant ouvert (etape 1 : identite du cabinet)"
$edits = Find-Edits $wiz
if ($edits.Count -lt 1) { Write-Output "FAIL: champs etape 1 introuvables"; Stop-Process -Id $proc.Id -Force; exit 1 }
Set-EditValue $edits[0] $Cabinet
[void](Invoke-Button $wiz "Suivant")
Write-Output "   Raison sociale saisie, Suivant clique."

# 4. assistant, etape 2 : compte administrateur
Start-Sleep -Milliseconds 800
$edits = Find-Edits $wiz
if ($edits.Count -lt 4) { Write-Output ("FAIL: champs etape 2 introuvables (" + $edits.Count + ")"); Stop-Process -Id $proc.Id -Force; exit 1 }
Set-EditValue $edits[0] "Dr Smoke"
Set-EditValue $edits[1] "smoke@test.fr"
Set-EditValue $edits[2] $AdminPw
Set-EditValue $edits[3] $AdminPw
[void](Invoke-Button $wiz "Suivant")
Write-Output "4. Administrateur saisi, Suivant clique (etape 3 attendue)."

# 5. assistant, etape 3 : code de recuperation -> cocher + Terminer
Start-Sleep -Milliseconds 800
$step3ok = Invoke-Checkbox $wiz "enregistre"
if (-not $step3ok) { Write-Output "FAIL: case de confirmation absente"; Stop-Process -Id $proc.Id -Force; exit 1 }
Start-Sleep -Milliseconds 400
# diagnostic : etat de la case et du bouton
$cbCond = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::CheckBox)
$cb = $wiz.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cbCond)
if ($cb -ne $null) {
    $tp = $cb.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    Write-Output ("   Case a cocher : " + $tp.Current.ToggleState)
}
$btnTerm = Find-Child $wiz ([System.Windows.Automation.ControlType]::Button) "Terminer"
if ($btnTerm -eq $null) {
    Write-Output "FAIL: bouton Terminer introuvable"
    $allBtns = $wiz.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cbCond)
    Write-Output ("   Cases: " + $allBtns.Count)
    Stop-Process -Id $proc.Id -Force
    exit 1
}
Write-Output ("   Bouton Terminer : IsEnabled=" + $btnTerm.Current.IsEnabled)
[void](Invoke-Button $wiz "Terminer")
Start-Sleep -Seconds 3
# diagnostic : toutes les fenetres du processus ToothVibe
$kids = (Get-Desktop).FindAll([System.Windows.Automation.TreeScope]::Children,
    [System.Windows.Automation.Condition]::TrueCondition)
foreach ($k in $kids) {
    if ($k.Current.ProcessId -eq $proc.Id) {
        Write-Output ("   FENETRE: '" + $k.Current.Name + "' classe=" + $k.Current.ClassName + " type=" + $k.Current.ControlType.ProgrammaticName)
    }
}
Write-Output "5. Code confirme, Terminer clique. (bug 'Aucune session ouverte.' absent si on atteint l'etape suivante)"

# boite d'information de fin d'installation -> OK
# (modale possedee par l'assistant : elle vit dans le sous-arbre UIA du wizard)
$infoFound = $false
$deadline2 = (Get-Date).AddSeconds(25)
while ((Get-Date) -lt $deadline2) {
    Start-Sleep -Milliseconds 500
    $okBtn = Find-Child $wiz ([System.Windows.Automation.ControlType]::Button) "OK"
    if ($okBtn -ne $null) {
        $infoFound = $true
        Write-Output "   Boite de fin d'installation affichee -> OK"
        $ipo = $okBtn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $ipo.Invoke()
        break
    }
    $loginEarly = Wait-Window "ToothVibe - connexion" 1
    if ($loginEarly -ne $null) { break }
}
if (-not $infoFound) { Write-Output "   (pas de boite de fin d'installation)" }

# 6. fenetre de connexion
$login = Wait-Window "ToothVibe - connexion" 30
if ($login -eq $null) { Write-Output "FAIL: fenetre de connexion absente (Finish a echoue ?)"; Dump-AppState; Stop-Process -Id $proc.Id -Force; exit 1 }
Write-Output "6. Fenetre de connexion ouverte : l'assistant s'est termine SANS l'erreur de session."
$pwEdit = $null
foreach ($e in (Find-Edits $login)) { $pwEdit = $e }   # le seul champ Edit = mot de passe
if ($pwEdit -eq $null) { Write-Output "FAIL: champ mot de passe introuvable"; Stop-Process -Id $proc.Id -Force; exit 1 }
Set-EditValue $pwEdit $AdminPw
[void](Invoke-Button $login "Ouvrir la session")
Write-Output "   Mot de passe saisi, session ouverte."

# 7. ecran principal
$main = Wait-Window ("ToothVibe - " + $Cabinet) 60
$okMain = ($main -ne $null) -and (-not $proc.HasExited)
Write-Output ("7. Ecran principal atteint : " + $okMain)

# 8. etat du disque chiffre
$hasContainer = Test-Path (Join-Path $appData "data.tvdb")
$hasKey = Test-Path (Join-Path $appData "key.tvk")
$hasLock = Test-Path (Join-Path $appData "writer.lock")
$hasBackup = (Test-Path (Join-Path $appData "backups"))
Write-Output ("   Conteneur chiffre: $hasContainer | Coffre: $hasKey | Verrou: $hasLock | Sauvegardes: $hasBackup")

# 9. fermeture propre puis nettoyage
if (-not $proc.HasExited) {
    [void]$proc.CloseMainWindow()
    Start-Sleep -Seconds 2
    if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
}
Start-Sleep -Milliseconds 500
if (Test-Path $appData) { Remove-Item $appData -Recurse -Force }
Write-Output ("8. Nettoyage APPDATA : " + (-not (Test-Path $appData)))

if ($okMain -and $hasContainer -and $hasKey) {
    Write-Output "SMOKE-WIZARD-OK (assistant complet -> ecran principal)"
    exit 0
} else {
    Write-Output "SMOKE-WIZARD-FAIL"
    exit 1
}
