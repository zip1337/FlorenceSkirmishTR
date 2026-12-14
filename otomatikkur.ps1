param(
    [string]$ServerPath = "",
    [string]$BotToken = ""
)
$ErrorActionPreference = "Continue"
function Say($t, $c = "Gray") { Write-Host $t -ForegroundColor $c }

Say "=============================================================" Cyan
Say "  PublicSkirmish v4 - OTOMATIK KURULUM (mod tarafi)" Cyan
Say "  zip1337 tarafindan ozenle hazirlandi" DarkCyan
Say "=============================================================" Cyan

# ---------- [1/7] Sunucu yolu ----------
Say "`n[1/7] Sunucu yolu araniyor..." Yellow
function Test-ServerRoot([string]$p) {
    if ([string]::IsNullOrWhiteSpace($p)) { return $false }
    $bin = $p.TrimEnd('\') + '\bin\Win64_Shipping_Server\'
    return ([System.IO.File]::Exists($bin + 'DedicatedCustomServer.Starter.exe')) -or
           ([System.IO.File]::Exists($bin + 'TaleWorlds.MountAndBlade.dll'))
}
if (-not (Test-ServerRoot $ServerPath)) {
    $adaylar = @(
        "C:\FlorenceDedicated", "C:\FlorenceDS", "C:\BannerlordServer",
        "C:\steamcmd\steamapps\common\Mount & Blade II Dedicated Server",
        "C:\SteamCMD\steamapps\common\Mount & Blade II Dedicated Server",
        "D:\steamcmd\steamapps\common\Mount & Blade II Dedicated Server",
        "C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Dedicated Server"
    )
    foreach ($cand in $adaylar) { if (Test-ServerRoot $cand) { $ServerPath = $cand; break } }
}
if (-not (Test-ServerRoot $ServerPath)) {
    Say "  Bilinen konumlarda yok - diskler taraniyor (1-2 dk surebilir)..." Yellow
    $hit = Get-PSDrive -PSProvider FileSystem | Where-Object { $_.Free -ne $null } | ForEach-Object {
        Get-ChildItem $_.Root -Recurse -Filter "DedicatedCustomServer.Starter.exe" -ErrorAction SilentlyContinue -Force |
            Select-Object -First 1
    } | Select-Object -First 1
    if ($hit) { $ServerPath = (Get-Item $hit.FullName).Directory.Parent.Parent.FullName }
}
if (-not (Test-ServerRoot $ServerPath)) {
    Say "  Otomatik bulunamadi." Red
    $manuel = Read-Host "  Sunucu klasoru yolunu yapistir (bos = cik)"
    if ($manuel) { $manuel = $manuel.Trim('"') }
    if ($manuel -and (Test-ServerRoot $manuel)) { $ServerPath = $manuel }
}
if (-not (Test-ServerRoot $ServerPath)) {
    Say "" 
    Say "  HATA: Bannerlord Dedicated Server bu makinede YOK." Red
    Say "  Eski temizlikte silindiyse SteamCMD ile kur (~4-5 GB):" Yellow
    Say "    1) https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip indir -> C:\steamcmd icine ac" Gray
    Say "    2) cmd:  C:\steamcmd\steamcmd.exe +force_install_dir C:\FlorenceDedicated +login anonymous +app_update 1863440 validate +quit" Gray
    Say "    3) Bitince otomatikkur.bat'i tekrar calistir (C:\FlorenceDedicated'i kendisi bulur)." Gray
    exit 1
}
Say "  OK: $ServerPath" Green
if ($ServerPath -like "*steamapps*") {
    Say "" 
    Say "  !!! UYARI: Sunucu STEAMAPPS icinde. Steam acikken /playerhosteddedicatedserver" Red
    Say "  !!! inject edilir ve MOD YUKLENMEZ (eski bilinen dusman)." Red
    Say "  !!! Kalici cozum: robocopy ile C:\FlorenceDedicated'a tasi, dsPath'i guncelle," Red
    Say "  !!! sunucular calisirken Steam KAPALI tut." Red
}

# ---------- [2/7] .NET 6 SDK ----------
Say "`n[2/7] .NET 6 SDK kontrol..." Yellow
$dotnet = "dotnet"
$has6 = $false
try { $has6 = ((& dotnet --list-sdks 2>$null) | Where-Object { $_ -like "6.*" }).Count -gt 0 } catch { }
if (-not $has6) {
    Say "  SDK yok - resmi script ile kuruluyor..." Yellow
    $inst = "$env:TEMP\dotnet-install.ps1"
    try {
        Invoke-WebRequest -Uri "https://dot.net/v1/dotnet-install.ps1" -OutFile $inst -UseBasicParsing
        & powershell -NoProfile -ExecutionPolicy Bypass -File $inst -Channel 6.0 -InstallDir "C:\dotnet6"
        $dotnet = "C:\dotnet6\dotnet.exe"
        if (-not (Test-Path $dotnet)) { throw "kurulum dogrulanamadi" }
        Say "  OK: C:\dotnet6" Green
    } catch {
        Say "  HATA: SDK kurulamadi ($($_.Exception.Message))" Red
        Say "  Elle kur: https://dotnet.microsoft.com/download/dotnet/6.0 (SDK) ve tekrar calistir." Red
        exit 1
    }
} else { Say "  OK: mevcut" Green }

# ---------- [3/7] Derleme ----------
Say "`n[3/7] Mod derleniyor..." Yellow
& $dotnet build "$PSScriptRoot\src\PublicSkirmish.csproj" -c Release -p:BannerlordServerPath=$ServerPath
if ($LASTEXITCODE -ne 0) {
    Say "`n  DERLEME HATASI - ciktiyi OLDUGU GIBI kopyala; tek dosyalik duzeltmedir." Red
    exit 1
}

# ---------- [4/7] Modul dosyalari ----------
Say "`n[4/7] Modul dosyalari..." Yellow
$modDir = "$ServerPath\Modules\PublicSkirmish"
New-Item -ItemType Directory -Force -Path $modDir | Out-Null
Copy-Item "$PSScriptRoot\SubModule.xml" "$modDir\SubModule.xml" -Force
$dll = "$modDir\bin\Win64_Shipping_Server\PublicSkirmish.dll"
if (-not (Test-Path $dll)) { Say "  HATA: DLL yok: $dll" Red; exit 1 }
$hash = (Get-FileHash $dll -Algorithm SHA256).Hash.Substring(0, 12)
Say ("  OK: DLL {0} byte  sha={1}..." -f (Get-Item $dll).Length, $hash) Green
$dllC = "$modDir\bin\Win64_Shipping_Client\PublicSkirmish.dll"
if (Test-Path $dllC) { Say "  OK: Client kopyasi da var (playerhosted zirhi)" Green }
else { Say "  UYARI: Client kopyasi yok - csproj eski olabilir" Yellow }

# ---------- [5/7] fsk_config.json ----------
Say "`n[5/7] Config..." Yellow
$cfgPath = "$modDir\fsk_config.json"
$oldModDir = "$ServerPath\Modules\FlorenceSkirmishTR"
if (-not (Test-Path $cfgPath) -and (Test-Path "$oldModDir\fsk_config.json")) {
    Copy-Item "$oldModDir\fsk_config.json" $cfgPath
    Say "  Eski FlorenceSkirmishTR ayarlari alindi." Green
}
$cfg = if (Test-Path $cfgPath) { Get-Content $cfgPath -Raw | ConvertFrom-Json } else { $null }
if (-not $BotToken) {
    if ($cfg -and $cfg.BotToken) { $BotToken = $cfg.BotToken; Say "  Mevcut token korunuyor." Gray }
    else { $BotToken = Read-Host "  Bot API token (gameServers.json authToken ile AYNI)" }
}
$out = [ordered]@{}
if ($cfg) { foreach ($p in $cfg.PSObject.Properties) { $out[$p.Name] = $p.Value } }
if (-not $out["BotBaseUrl"]) { $out["BotBaseUrl"] = "http://127.0.0.1:8799" }
$out["BotToken"] = $BotToken
($out | ConvertTo-Json -Depth 5) | Set-Content -Path $cfgPath -Encoding UTF8
Say "  OK: $cfgPath" Green

# ---------- [6/7] Native lobi configleri (resmi konum!) ----------
Say "`n[6/7] Modules\Native lobi configleri..." Yellow
$nativeDir = "$ServerPath\Modules\Native"
$lobiler = @(
    @{ id = "silent"; ad = "Silent" }, @{ id = "echo"; ad = "Echo" },
    @{ id = "iron"; ad = "Iron" }, @{ id = "ember"; ad = "Ember" }, @{ id = "frost"; ad = "Frost" }
)
foreach ($l in $lobiler) {
    $f = Join-Path $nativeDir ("flrc_" + $l.id + ".txt")
    if (Test-Path $f) { Say ("  var, dokunulmadi: flrc_" + $l.id + ".txt") Gray; continue }
    @(
        ("ServerName [FLRC] " + $l.ad + " | Skirmish MM | Kingdom of Florence | discord.gg/florence"),
        "WelcomeMessage PublicSkirmish MM sunucusu - zip1337. Maca girmek icin: !dogrula KOD",
        "GameType Skirmish",
        "CultureTeam1 vlandia",
        "CultureTeam2 battania",
        "Map mp_skirmish_map_002f",
        "RoundLimit 3",
        "start_game_and_mission"
    ) | Set-Content -Path $f -Encoding ASCII
    Say ("  yazildi: flrc_" + $l.id + ".txt") Green
}

# ---------- [7/7] Son kontrol + yol haritasi ----------
Say "`n[7/7] Son kontrol..." Yellow
if (Test-Path $oldModDir) {
    Say "  ONEMLI: Modulun adi degisti. Sunucunun ve botun modul listesinde FlorenceSkirmishTR yerine PublicSkirmish yaz; ikisini birlikte yukleme." Yellow
    Say "  Oyuncu istatistikleri ilk acilista yeni klasore kopyalanir. Eski klasoru kontrol etmeden silme." Yellow
}
if (Test-Path "$ServerPath\Modules\FlorenceStatistics") {
    Say "  BILGI: Eski Modules\FlorenceStatistics klasoru duruyor. Bot artik modul listesini kendi gecirdigi icin YUKLENMEZ; istersen sonra sil." DarkYellow
}
Say "`nBITTI. LAUNCHER YOK - DS'leri artik BOT acar. SIRA:" Cyan
Say "  1) 2_BOT icindeki 4 js dosyasini bot klasorune kopyala (skirmish, gameServer, mmrEngine, liveScore)" Gray
Say "  2) gameServers.ornek.json'u gameServers.json yap; 3 degeri doldur:" Gray
Say "       authToken (yeni uret) | dsPath ($ServerPath) | dsAuthToken (Bannerlord token)" Yellow
Say "  3) Firewall: UDP 7240-7244 acik olsun (5 lobi)" Gray
Say "  4) Botu ac: node index.js  ->  bot bos lobi gorunce DS'i KENDISI spawn eder" Gray
Say "  5) Discord'da /denememaci -> Kodumu Goster butonundan kod -> oyunda !dogrula KOD" Gray
Say "`n  DS loglari: C:\FlorenceLogs\ds_<lobi>.log  (cokuste ILK bakilacak yer)" DarkGray
