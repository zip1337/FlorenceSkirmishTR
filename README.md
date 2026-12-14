# PublicSkirmish

[![CI](https://github.com/zip1337/PublicSkirmish/actions/workflows/ci.yml/badge.svg)](https://github.com/zip1337/PublicSkirmish/actions/workflows/ci.yml)
![License](https://img.shields.io/badge/license-MIT-blue.svg)
![.NET](https://img.shields.io/badge/.NET-6.0-512BD4.svg)
![Game](https://img.shields.io/badge/Bannerlord-Dedicated%20Server-8B0000.svg)

Skirmish matchmaking and per-player statistics for Mount & Blade II: Bannerlord dedicated servers, controlled by a bot.

It has run on live community servers with a pool of about 200 players, tracking statistics separately for each of them.

**[English](#english)** | **[Türkçe](#türkçe)**

---

## English

### What is it?

A server-side Skirmish matchmaking and statistics mod for Mount & Blade II: Bannerlord dedicated servers. It receives a match roster from an external bot (a Discord bot, for example), verifies players and puts them on their teams, runs the match, collects detailed statistics and sends the result back to the bot.

> The bot is **not** part of this repository. To use the mod with your own bot, implement the [HTTP interface](#http-interface) below. Without a roster, the mod only collects statistics.

### Features

- **Roster lock:** only rostered players who verify with their code can play; everyone else stays in spectator.
- **Match format:** 3 rounds, culture swap, 3 rounds. A tie is settled by a single "Golden" round.
- **Detailed statistics:** kills, deaths and damage by weapon type, plus assists, team damage, headshots, accuracy, kicks, chain kills, ledge kills and more.
- **Live feed:** the score and player table are sent to the bot every 12 seconds by default.
- **Persistent records:** matches and player profiles are written to disk as JSON.
- **Multiple lobbies:** several servers can share one module folder through environment variables.

### Requirements

- Windows and the Mount & Blade II: Bannerlord Dedicated Server
- .NET 6 SDK or newer, to build from source
- A bot that implements the HTTP interface, for match management

TaleWorlds DLLs are not included; the build reads them from your own server installation or, without one, from the [BUTR reference packages](https://github.com/BUTR/Bannerlord.ReferenceAssemblies). The mod is checked by building it against the 1.4.8 and 1.5.7 APIs.

### Installation

**Prebuilt:** download the zip from [Releases](https://github.com/zip1337/PublicSkirmish/releases) and copy the `PublicSkirmish` folder into the `Modules` folder of your server.

**Automatic (from source):** finds the server, installs the .NET 6 SDK to `C:\dotnet6` if needed, builds the mod and writes the configuration. It also adds five sample lobby files to `Modules\Native` if they do not exist.

```powershell
.\otomatikkur.bat "C:\ServerFolder"
```

**Manual:** set `SERVERPATH` in `build.bat` to your server path and run it.

Add the mod to the module list when you start the server:

```
_MODULES_*Native*Multiplayer*PublicSkirmish*_MODULES_
```

The console should show `PublicSkirmish v4.0.0` and `Bot köprüsü dinliyor` (the bot bridge is listening).

### Configuration

`Modules/PublicSkirmish/fsk_config.json` is created on first run.

| Setting | Default | Description |
|---|---|---|
| `BotBaseUrl` | `http://127.0.0.1:8799` | Address of the bot |
| `BotToken` | empty | Key shared with the bot. **Always set it:** requests are not authenticated while it is empty |
| `LobbyId`, `LobbyName` | `silent`, `FLRC Skirmish Silent` | Lobby id and name |
| `ListenPort` | `8787` | Port the mod listens on (`127.0.0.1` only) |
| `RoundsPerSet` | `3` | Rounds per set |
| `GoldenCulture` | `vlandia` | Culture used in the Golden round |
| `LiveIntervalSeconds` | `12` | Live feed interval |
| `AssistWindowSeconds`, `MinAssistDamage` | `10`, `25` | Assist conditions |

Use the `FSK_PORT`, `FSK_LOBBY` and `FSK_LOBBY_NAME` environment variables to override values per lobby. Lobbies on the same machine need different ports. Do not share `fsk_config.json`; it contains your key.

### Usage

| Command | Where | Action |
|---|---|---|
| `!dogrula CODE` or `!verify CODE` | In-game chat | Links the player to the roster |
| `!skor` | In-game chat | Shows the match score |
| `fsk.status` | Server console | Mod and match status |
| `fsk.force_end` | Server console | Force-ends the match |
| `fsk.ab <message>` | Server console | Broadcasts a message |
| `fsk.reload_config` | Server console | Reloads the configuration |

Records are stored in `Modules/PublicSkirmish/Data/`: `matches/` holds matches, `players/` holds player profiles and `active_match.json` holds the state of the current match. In-game messages are in Turkish.

### HTTP interface

Requests to the mod (`http://127.0.0.1:<ListenPort>`). `POST` requests need an `Authorization: Bearer <BotToken>` or `x-florence-token` header.

| Request | Action |
|---|---|
| `GET /health` | Version, lobby, phase and score |
| `POST /match` | Locks the roster |
| `POST /match/end` | Ends the match |

```json
{
  "gameId": 1,
  "map": "mp_skirmish_map_002f",
  "cultureA": "vlandia",
  "cultureB": "battania",
  "teamNameA": "Team A",
  "teamNameB": "Team B",
  "players": [
    { "discordId": "0", "displayName": "Oyuncu", "team": "A", "class": "infantry", "verifyCode": "ABC123" }
  ]
}
```

The mod sends these to the bot, with an `x-florence-token` header: `POST /link` (verified player), `POST /stats` (live state), `POST /match-result` (final result).

### Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

### License

[MIT](LICENSE). This is an unofficial mod, not affiliated with TaleWorlds Entertainment. Mount & Blade II: Bannerlord belongs to TaleWorlds Entertainment.

---

## Türkçe

### Ne işe yarar?

Mount & Blade II: Bannerlord dedicated server'ları için, sunucu tarafında çalışan bir Skirmish eşleştirme ve istatistik modu. Dışarıdaki bir bottan (örneğin bir Discord botu) maç kadrosunu alır, oyuncuları doğrulayıp takımlarına yerleştirir, maçı yönetir, ayrıntılı istatistik toplar ve sonucu bota geri gönderir.

> Bot bu depoda **yoktur**. Modu kendi botunla kullanmak için aşağıdaki [HTTP arayüzünü](#http-arayüzü) uygulaman gerekir. Kadro gönderilmezse mod yalnızca istatistik toplar.

### Özellikler

- **Kadro kilidi:** yalnızca kadrodaki ve kodla doğrulanan oyuncular oynar, diğerleri izleyicide kalır.
- **Maç formatı:** 3 round, kültür değişimi, 3 round. Eşitlikte tek roundluk "Altın Vuruş".
- **Ayrıntılı istatistik:** silah türüne göre öldürme, ölüm ve hasar; asist, takım hasarı, kafadan vuruş, isabet, tekme, zincir öldürme, uçurumdan düşürme ve daha fazlası.
- **Canlı yayın:** skor ve oyuncu tablosu varsayılan olarak 12 saniyede bir bota gönderilir.
- **Kalıcı kayıt:** maçlar ve oyuncu profilleri JSON olarak diske yazılır.
- **Çoklu lobi:** aynı modül klasörü, ortam değişkenleriyle birden fazla sunucuda kullanılabilir.

### Gereksinimler

- Windows ve Mount & Blade II: Bannerlord Dedicated Server
- Kaynaktan derlemek için .NET 6 SDK veya üzeri
- Maç yönetimi için HTTP arayüzünü uygulayan bir bot

TaleWorlds DLL'leri bu depoda yer almaz; derleme sırasında kendi sunucu kurulumundan, yoksa [BUTR referans paketlerinden](https://github.com/BUTR/Bannerlord.ReferenceAssemblies) okunur. Mod, 1.4.8 ve 1.5.7 sürümlerinin API'siyle derlenerek denetlenir.

### Kurulum

**Hazır paket:** [Releases](https://github.com/zip1337/PublicSkirmish/releases) sayfasından zip dosyasını indir ve içindeki `PublicSkirmish` klasörünü sunucunun `Modules` klasörüne kopyala.

**Otomatik (kaynaktan):** Sunucuyu bulur, gerekirse .NET 6 SDK'yı `C:\dotnet6` klasörüne kurar, modu derler ve yapılandırmayı yazar. Ayrıca `Modules\Native` içine, yoksa, beş örnek lobi dosyası ekler.

```powershell
.\otomatikkur.bat "C:\SunucuKlasoru"
```

**Elle:** `build.bat` içindeki `SERVERPATH` değerini kendi sunucu yolunla değiştirip çalıştır.

Sunucuyu başlatırken modül listesine modu ekle:

```
_MODULES_*Native*Multiplayer*PublicSkirmish*_MODULES_
```

Konsolda `PublicSkirmish v4.0.0` ve `Bot köprüsü dinliyor` satırlarını görmelisin.

### Yapılandırma

`Modules/PublicSkirmish/fsk_config.json` ilk çalıştırmada oluşur.

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `BotBaseUrl` | `http://127.0.0.1:8799` | Botun adresi |
| `BotToken` | boş | Botla paylaşılan anahtar. **Mutlaka doldur:** boşken istekler doğrulanmaz |
| `LobbyId`, `LobbyName` | `silent`, `FLRC Skirmish Silent` | Lobi kimliği ve adı |
| `ListenPort` | `8787` | Modun dinlediği port (yalnızca `127.0.0.1`) |
| `RoundsPerSet` | `3` | Set başına round |
| `GoldenCulture` | `vlandia` | Altın Vuruş kültürü |
| `LiveIntervalSeconds` | `12` | Canlı yayın aralığı |
| `AssistWindowSeconds`, `MinAssistDamage` | `10`, `25` | Asist koşulları |

Her lobi için farklı değer vermek üzere `FSK_PORT`, `FSK_LOBBY` ve `FSK_LOBBY_NAME` ortam değişkenlerini kullan. Aynı makinedeki her lobinin portu farklı olmalıdır. `fsk_config.json` dosyasını paylaşma, içinde anahtarın bulunur.

### Kullanım

| Komut | Nerede | İşlev |
|---|---|---|
| `!dogrula KOD` veya `!verify KOD` | Oyun içi sohbet | Oyuncuyu kadroya bağlar |
| `!skor` | Oyun içi sohbet | Maçın skorunu gösterir |
| `fsk.status` | Sunucu konsolu | Mod ve maç durumu |
| `fsk.force_end` | Sunucu konsolu | Maçı zorla bitirir |
| `fsk.ab <mesaj>` | Sunucu konsolu | Herkese duyuru |
| `fsk.reload_config` | Sunucu konsolu | Yapılandırmayı yeniden okur |

Kayıtlar `Modules/PublicSkirmish/Data/` altındadır: `matches/` maçları, `players/` oyuncu profillerini, `active_match.json` ise süren maçın durumunu tutar.

### HTTP arayüzü

Moda gelen istekler (`http://127.0.0.1:<ListenPort>`). `POST` isteklerinde `Authorization: Bearer <BotToken>` veya `x-florence-token` başlığı gerekir.

| İstek | İşlev |
|---|---|
| `GET /health` | Sürüm, lobi, faz ve skor |
| `POST /match` | Kadroyu kilitler ([JSON örneği](#http-interface)) |
| `POST /match/end` | Maçı bitirir |

Modun bota gönderdikleri (`x-florence-token` başlığıyla): `POST /link` (doğrulanan oyuncu), `POST /stats` (canlı durum), `POST /match-result` (maç sonucu).

### Katkı

[CONTRIBUTING.md](CONTRIBUTING.md) dosyasına bak.

### Lisans

[MIT](LICENSE). Bu, TaleWorlds Entertainment ile bağlantısı olmayan, resmî olmayan bir moddur. Mount & Blade II: Bannerlord, TaleWorlds Entertainment'a aittir.
