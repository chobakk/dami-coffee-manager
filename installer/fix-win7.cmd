@echo off
rem Dami: one-time Windows 7 fixes (Universal C Runtime KB2999226 + KB3063858, which .NET needs).
rem Windows Update's service must run for wusa to install them, so switch it on just for this and put it back after.
setlocal
cd /d "%~dp0"
set LOG=%~dp0fix-win7.log
set WU=
for /f "tokens=3" %%a in ('reg query HKLM\SYSTEM\CurrentControlSet\Services\wuauserv /v Start 2^>nul ^| find "Start"') do set WU=%%a
echo [%date% %time%] wuauserv start was %WU% >> "%LOG%"
sc config wuauserv start= demand >> "%LOG%" 2>&1
net start wuauserv >> "%LOG%" 2>&1
for %%k in (KB2999226 KB3063858) do (
  wusa "%~dp0Windows6.1-%%k-x64.msu" /quiet /norestart
  call echo %%k exit code %%errorlevel%% >> "%LOG%"
)
if /i "%WU%"=="0x4" (net stop wuauserv >nul 2>&1 & sc config wuauserv start= disabled >> "%LOG%" 2>&1)
endlocal
