# SQL Server salt okunur bağlantı testi

Tarih: 10 Ekim 2026, Europe/Istanbul.

## Sonuç

Development User Secrets bağlantısı, normal Windows kullanıcısı `ege-pc\egese` bağlamında Microsoft.Data.SqlClient ile başarıyla açıldı. Hedef `localhost`, veritabanı `PcBenchmark`. Yapılandırmadan yüklenen bağlantı dizesi User Secrets değeriyle aynı; `Encrypt=False`, `TrustServerCertificate=True` ve `IntegratedSecurity=True` etkin. Bağlantı dizesinin tamamı rapora alınmadı.

| Kontrol | Sonuç |
|---|---|
| Microsoft.Data.SqlClient OpenAsync | Başarılı |
| `SELECT COUNT(*) FROM [dbo].[Hardware]` | 0 |
| `SELECT COUNT(*) FROM [dbo].[Brands]` | 0 |
| `__EFMigrationsHistory` InitialCreate kaydı | `20261009234940_InitialCreate` mevcut |
| Migration ProductVersion | `10.0.12` |
| DI üzerinden çözümlenen katalog | `PcBenchmark.Infrastructure.Services.HardwareCatalog` |
| EF Core sağlayıcısı | `Microsoft.EntityFrameworkCore.SqlServer` |

## HardwareCatalog doğrulaması

Uygulamanın gerçek `AddInfrastructure` kaydı kullanıldı. Yeni bir MemoryCache ve scope oluşturuldu; test fixture veya EmptyHardwareCatalog kullanılmadı.

`SearchAsync` Cpu, Gpu, Ram, Ssd ve Motherboard için çağrıldı. Her çağrı `Available` ve 0 öğe döndürdü. EF Core komut interceptor'ı her katalog çağrısında bir SELECT sorgusunun başarıyla tamamlandığını doğruladı. Dönen kimlik listeleri aynı veritabanına yapılan doğrudan EF Core sorgularıyla eşleşti.

Beş katalog sorgusu ve beş karşılaştırma sorgusu olmak üzere toplam **10 EF Core SELECT komutu** tamamlandı. ChangeTracker'da 0 entity vardı. Tablolar boş olduğundan mevcut donanım nesnelerinin materialize edilmesi doğrulanamadı; gerçek SQL Server üzerinde katalog sorgularının çalışması ve boş sonuç okuması doğrulandı.

## Sürüm, şifreleme ve Windows Authentication

- Sunucudan okunan sürüm: `17.0.1000.7`, RTM, Standard Developer Edition (64-bit). Bu sürüm SQL Server 2025 RTM'dir. [Microsoft sürüm bilgisi](https://learn.microsoft.com/en-us/sql/t-sql/functions/version-transact-sql-configuration-functions?view=sql-server-ver17)
- Kullanılan NuGet/ürün sürümü: Microsoft.Data.SqlClient **6.1.6**. AssemblyVersion **6.0.0.0**; bu, paket sürümünün 6.0.0 olduğu anlamına gelmez.
- EF Core **10.0.12**; .NET çalışma zamanı **10.0.12**.
- Başarılı oturumun ana bağlantısı: `Shared memory`, `encrypt_option=FALSE`, `auth_scheme=NTLM`. DMV aynı session_id için iki ek `Session` satırı da döndürdü; onların şifreleme ve kimlik doğrulama değerleri aynıydı.
- Varsayılan MSSQLSERVER instance kayıt defteri: `ForceEncryption=0`; `ForceStrictEncryption` değeri bulunmadı; açıkça atanmış Certificate değeri boş. TCP ve Named Pipes kapalı, Shared Memory açık. SQL Server hizmet hesabı `NT Service\MSSQLSERVER`.
- SQL Server `IsIntegratedSecurityOnly=1`: yalnızca Windows Authentication modu.
- SCHANNEL TLS 1.2 Client ayarı `Enabled=1`, `DisabledByDefault=0`. Başarılı bağlantı Shared Memory üzerinden gerçekleştiği için bu test TCP/TLS sürüm veya cipher uyumluluğunu ayrıca doğrulamaz. Mevcut bağlantıda TLS uyumsuzluğu veya sertifika hatası görülmedi.
- `Encrypt=False`, sunucu zorunlu şifreleme uygularsa bunu geçersiz kılmaz. Bu instance için ForceEncryption kapalı ve oturum şifrelemesi FALSE gözlendi. [Microsoft şifreleme davranışı](https://learn.microsoft.com/en-us/sql/connect/ado-net/encryption-and-certificate-validation?view=sql-server-ver17)

İlk deneme geçici `ege-pc\codexsandboxoffline` hesabı altında çalıştı ve şu hatayla kesildi: **“Hedef asıl adı yanlış. SSPI bağlamı üretilemiyor.”** SqlException Number=0, State=0, Class=11, HResult=0x80131904. Bu bağlamda katalog Unavailable döndü ve hiçbir SQL komutu tamamlanmadı.

Aynı test aracı, aynı bağlantı dizesi ve aynı istemci sürümü normal `ege-pc\egese` Windows kullanıcı bağlamında başarılı oldu. Bu karşılaştırma, ilk hatanın testin Windows kimlik/SSPI bağlamına bağlı olduğunu gösteriyor; kalıcı bir SPN bozukluğu tespit edilmiş değildir. SSPI hatası Windows Authentication ile ilgilidir; Microsoft bunun Kerberos/SPN ve NTLM geçişi gibi nedenlerini ayrı inceler. [Microsoft SSPI tanı belgesi](https://learn.microsoft.com/en-us/troubleshoot/sql/database-engine/connect/cannot-generate-sspi-context-error)

## İşlem sınırları

Migration çalıştırılmadı; veritabanı, tablo veya başlangıç verisi oluşturulmadı. SQL Server güvenlik, şifreleme, protokol veya kullanıcı izinleri değiştirilmedi. Veritabanında yalnızca SELECT sorguları çalıştırıldı. User Secrets değiştirilmedi.

Test aracı: `outputs/sql-readonly-probe/SqlReadOnlyProbe.csproj`. Yeniden çalıştırma:

```powershell
dotnet run --project outputs/sql-readonly-probe/SqlReadOnlyProbe.csproj --no-build --no-restore --verbosity quiet
```

Windows Authentication için komutun normal Windows kullanıcı bağlamında çalışması gerekir; sandbox hesabındaki sonuç aynı kimlik doğrulama koşullarını temsil etmez.
