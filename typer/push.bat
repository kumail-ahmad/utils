@echo off
chcp 65001 >nul
set "LOG=C:\K$\projects\typer\push_log.txt"
cd /d "C:\Users\ceo_s\OneDrive\ドキュメント\fire-mist"

:: Only commit if there are actual changes
git status --porcelain | findstr . >nul
if %errorlevel% neq 0 (
    echo [%date% %time%] No changes. Skipped. >> "%LOG%"
    exit /b 0
)

:: Pick a random commit message from commits.txt
for /f "usebackq delims=" %%M in (`powershell -NoProfile -Command "Get-Content 'C:\K$\projects\typer\commits.txt' | Get-Random"`) do set "MSG=%%M"

git add -A
git commit -m "%MSG%" >> "%LOG%" 2>&1

for /f %%C in ('git rev-list --count HEAD') do set "TOTAL=%%C"
echo [%date% %time%] Committed: "%MSG%" (Total commits: %TOTAL%) >> "%LOG%"

:: type C:\K$\projects\typer\push_log.txt
