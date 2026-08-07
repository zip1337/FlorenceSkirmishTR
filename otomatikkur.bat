@echo off
REM FlorenceSkirmishTR - otomatik kurulum (mod tarafi)
REM Kullanim: otomatikkur.bat  [sunucu_yolu]  [bot_token]
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0otomatikkur.ps1" %*
pause
