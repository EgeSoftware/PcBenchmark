# PcBenchmark

ASP.NET Core MVC **.NET 10** ile hazırlanmış, Türkçe ve İngilizce destekli PC donanım karşılaştırma MVP’si. EF Core **10.0.12**, SQL Server, Razor Views, Bootstrap **5.3.8**, Bootstrap Icons **1.13.1** ve Vanilla JavaScript kullanır.

Ürün veya benchmark başlangıç verisi içermez. Veritabanı yapılandırılmadan derlenir ve açılır; veri bulunmayan alanlarda anlaşılır boş durumlar gösterir. Testlerde kullanılan sayılar ve ürünler yalnızca izole test verileridir, uygulamaya eklenmez.

## Çözüm yapısı

```text
PcBenchmark.slnx
Directory.Build.props                 Nullable, uyarıları hata sayma, deterministik build
global.json                           .NET 10 SDK seçimi
dotnet-tools.json                     Yerel dotnet-ef 10.0.12 aracı
PcBenchmark.Core/
  Models/Hardware.cs                  Donanım, marka, üretici, teknik özellikler
  Models/Benchmark.cs                 Kaynak, ölçüm, sonuç, popüler karşılaştırma
  Services/Contracts.cs               Katalog, import, karşılaştırma, uyumluluk sözleşmeleri
  Services/HardwareContent.cs         İçeriği olmayan ürünleri indekslemeden dışlama
PcBenchmark.Infrastructure/
  Data/PcBenchmarkDbContext.cs         EF ilişkileri, indeksler ve SQL kısıtları
  Services/HardwareCatalog.cs          AsNoTracking sorguları, sınırlı bellek önbelleği
  Services/BenchmarkImportService.cs   Doğrulanan ve atomik benchmark aktarımı
  DependencyInjection.cs              SQL Server ve servis kayıtları
  Migrations/                         InitialCreate + model snapshot
PcBenchmark.Web/
  Program.cs                          Middleware, DI, localization, güvenlik başlıkları
  Controllers/                        Ana sayfa, donanım, toplama, dil ve SEO uçları
  Data/DesignTimeDbContextFactory.cs   Bağlantısız migration üretimi, secrets/env okuma
  Services/SeoService.cs               Canonical, meta veriler ve indeksleme kararları
  Services/SpecificationRows.cs        Kültüre uygun teknik özellik sunumu
  Views/                              Razor şablonları ve ortak bileşenler
  Resources/SharedResource*.resx       Türkçe/İngilizce arayüz metinleri
  wwwroot/                            Yerel CSS, JS, ikonlar ve fontlar
PcBenchmark.Tests/                    xUnit servis ve HTTP entegrasyon testleri
outputs/                              Rehber, SQL, doğrulama raporu, görsel ve kaynak ZIP’i
```

Referanslar: **Web → Core + Infrastructure**, **Infrastructure → Core**, **Tests → Web**. Core, EF Core veya MVC’ye bağımlı değildir. Genel repository katmanı yoktur; uygulama işlemleri için belirli servis sözleşmeleri kullanılır.

## Hızlı çalıştırma

Gereksinimler: .NET 10 SDK; veri kullanmak için ayrıca erişilebilir SQL Server. Komutları solution’ın bulunduğu klasörde çalıştırın.

```powershell
dotnet tool restore
dotnet restore PcBenchmark.slnx
dotnet build PcBenchmark.slnx --no-restore
dotnet test PcBenchmark.Tests --no-restore
dotnet run --project PcBenchmark.Web --launch-profile http
```

Adresler: **http://localhost:5102/tr** ve **http://localhost:5102/en**. `/` varsayılan olarak Türkçe sayfaya yönlenir; kayıtlı dil tercihi varsa onu kullanır. `global.json`, yüklü .NET 10 SDK feature band’lerinden güncel olanı seçer.

HTTPS geliştirme profili:

```powershell
dotnet dev-certs https --trust
dotnet run --project PcBenchmark.Web --launch-profile https
```

HTTPS adresi: **https://localhost:7009/tr**. Uygulamada HTTPS yönlendirmesi ve Production ortamında HSTS bulunur. Yalnızca HTTP profiliyle geliştirme sırasında HTTPS portunun bulunamaması uyarısı görülebilir.

Yeniden build çalıştırmadan önce çalışan uygulamayı `Ctrl+C` ile durdurun; Windows çalışan DLL’lerin üzerine yazılmasını engelleyebilir.

