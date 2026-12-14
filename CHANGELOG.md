# Changelog

Biçim [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), sürümler [Semantic Versioning](https://semver.org/) esaslıdır.
The format follows Keep a Changelog and the project uses Semantic Versioning.

## [4.0.0] - 2026-12-14

### Changed
- **Modülün adı artık PublicSkirmish.** Sunucunun ve botun modül listesinde `FlorenceSkirmishTR` yerine `PublicSkirmish` yazılmalı; ikisi birlikte yüklenmemeli.
  (The module is now called PublicSkirmish. Update the module list of the server and the bot, and do not load both.)
- Ayarlar ve oyuncu istatistikleri ilk açılışta eski klasörden kopyalanır, eski dosyalar silinmez.
  (Settings and player statistics are copied from the old folder on first start.)
- `fsk.*` komutları, `FSK_*` değişkenleri ve botla paylaşılan JSON ile başlıklar değişmedi.
  (Commands, environment variables and the bot interface are unchanged.)

## [3.0.1] - 2026-12-14

### Fixed
- Maç bittiğinde son bölümün istatistikleri oyuncu profiline iki kez yazılmıyor. ([#2](https://github.com/zip1337/PublicSkirmish/issues/2))
  (The last part of a match is no longer added to player profiles twice.)
- Maç sonucu son setin puanını, öldürme matrisini ve kültür sonucunu içeriyor; MVP doğru hesaplanıyor. ([#3](https://github.com/zip1337/PublicSkirmish/issues/3))
  (The result now includes the score, kill matrix and culture result of the last set, which also corrects the MVP.)
- `SubModule.xml`, kod ve `build.bat` aynı sürümü ve dosya adını gösteriyor. ([#4](https://github.com/zip1337/PublicSkirmish/issues/4))
  (Version numbers and file names are consistent.)

### Changed
- `BotToken` boşsa açılışta uyarı gösteriliyor. ([#6](https://github.com/zip1337/PublicSkirmish/issues/6))
  (The server warns at startup when `BotToken` is empty.)
- Mod, oyun kurulu olmadan da derlenebiliyor.
  (The mod can be built without the game installed.)

### Added
- Her değişiklikte derleme ve modül denetimi, her sürümde hazır zip paketi.
  (Build and module checks for every change, and a prebuilt zip for every release.)
- Türkçe ve İngilizce README, katkı rehberi, MIT lisansı, issue ve PR şablonları, `.gitignore`.
  (Turkish and English README, contributing guide, MIT license, issue and PR templates, `.gitignore`.)

### Removed
- Derleme çıktıları (`src/bin`, `src/obj`) ve ana dizindeki yinelenen proje dosyası.
  (Build output and a duplicate project file.)
- `README_TR.md`; içeriği güncellenerek `README.md` dosyasına taşındı.
  (Its content was updated and moved to `README.md`.)

## 2026-08-07

### Added
- İlk kaynak kod (koddaki sürüm: v3.0.0): kadro kilidi, oyuncu doğrulama, 3+3 round ve Altın Vuruş formatı, istatistik toplama, bot köprüsü ve otomatik kurulum betiği.
  (Initial source code, v3.0.0 in code: roster lock, player verification, 3+3 round format with a Golden round, statistics, bot bridge and install script.)

[4.0.0]: https://github.com/zip1337/PublicSkirmish/releases/tag/v4.0.0
[3.0.1]: https://github.com/zip1337/PublicSkirmish/releases/tag/v3.0.1
