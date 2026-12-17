@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "OUT=%~dp0PC-%RANDOM%-%RANDOM%.txt"
if exist "%OUT%" goto fail
echo KVANT PC report >"%OUT%"
if not exist "%OUT%" goto fail
(
ver
echo %DATE% %TIME%
chcp
set PROCESSOR_ARCHITE
for %%K in (ProductName CSDVersion CurrentBuildNumber) do reg query "HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion" /v %%K
for %%K in (ACP OEMCP) do reg query "HKLM\SYSTEM\CurrentControlSet\Control\Nls\CodePage" /v %%K
for %%K in (sDecimal sThousand sShortDate sTimeFormat sList) do reg query "HKCU\Control Panel\International" /v %%K
for %%R in (SOFTWARE SOFTWARE\Wow6432Node) do (
for %%K in (DLLPATH CONFIGFILE01) do reg query "HKLM\%%R\Borland\Database Engine" /v %%K
for %%N in (v2.0.50727 v3.5 v4\Client v4\Full) do reg query "HKLM\%%R\Microsoft\NET Framework Setup\NDP\%%N" /v Version
reg query "HKLM\%%R\Microsoft\NET Framework Setup\NDP\v4\Full" /v Release
reg query "HKLM\%%R\Microsoft\Windows\CurrentVersion\App Paths\excel.exe" /ve
)
) >>"%OUT%" 2>&1
if "%~1"=="" goto done
set "DB=%~f1"
if exist "%~f1\Database\FreeMeasures.DB" set "DB=%~f1\Database"
if not exist "%DB%\FreeMeasures.DB" goto missing
(
echo Database candidate "%DB%"
for %%F in ("%DB%\FreeMeasures.*" "%DB%\FreeSamples.*" "%DB%\FreeMeasureBlankSamples.*" "%DB%\Probopodgotovki.*" "%DB%\version.txt" "%DB%\..\kvant4.exe") do if exist "%%~fF" echo "%%~nxF" %%~zF bytes %%~tF
if exist "%DB%\version.txt" type "%DB%\version.txt"
echo.
echo DB files:
dir /a:-d /b "%DB%\*.DB"
) >>"%OUT%" 2>&1
goto done
:missing
echo FreeMeasures.DB not found in selected folder or Database. >>"%OUT%"
echo FreeMeasures.DB not found. System report only.
:done
echo Report saved to "%OUT%"
echo Check the report before sharing. Missing registry keys are normal.
if /i not "%~2"=="--quiet" pause
exit /b 0
:fail
echo Cannot write here. Use a writable folder.
if /i not "%~2"=="--quiet" pause
exit /b 1