## SQL Server yapılandırması

Bağlantı dizesi kaynak kodda veya appsettings dosyalarında bulunmaz. Development User Secrets kimliği Web projesinde hazırdır. Kendi gerçek bağlantı dizenizi girin; aşağıdaki yer tutucuyu olduğu gibi kullanmayın:

```powershell
dotnet user-secrets set 'ConnectionStrings:PcBenchmark' '<KENDİ_SQL_SERVER_BAĞLANTI_DİZENİZ>' --project PcBenchmark.Web
```

Alternatif olarak yapılandırmayı ortam değişkeni üzerinden sağlayabilirsiniz:

```powershell
$env:ConnectionStrings__PcBenchmark = '<KENDİ_SQL_SERVER_BAĞLANTI_DİZENİZ>'
```

SQL Server kimlik doğrulama yöntemini kendi sunucunuza göre belirleyin. Gerçek sunucu, kullanıcı veya parola tahmin edilmemiştir. SQL istemcisinin sertifika doğrulama varsayımları korunmuştur.

Bağlantı yoksa `EmptyHardwareCatalog` kullanılır. Yapılandırılmış SQL Server erişilemiyorsa katalog listelerinde geçici erişim mesajı, diğer beklenmeyen hatalarda güvenli hata sayfası gösterilir. Ayrıntılar sunucu loglarında kalır. Başlangıçta otomatik `EnsureCreated` veya `Migrate` çağrısı yapılmaz.

## Migration komutları

İlk migration zaten oluşturulmuştur; tekrar `InitialCreate` eklemeyin. Bağlantı dizesini ayarladıktan sonra:

```powershell
dotnet tool restore
dotnet ef database update --project PcBenchmark.Infrastructure --startup-project PcBenchmark.Web
```

Modeli değiştirdiğinizde:

```powershell
dotnet ef migrations add AciklayiciDegisiklikAdi --project PcBenchmark.Infrastructure --startup-project PcBenchmark.Web
dotnet ef migrations has-pending-model-changes --project PcBenchmark.Infrastructure --startup-project PcBenchmark.Web
dotnet ef migrations script --idempotent --project PcBenchmark.Infrastructure --startup-project PcBenchmark.Web --output outputs/migration.sql
```

Şema oluşturma ve SQL script üretme komutları bağlantı olmadan çalışır. `database update` gerçek bağlantı gerektirir. Design-time factory, appsettings, Development User Secrets ve ortam değişkenlerini okur. Production migration işlemlerinde `ASPNETCORE_ENVIRONMENT=Production` ayarlayın ve bağlantıyı güvenli ortam yapılandırmasından sağlayın.

`outputs/InitialCreate.sql`, mevcut migration’ın SQL Server için oluşturulmuş idempotent script’idir. Gerçek SQL Server’a uygulanması bu çalışma sırasında yapılmadı; bağlantı bilgisi sağlanmadı.

## Veri modeli ve yayınlama

- `Hardware`: tür, model, benzersiz slug, marka, üretici, yayın durumu ve güncelleme tarihi.
- CPU, GPU, RAM, SSD ve anakart için ayrı bire bir teknik özellik tabloları. Bilinmeyen değerler `null` olarak saklanır.
- `HardwareTranslation`: Türkçe/İngilizce doğrulanmış ürün açıklamaları. Açıklama yoksa uydurma metin yazılmaz.
- `BenchmarkSource`: incelenmiş kaynak adı ve referans adresi.
- `BenchmarkMetric`: ölçüm anahtarı, adı, türü, birimi, donanım türü ve yüksek/düşük değerin tercih yönü.
- `BenchmarkResult`: donanım, kaynak, ölçüm, değer, örneklem, senaryo, metodoloji sürümü, ölçüm ve güncelleme tarihleri.
- `PopularComparison`: gerçek verilere dayalı, editoryal olarak seçilen karşılaştırmalar. Uydurma ziyaret veya popülerlik sayısı üretilmez.

Slug’ları küçük harfli ASCII ve tireli, örneğin `marka-model-adi`, olarak tutun. Donanım türüne uygun özellik tablosunu kullanın. İncelenmiş metadata ve ölçümler eklendikten sonra `IsPublished` işaretlenir. Bu MVP’de yönetim paneli veya genel dosya yükleme uç noktası yoktur; ilk metadata yüklemesi güvenilir bir operatör aracıyla yapılmalıdır.

