; =====================================================================
;  ToothVibe 1.0 - script d'installation (Inno Setup 6)
;  Compilation : ouvrez ce fichier dans Inno Setup et cliquez sur
;  "Compile" (ou : iscc.exe installer\ToothVibe.iss).
;  Resultat : installer\ToothVibe-Setup.exe
;
;  Desinstallation : NE SUPPRIME JAMAIS les donnees du cabinet
;  (%APPDATA%\ToothVibe ou le dossier reseau configure). Une case
;  facultative permet de les supprimer explicitement.
; =====================================================================

#define AppName ToothVibe
#define AppVersion "1.0.2"
#define AppPublisher "ToothVibe"
#define AppExeName "ToothVibe.exe"

[Setup]
AppId={{7C1A2B3D-4E5F-4A6B-8C9D-0E1F2A3B4C5D}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\ToothVibe
DefaultGroupName=ToothVibe
UninstallDisplayName=ToothVibe (suppression du logiciel uniquement)
OutputDir=..
OutputBaseFilename=ToothVibe-Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
MinVersion=10.0

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Files]
Source: "..\dist\ToothVibe.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\ToothVibe.Tests.exe"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\docs\Guide-ToothVibe.pdf"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{group}\ToothVibe"; Filename: "{app}\{#AppExeName}"
Name: "{group}\Guide utilisateur (PDF)"; Filename: "{app}\Guide-ToothVibe.pdf"; Flags: skipifsourcedoesntexist
Name: "{autodesktop}\ToothVibe"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Raccourci sur le &bureau"; GroupDescription: "Raccourcis :"

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Lancer ToothVibe maintenant"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Par defaut, RIEN : les donnees chiffrees du cabinet sont conservees.

[Code]
var
  DeleteDataPage: TOutputMsgWizardPage;

procedure InitializeWizard;
begin
  // Page facultative de desinstallation : suppression explicite des donnees.
  DeleteDataPage := CreateOutputMsgPage(
    wpReady,
    'Donnees du cabinet',
    'Ou sont vos donnees ?',
    'Vos donnees chiffrees ne sont JAMAIS supprimees par la desinstallation.' + #13#10 +
    'Ce programme installe uniquement le logiciel. Les donnees restent dans' + #13#10 +
    '%APPDATA%\ToothVibe (ou le dossier reseau que vous avez configure).' + #13#10#13#10 +
    'Pour effacer definitivement toutes les donnees, utilisez plutot' + #13#10 +
    'Parametres > Demonstration > Effacer toutes les donnees dans l''application.');
end;
