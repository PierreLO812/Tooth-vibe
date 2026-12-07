@echo off
rem =====================================================================
rem  ToothVibe - compilation en UNE commande vers le dossier dist\
rem  Aucune installation requise : compilateur C# inclus dans Windows.
rem
rem  Usage          : build.cmd
rem  Resultat       : dist\ToothVibe.exe, dist\ToothVibe.Tests.exe
rem
rem  Outils editeur locaux (facultatifs, hors depot public) : si le dossier
rem  private-tools\ existe, les outils internes de l'editeur y sont compiles.
rem
rem  Signature de code (facultative) : si la variable d'environnement
rem  TV_SIGN_CERT pointe vers un certificat .pfx (mot de passe dans
rem  TV_SIGN_PASSWORD), chaque exe livre est signe avec signtool.
rem =====================================================================
setlocal
cd /d "%~dp0"

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo ERREUR : compilateur .NET Framework 4 introuvable.
    echo Windows 10/11 l'inclut normalement. Verifiez que .NET Framework 4.x est actif.
    exit /b 1
)

if not exist dist mkdir dist

echo [1/4] Application (ToothVibe.exe)...
"%CSC%" @app.rsp
if errorlevel 1 goto :fail
move /y ToothVibe.exe dist\ToothVibe.exe >nul

echo [2/4] Tests automatiques (ToothVibe.Tests.exe)...
"%CSC%" @tests.rsp
if errorlevel 1 goto :fail
move /y ToothVibe.Tests.exe dist\ToothVibe.Tests.exe >nul

echo [3/4] Outils editeur (facultatifs)...
if exist private-tools\keygen.rsp (
    "%CSC%" @private-tools\keygen.rsp
    if errorlevel 1 goto :fail
    echo   Outils editeur compiles dans private-tools\.
) else (
    echo   Aucun outil editeur local : etape ignoree.
)

echo [4/4] Signature de code...
if defined TV_SIGN_CERT (
    where signtool >nul 2>nul
    if errorlevel 1 (
        echo   AVERTISSEMENT : TV_SIGN_CERT defini mais signtool introuvable.
        echo   Installez le Windows SDK ou retirez la variable. Etape ignoree.
    ) else (
        signtool sign /fd SHA256 /f "%TV_SIGN_CERT%" /p "%TV_SIGN_PASSWORD%" dist\ToothVibe.exe
        if errorlevel 1 goto :fail
        signtool sign /fd SHA256 /f "%TV_SIGN_CERT%" /p "%TV_SIGN_PASSWORD%" dist\ToothVibe.Tests.exe
        if errorlevel 1 goto :fail
        echo   Signature appliquee.
    )
) else (
    echo   Aucun certificat fourni ^(TV_SIGN_CERT^) : etape ignoree.
)

echo.
echo ============================================================
echo  BUILD OK
echo    dist\ToothVibe.exe         - application portable
echo    dist\ToothVibe.Tests.exe   - suite de tests autonome
echo ============================================================
exit /b 0

:fail
echo.
echo ECHEC de la compilation. Consultez les messages ci-dessus.
exit /b 1