Veri indeksleri: benzersiz slug; donanım türü/yayın durumu/model; kaynak adı; ölçüm anahtarı; benzersiz ölçüm bileşimi; popüler karşılaştırma çiftleri. SQL kısıtları pozitif teknik özellikleri, negatif olmayan ölçümleri, pozitif örneklem sayısını ve farklı donanımlardan oluşan karşılaştırmaları korur.

## Benchmark aktarımını genişletme

`IBenchmarkImportReader`, CSV veya API verisini `BenchmarkImportRow` kayıtlarına dönüştüren adaptör sözleşmesidir. `SourceName` incelenmiş bir `BenchmarkSource` kaydına karşılık gelir; `ReadAsync(Stream, CancellationToken)` verileri asenkron akış olarak sunar. `IBenchmarkImportService.ImportAsync` bu adaptörü kullanır. Henüz gerçek CSV ayrıştırıcısı veya API bağlantısı kurulmadı.

Donanım slug’ı ve ölçüm anahtarı önceden kayıtlı olmalıdır. Servis bilinmeyen kaynak/donanım/ölçümü, donanım türü uyuşmazlığını, negatif değeri, sıfır örneklemi, gelecekteki tarihi ve aynı aktarım içindeki yinelenen ölçümleri reddeder. Parti sınırı 1.000 kayıttır. Veri tipi `decimal(18,4)` hassasiyetindedir. Aynı ölçüm anahtarıyla tekrar aktarım güncelleme yapar; farklı tarihler ayrı geçmiş ölçümleri olarak kalır. Tek `SaveChangesAsync` işleminde bütün parti atomik kaydedilir; başarılı aktarım kategori önbelleğini temizler.

Yeni kaynak eklerken yalnızca adaptör ve kaynağa özgü eşleme gerekir; domain ve web şablonlarını değiştirmek gerekmez. Kaynakların yeniden kullanım izinleri ve metodoloji eşlemesi operatör tarafından değerlendirilmelidir. Import servisi internete açık bir controller’a bağlanmamıştır.

Performans farkı sadece **aynı kaynak + ölçüm + senaryo + metodoloji** için hesaplanır. Her eşleşmenin en güncel ölçümü seçilir. Yüksek değer daha iyi ise `(ikinci / birinci - 1) × 100`; düşük değer daha iyi ise `(birinci / ikinci - 1) × 100` kullanılır. Sıfır paydalarda yüzde gösterilmez. Sonuç genel performans garantisi olarak sunulmaz.

## Sayfalar, dil ve tema

| Sayfa | Türkçe URL örneği |
| --- | --- |
| Ana sayfa | `/tr` |
| CPU / GPU karşılaştırma | `/tr/compare/cpu`, `/tr/compare/gpu` |
| Seçili karşılaştırma | `/tr/compare/cpu/{birinci-slug}/{ikinci-slug}` |
| Katalog arama | `/tr/hardware/cpu?q={arama}` |
| CPU / GPU detayı | `/tr/hardware/cpu/{slug}`, `/tr/hardware/gpu/{slug}` |
| RAM / SSD katalogları | `/tr/hardware/ram`, `/tr/hardware/ssd` |
| PC toplama | `/tr/pc-builder` |
| Veri yaklaşımı | `/tr/about` |

İngilizce URL’lerde `/en` kullanılır. Dil URL’den belirlenir; dil seçici anti-forgery korumalı POST ile tercihi cookie’de saklar. Yalnızca yerel dönüş adreslerine izin verilir. RESX dosyaları arayüzün bütün içerik metinlerini içerir. Sayısal değerler ve tarihler seçili kültüre göre biçimlenir.

Tema tercihi `localStorage` içinde korunur; depolama erişimi yoksa arayüz çalışmaya devam eder. Mobil menü, erişilebilir etiketler, klavye odakları, içerik atlama bağlantısı, responsive tablolar, loading ve boş durum bileşenleri bulunur. JavaScript devre dışı olsa da sunucu tarafındaki sayfalar ve formlar çalışır.

PC toplama ekranı CPU, GPU, RAM, SSD ve anakart seçimlerini alır. `ICompatibilityService` genişletme noktasıdır; başlangıç servisi yalnızca `NotEvaluated` döndürür. Soket uyumluluğu, güç bütçesi, darboğaz ve FPS hesabı henüz uygulanmamıştır.

## SEO ve Production ayarları

Gerçek alan adınızı yapılandırın:

