@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "rc=1"
set "log=%TEMP%\KvantMirror-check-%RANDOM%-%RANDOM%.txt"
if exist "%log%" exit /b 1
echo KvantMirror 0.22 x86 >"%log%"
ver >>"%log%"
if not exist "%~dp0KvantMirror.exe" goto missing
if not exist "%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\clr.dll" goto framework
start "" /wait "%~dp0KvantMirror.exe" --check-mirror
set "rc=%ERRORLEVEL%"
if not "%rc%"=="0" goto failed
echo PASS - mirror self-test, synthetic data only. >>"%log%"
goto done
:missing
echo FAIL - extract the entire ZIP into one folder. >>"%log%"
goto done
:framework
echo FAIL - .NET Framework 4 Full x86 is required. >>"%log%"
goto done
:failed
echo FAIL - test exit code %rc%. Check .NET Framework 4 Full and TEMP. >>"%log%"
:done
type "%log%"
echo Log "%log%"
if /i not "%~1"=="--quiet" pause
exit /b %rc%
