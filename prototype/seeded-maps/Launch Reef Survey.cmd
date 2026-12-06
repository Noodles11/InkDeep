@echo off
where.exe node.exe >nul 2>nul
if errorlevel 1 (
  echo Reef Survey needs Node.js on PATH.
  pause
  exit /b 1
)
node.exe "%~dp0preview.mjs" --open %*
if errorlevel 1 pause