```powershell
$env:Site__BaseUrl = 'https://<GERÇEK_ALAN_ADINIZ>'
$env:AllowedHosts = '<GERÇEK_ALAN_ADINIZ>'
$env:ASPNETCORE_ENVIRONMENT = 'Production'
```

`Site:BaseUrl` HTTPS origin’i olmalıdır; alt yol, kullanıcı bilgisi, query ve fragment içeremez. Ayar yoksa canonical üretilmez, sayfalar `noindex` olur ve robots tüm taramayı kapatır. Böylece yerel veya yanlış alan adındaki kurulum yanlışlıkla indekslenmez. Production secret’larını User Secrets veya kaynak kod yerine barındırma ortamının güvenli yapılandırmasından sağlayın.

Dinamik title/description, canonical, Open Graph, TR/EN hreflang, semantic HTML, breadcrumb ve uygun Product/BreadcrumbList JSON-LD bulunur. Boş karşılaştırma/kataloglar ve tamamlanmamış toplama arayüzü `noindex,follow` kullanır. Ölçümü veya en az bir dolu CPU/GPU özelliği bulunan yayınlanmış detaylar indekslenebilir. Sitemap ana sayfa, veri yaklaşımı ve bu ürün detaylarını listeler. MVP tek sitemap için 24.998 ürün sınırı uygular; iki dil ve dört sabit URL ile 50.000 URL sınırını aşmaz. Daha büyük katalog için sitemap index/partisyon eklenmelidir.

Endpoint’ler: `/robots.txt`, `/sitemap.xml`. Script ve stiller yerel dosyalardan sunulur; jQuery veya başka bir JavaScript framework’ü yüklenmez. CSP, nosniff ve Referrer-Policy başlıkları uygulanır. JSON-LD için istek bazlı nonce kullanılır. POST formları global anti-forgery filtresiyle korunur. İstemciye exception ayrıntısı gönderilmez; istek kimliğiyle güvenli hata sayfası gösterilir.

`DataProtection:KeyPath` isteğe bağlı kalıcı anahtar dizinidir. Windows üzerinde ayar kullanıldığında anahtarlar DPAPI ile korunur. Diğer barındırma ortamlarında ASP.NET Core Data Protection’ın ortamınıza uygun kalıcı/şifreli anahtar deposunu yapılandırın. Reverse proxy arkasında gerçek HTTPS şeması için yalnızca kendi güvenilir proxy adreslerinize ait forwarded headers yapılandırmasını ekleyin.

## Doğrulama

10 Ekim 2026 tarihinde .NET SDK **10.0.401** ile doğrulandı:

- `dotnet restore`: başarılı.
- `dotnet build`: 0 hata, 0 uyarı.
- xUnit: **27 test**, tamamı başarılı.
- InitialCreate migration ve idempotent SQL script üretimi: başarılı.
- `has-pending-model-changes`: model/migration farkı yok.
- Veritabanı olmadan HTTP sayfaları, Türkçe/İngilizce içerik, canonical/sitemap/noindex, 404, anti-forgery ve güvenli dil dönüşü test edildi.
- Import ekleme/güncelleme ve geçersiz partilerin reddi, izole SQLite test veritabanında test edildi. Uygulama sağlayıcısı SQL Server’dır.
- Gerçek veri içeren şablonlar yalnızca test fixture’larıyla doğrulandı; bu fixture’lar uygulamaya taşınmadı.
- Tarayıcıda koyu/açık tema, dil seçimi, mobil menü; 390 piksel mobil, 768 piksel tablet ve masaüstü görünümü kontrol edildi.
- Gerçek SQL Server bağlantısı veya migration uygulaması test edilmedi; bağlantı bilgisi sağlanmadı.

Bu çalışma ortamında kısıtlı dosya erişimi nedeniyle NuGet ve geçici dosyalar `work/` altında tutuldu; MSBuild tek düğüm ve paylaşımsız derleyici ile çalıştırıldı. Normal geliştirme makinesinde yukarıdaki standart komutlar yeterlidir. Benzer bir kısıtlı ortamda `NUGET_PACKAGES`, `NUGET_HTTP_CACHE_PATH`, `DOTNET_CLI_HOME`, `TEMP` ve `TMP` değişkenlerini yazılabilir dizinlere yönlendirip `-m:1 -p:UseSharedCompilation=false` kullanabilirsiniz.

Temel başvuru kaynakları: [ASP.NET Core 10 Localization](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/localization?view=aspnetcore-10.0), [EF Core design-time DbContext](https://learn.microsoft.com/ef/core/cli/dbcontext-creation).
