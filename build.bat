@echo off
rem =====================================================================
rem  ToothVibe - compilation en une commande (aucune installation requise)
rem  Utilise le compilateur C# inclus dans Windows (Framework .NET 4).
rem  Resultat : ToothVibe.exe (application autonome, ~240 Ko)
rem =====================================================================
setlocal
cd /d "%~dp0"

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo Le compilateur .NET Framework 4 est introuvable.
    echo Windows 10/11 l'inclut normalement. Verifiez que le .NET Framework 4.x est active.
    pause
    exit /b 1
)

echo Compilation de ToothVibe.exe...
"%CSC%" @app.rsp
if errorlevel 1 (
    echo.
    echo ECHEC de la compilation. Consultez les messages ci-dessus.
    pause
    exit /b 1
)

echo.
echo OK : ToothVibe.exe est pret dans ce dossier.
echo Double-cliquez dessus pour lancer l'application.
pause
