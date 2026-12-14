@echo off
REM ============================================================
REM  PublicSkirmish - derleme
REM  Gereksinim: .NET 6 SDK (dotnet --version ile kontrol et)
REM  Sunucu yolu farkliysa asagidaki degiskeni degistir.
REM ============================================================
set SERVERPATH=C:\FlorenceDedicated

echo.
echo [1/2] Derleniyor... (sunucu: %SERVERPATH%)
dotnet build "%~dp0src\PublicSkirmish.csproj" -c Release -p:BannerlordServerPath=%SERVERPATH%
if errorlevel 1 (
    echo.
    echo  DERLEME HATASI - yukaridaki hata ciktisini kopyala.
    pause
    exit /b 1
)

echo.
echo [2/2] SubModule.xml kopyalaniyor...
if not exist "%SERVERPATH%\Modules\PublicSkirmish" mkdir "%SERVERPATH%\Modules\PublicSkirmish"
copy /Y "%~dp0SubModule.xml" "%SERVERPATH%\Modules\PublicSkirmish\SubModule.xml" >nul

echo.
echo ============================================================
echo  TAMAM.
echo  DLL:    %SERVERPATH%\Modules\PublicSkirmish\bin\Win64_Shipping_Server\PublicSkirmish.dll
echo  Config: %SERVERPATH%\Modules\PublicSkirmish\fsk_config.json (ilk calismada olusur)
echo  Data:   %SERVERPATH%\Modules\PublicSkirmish\Data\
echo  Konsolda gormen gereken satir:  [FSK] PublicSkirmish v4.0.0.
echo ============================================================
pause
