# Katkı rehberi / Contributing

**[Türkçe](#türkçe)** | **[English](#english)**

## Türkçe

### Hata ve öneri

Önce açık issue'lara bak, aynısı yoksa uygun şablonla yeni bir tane aç. Log paylaşırken `BotToken`, sunucu IP'si ve oyuncu kimliklerini sil. Güvenlik açıklarını herkese açık issue yerine deponun **Security** sekmesinden bildir; orada bildirim seçeneği yoksa ayrıntı vermeden bir issue açıp iletişim iste.

### Derleme

Yalnızca .NET SDK (6 veya üzeri) gerekir, oyunun kurulu olması şart değil:

```powershell
dotnet build src\FlorenceSkirmishTR.csproj -c Release
```

Sunucun varsa yolunu ver; derleme DLL'i doğrudan `Modules\FlorenceSkirmishTR` klasörüne de kopyalar:

```powershell
dotnet build src\FlorenceSkirmishTR.csproj -c Release -p:BannerlordServerPath="C:\SunucuKlasoru"
```

| Dosya | Görevi |
|---|---|
| `src/SubModule.cs` | Giriş noktası ve konsol komutları |
| `src/MatchDirector.cs` | Maç fazları, kadro ve takım zorlama |
| `src/StatsMissionBehavior.cs` | İstatistik toplama |
| `src/BotLink.cs` | Botla HTTP köprüsü |
| `src/FlatAdapter.cs` | Bota giden JSON |
| `src/JsonStore.cs`, `src/StatModels.cs` | Diske kayıt ve veri modelleri |
| `src/ChatBehavior.cs`, `src/FlorenceConfig.cs` | Sohbet komutları ve yapılandırma |

### Pull request

1. Depoyu fork'la ve `main`'den bir branch aç (`fix/...`, `feat/...`, `docs/...`).
2. Her PR tek bir konuyu ele alsın.
3. CI yalnızca derlemeyi ve modül dosyalarını denetler; değişikliği gerçek bir sunucuda dene ve sunucu sürümünü PR'a yaz.
4. Bota giden JSON alanlarını değiştiriyorsan açıkça belirt, mevcut botları bozabilir.
5. Kullanıcıyı etkileyen değişiklikleri [CHANGELOG.md](CHANGELOG.md) dosyasına ekle.
6. TaleWorlds DLL'i, `bin/`, `obj/` veya `fsk_config.json` commit'leme.

Katkıların [MIT lisansı](LICENSE) ile yayımlanır.

## English

### Bugs and ideas

Check the open issues first, then open a new one with the matching template. Remove `BotToken`, server IPs and player IDs from any logs. Report vulnerabilities from the repository's **Security** tab instead of a public issue; if no reporting option is shown there, open an issue without details and ask for a contact.

### Building

You only need the .NET SDK (6 or newer); the game does not have to be installed:

```powershell
dotnet build src\FlorenceSkirmishTR.csproj -c Release
```

If you have a server, pass its path and the build also copies the DLL into `Modules\FlorenceSkirmishTR`:

```powershell
dotnet build src\FlorenceSkirmishTR.csproj -c Release -p:BannerlordServerPath="C:\ServerFolder"
```

| File | Purpose |
|---|---|
| `src/SubModule.cs` | Entry point and console commands |
| `src/MatchDirector.cs` | Match phases, roster and team enforcement |
| `src/StatsMissionBehavior.cs` | Statistics collection |
| `src/BotLink.cs` | HTTP bridge to the bot |
| `src/FlatAdapter.cs` | JSON sent to the bot |
| `src/JsonStore.cs`, `src/StatModels.cs` | Storage and data models |
| `src/ChatBehavior.cs`, `src/FlorenceConfig.cs` | Chat commands and configuration |

### Pull requests

1. Fork the repository and branch from `main` (`fix/...`, `feat/...`, `docs/...`).
2. Keep each PR to one topic.
3. CI only checks the build and the module files; try the change on a real server and mention the server version in the PR.
4. Call out any change to the JSON sent to the bot, since it can break existing bots.
5. Add user-facing changes to [CHANGELOG.md](CHANGELOG.md).
6. Do not commit TaleWorlds DLLs, `bin/`, `obj/` or `fsk_config.json`.

Contributions are released under the [MIT license](LICENSE).
