# FlorenceSkirmishTR v3.0.0
### zip1337 tarafından özenle hazırlandı

Kingdom of Florence MM sistemi — sunucu tarafı. İstatistik toplama (bannerlord.gg
kapsamı), bot köprüsü, roster kilidi, !dogrula, otomatik takım zorlama,
3+swap+3 format, Altın Vuruş, canlı skor yayını. Tek klasör, tek config, tek DLL.

## Kurulum
1. build.bat çalıştır (.NET 6 SDK gerekli; sunucu yolu farklıysa bat'ın başındaki SERVERPATH'i değiştir)
2. fsk_config.json'da BotToken'ı gameServers.json ile aynı yap
3. DS başlatmasına ENV ekle (lobi başına FARKLI port ZORUNLU):
   FSK_PORT=8787  FSK_LOBBY=silent  FSK_LOBBY_NAME="FLRC Skirmish Silent"
4. Modül listesi: _MODULES_*Native*Multiplayer*FlorenceSkirmishTR*_MODULES_
   (eski FlorenceStatistics listeden ÇIKAR)
5. Konsolda ara: "FlorenceSkirmishTR v3.0.0" banner'ı + "Bot köprüsü dinliyor"

## Akış
Bot /match POST'lar (roster+kod+harita+kültür) → mod haritayı kilitler →
oyuncu !dogrula KOD → /link → takımına zorla taşınır → Set1 (3 round) →
kültür swap → Set2 (3 round) → 3-3 ise Altın Vuruş (vlandia-vlandia, piyade,
1 round) → kazanan + tüm istatistik /match-result ile bota → MMR otomatik.
Her 12 sn /stats canlı yayını. Roster dışı herkes spectator.

## Konsol komutları
fsk.status · fsk.force_end · fsk.ab <mesaj> · fsk.reload_config
Oyun içi: !dogrula KOD · !skor

## Veri (site fazı buradan beslenecek)
Modules/FlorenceSkirmishTR/Data/
  matches/game_<id>.json   → maç sayfası verisi
  players/<playerId>.json  → profil sayfası verisi (kümülatif)
  active_match.json        → crash-recovery state

## Derleme hatası çıkarsa
API sürüm oynaklığı 3 noktada izole (RISKLER_TR.md §8). Hata çıktısını aynen yapıştır.
