@echo off
REM ============================================================
REM  FlorenceSkirmishTR v2 - derleme
REM  Gereksinim: .NET 6 SDK (dotnet --version ile kontrol et)
REM  Sunucu yolu farkliysa asagidaki degiskeni degistir.
REM ============================================================
set SERVERPATH=C:\FlorenceDedicated

echo.
echo [1/2] Derleniyor... (sunucu: %SERVERPATH%)
dotnet build "%~dp0src\FlorenceSkirmishTR.csproj" -c Release -p:BannerlordServerPath=%SERVERPATH%
if errorlevel 1 (
    echo.
    echo  DERLEME HATASI - yukaridaki hata ciktisini kopyala.
    pause
    exit /b 1
)

echo.
echo [2/2] SubModule.xml kopyalaniyor...
if not exist "%SERVERPATH%\Modules\FlorenceSkirmishTR" mkdir "%SERVERPATH%\Modules\FlorenceSkirmishTR"
copy /Y "%~dp0SubModule.xml" "%SERVERPATH%\Modules\FlorenceSkirmishTR\SubModule.xml" >nul

echo.
echo ============================================================
echo  TAMAM.
echo  DLL:    %SERVERPATH%\Modules\FlorenceSkirmishTR\bin\Win64_Shipping_Server\FlorenceSkirmishTR.dll
echo  Config: %SERVERPATH%\Modules\FlorenceSkirmishTR\florence_config.json (ilk calismada olusur)
echo  Data:   %SERVERPATH%\Modules\FlorenceSkirmishTR\Data\
echo  Konsolda gormen gereken satir:  [FSK] FlorenceSkirmishTR v3.0.0.
echo ============================================================
pause
