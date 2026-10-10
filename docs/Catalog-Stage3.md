# 3. Aşama — Gerçek CPU/GPU katalogları

Doğrulama tarihi: 10 Ekim 2026. Çalışma branch'i: `feature/backend`.

Mevcut `PcBenchmark` SQL Server veritabanında doğrulanan **2.573 kaydın yalnızca `IsPublished` alanı** güncellendi. İşlem Serializable transaction içinde, 500 kimliklik gruplarla ve CPU/GPU türü koşuluyla yapıldı. Yeni donanım, benchmark veya migration oluşturulmadı; teknik özellikler değiştirilmedi.

## Son veritabanı durumu

| Tür | Toplam Hardware | IsPublished=true | IsPublished=false |
|---|---:|---:|---:|
| CPU | 1.427 | 1.427 | 0 |
| GPU | 1.146 | 1.146 | 0 |
| RAM | 91 | 0 | 91 |
| SSD | 1.023 | 0 | 1.023 |
| HDD | 990 | 0 | 990 |
| USB | 612 | 0 | 612 |
| **Toplam** | **5.289** | **2.573** | **2.716** |

`BenchmarkResults` toplamı **5.289** olarak kaldı. Yayınlanan CPU/GPU kayıtlarının 2.573 benchmark sonucu katalog kartlarıyla tek tek eşleştirildi. Yayınlama sonrası ikinci salt okunur doğrulamada da 1.427 CPU ve 1.146 GPU uygun bulundu; reddedilen mevcut SQL kaydı ve inceleme kimliğiyle eşleşen yayınlanmış kayıt sayısı **0**.

`IsPublished=true`, katalogda kullanılmaya uygunluğu ifade eder. Kullanım izni doğrulanmamış **UserBenchmark içerikleri yalnızca Development ortamında görünür**. Production ve diğer ortamlarda aynı gerçek veritabanıyla CPU/GPU görünür kayıt sayısı **0**; bu içeriklerin detay ve dolu karşılaştırma adresleri 404 döndürür. Marka seçenekleri, popüler karşılaştırmalar ve sitemap üzerinden de açığa çıkmazlar. Development sayfaları `noindex,follow` üretir; bu kayıtlar Development sitemap'ine de alınmaz.

## Yayınlama öncesi ve sonrası veri kontrolleri

Mevcut CPU/GPU kayıtları, `C:\Users\egese\Downloads\CPU_UserBenchmarks.csv` ve `GPU_UserBenchmarks.csv` dosyaları doğrudan ve salt okunur açılarak yeniden doğrulandı. Dosyalar taşınmadı, kopyalanmadı veya değiştirilmedi.

- Marka/model boşluğu, kontrol karakterleri, yer tutucu model adları ve alan uzunlukları denetlendi.
- Slug biçimi ve bütün Hardware tablosundaki benzersizlik denetlendi.
- Her kayıt için CSV kimliği, kaynak ürün kimliği, marka/model, kaynak URL'si ve satır fingerprint'i karşılaştırıldı. Aynı kimlikte çelişen gözlemler kabul edilmedi.
- Hardware, external reference, benchmark source, metric kategorisi ve import batch kaynak ilişkileri doğrulandı.
- Benchmark değeri, Rank ve Samples gerçek CSV satırıyla karşılaştırıldı. Ölçüm tarihi olmayan verilerde `MeasuredAt=null`, metodolojisi doğrulanmamış verilerde `IsComparable=false` korundu.
- CSV'deki parça numarası normalize edilmiş ilişkili parça numarasıyla karşılaştırıldı. İnceleme kimlikleri yayınlama dışında tutuldu.

Kaynak URL'sinin CSV ile aynı olduğu ve import adaptörünün kabul ettiği kaynak biçimine uyduğu doğrulandı. Bu kontrol uzak sayfanın güncel erişilebilirliğini veya içeriğin kullanım iznini doğrulamaz. Kaynak puanına bilinmeyen birim, ölçüm tarihi veya FPS/Geekbench/Cinebench eşdeğerliği eklenmedi.

## Yayınlanmayan inceleme kayıtları

Mevcut SQL CPU/GPU adaylarından yeni reddedilen kayıt yoktur. Önceki import raporunda incelemeye ayrılan **41 GPU CSV satırı** bu aşamada yayınlanmadı ve Hardware kaydına zorla bağlanmadı. CPU için inceleme satırı yoktur. Aşağıdaki numaralar başlık dahil fiziksel CSV satırlarıdır:

| Gerekçe | Sayı | GPU_UserBenchmarks.csv satırları |
|---|---:|---|
| Bir parça numarasının farklı kaynak kimliklerinde bulunması | 8 | 22, 38, 244, 248, 650, 652, 928, 939 |
| Aynı kaynak kimliğinde birden çok veya eksik parça numarası; teknik varyantların eşdeğerliği belirsiz | 31 | 61, 62, 86, 87, 228, 229, 319, 320, 455, 456, 467, 468, 578, 579, 631, 632, 676, 677, 714, 715, 716, 717, 733, 734, 735, 761, 762, 796, 797, 936, 937 |
| Görünmez Unicode karakteri nedeniyle önceki aşamada belirlenen parça numarası çakışması | 2 | 160, 184 |

160/184 satırlarının oluşturduğu iki yeni kayıt önceki import aşamasında transaction ile kaldırılmıştı; bu aşamada silme yapılmadı. Diğer kategorilerin 2.716 SQL kaydı taslak olarak bırakıldı.

## Katalog ve detay davranışı

Mevcut `HardwareCatalog`, `HardwareController` ve Razor ekranları genişletildi. Yeni controller oluşturulmadı; CSS/JavaScript değiştirilmedi. Mevcut Bootstrap kart/form yapısına marka ve sıralama alanları, kaynak puanı ve sayfalama bağlantıları eklendi.

- Marka/model araması, parça numarası araması, marka filtresi ve A–Z/Z–A sıralama desteklenir.
- Varsayılan sayfa boyutu 24, üst sınır 100'dür. Aynı adlara sahip kayıtlarda Id ile kararlı sıralama yapılır. Sayfalama SQL tarafında uygulanır. CPU **60**, GPU **48** varsayılan sayfadır.
- Hatalı sayı/tür, geçersiz sayfa boyutu, negatif marka kimliği ve bilinmeyen sıralama 400 döndürür. Geçerli ancak sonuç aralığı dışındaki sayfa son sayfaya çekilir; boş sonuç mesajları TR/EN'dir.
- Sorgular `AsNoTracking` kullanır. Benchmark özetleri yalnızca o sayfadaki ürünler için toplu sorguyla alınır. Kullanıcı arama terimleri cache'i büyütmez; Development/public cache anahtarları ayrıdır.
- SQL Server'ın Türkçe collation'ında `intel` gibi küçük harfli aramalar da marka/modeli bulur.
- Kartlar kaynak adı/URL'si, puan, Rank ve Samples gösterir. Detaylarda mevcut teknik bilgiler gösterilir; CSV'de bulunmayan çekirdek, soket, VRAM ve hız bilgileri üretilmez.
- Detay başlığında marka modelin içinde zaten varsa marka tekrar edilmez. CSV ölçümünün bilinmeyen metodolojisi, senaryosu, tarihi ve birimi açıkça belirtilir; TR/EN metinleri kaynak dosyalarındadır.

Sayfalama için tam benzersiz sıralama ve sınırlı sonuç yükleme yaklaşımı [EF Core belgeleri](https://learn.microsoft.com/en-us/ef/core/performance/efficient-querying) ile uyumludur. Ortam kısıtı ASP.NET Core'un [Development ortamı denetimini](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/environments?view=aspnetcore-10.0) kullanır; ortam bilgisi yoksa UserBenchmark görünürlüğü kapalıdır.

## Gerçek SQL Server ve HTTP doğrulaması

User Secrets içindeki mevcut bağlantı kullanıldı; bağlantı bilgisi kaynak koda veya rapora yazılmadı. Geçici, dışarıya port açmayan ASP.NET test sunucuları gerçek SQL Server üzerinde Development ve Production olarak çalıştırıldı.

- 1.427 CPU ve 1.146 GPU'nun bütün katalog sayfaları servis üzerinden gezildi: eksik, yinelenen veya yanlış benchmark kartı **0**.
- Model araması, küçük harfli marka araması, marka filtresi, ters sıralama ve boş sonuç kontrolü geçti.
- TR/EN katalog ve son sayfa HTTP yanıtları başarılı; örnek CPU/GPU detaylarının model, kaynak puanı, URL ve robots metası doğrulandı.
- Gerçek CPU örneği: `cpu-intel-core-i9-14900ks`, puan 133, Rank 1, Samples 1.592.
- Gerçek GPU örneği: `gpu-amd-rx-7900-xtx`, puan 108, Rank 7, Samples 5.084.
- Production kontrolünde gerçek veritabanı bağlantısının kullanılabildiği ayrıca doğrulandı; boş sonuç görünürlük politikasından kaynaklanır. Detay/karşılaştırma/sitemap üzerinden kısıtın aşılmadığı kontrol edildi.

Yerel kanıt dosyaları `.gitignore` kapsamındadır:

- `import-output/catalog-stage3/inspect.sql-report.json`: işlem öncesi doğrulama.
- `import-output/catalog-stage3/publish.sql-report.json`: güncellenen sayı ve önceki IsPublished değerleri.
- `import-output/catalog-stage3/verify.sql-report.json`: işlem sonrası bütün adayların tekrar kontrolü.
- `import-output/catalog-stage3/http.sql-report.json`: gerçek SQL/HTTP kontrolleri; `AllChecksPassed=true`.

## Build ve testler

`dotnet build PcBenchmark.slnx`: **başarılı, 0 hata / 0 uyarı**.

`dotnet test PcBenchmark.Tests --logger "trx;LogFileName=catalog-stage3.trx"`: **70 başarılı, 0 başarısız, 0 atlanan**.

Yeni katalog testleri CPU/GPU sayıları, arama/marka filtreleme, sayfalama ve sıralama, yayınlanmamış ürünlerin gizlenmesi, benchmark ilişkileri, TR/EN, geçersiz filtreler, Production kaynak kısıtı, sitemap ve ortamlar arası cache izolasyonunu kapsar. TRX çıktısı: `PcBenchmark.Tests/TestResults/catalog-stage3.trx`.

EF Core `has-pending-model-changes` kontrolü model değişikliği bulmadı. Bu aşamada yeni migration gerekmedi; `InitialCreate` değiştirilmedi. Önceki CSV migration dosyaları korundu.

## Bu aşamada değiştirilen uygulama dosyaları

- Core: `Services/Contracts.cs`, `Services/HardwareContent.cs`.
- Infrastructure: `Services/HardwareCatalog.cs`, yeni `Services/CatalogVisibilityPolicy.cs`, `DependencyInjection.cs`; mevcut import servislerinde katalog cache anahtarlarının temizlenmesi.
- Web: `Controllers/HardwareController.cs`, `Models/PageModels.cs`, `Views/Hardware/Catalog.cshtml`, `Views/Hardware/Detail.cshtml`, üç `SharedResource` resx dosyası.
- Tests: yeni `CatalogTests.cs`, mevcut `CsvImportTests.cs` içinde Development görünürlük politikasına uyarlama.
- Rapor: `docs/Catalog-Stage3.md`.

Çalışma alanında önceki CSV aşamalarından kalan dosyalar da vardır. Bu rapordaki değişiklikler yalnızca üçüncü aşamayı tarif eder. Frontend arkadaşının branch'ine geçilmedi; commit/push yapılmadı. CSV ve geçici operasyon raporları Git'e eklenmedi.

## Yerel çalıştırma

```powershell
dotnet run --project PcBenchmark.Web --launch-profile https
```

Mevcut HTTPS profilinde `ASPNETCORE_ENVIRONMENT=Development` kullanılır. Adresler:

- `https://localhost:7009/tr/hardware/cpu`
- `https://localhost:7009/tr/hardware/gpu`
- `https://localhost:7009/en/hardware/cpu`
- `https://localhost:7009/en/hardware/gpu`
- `https://localhost:7009/tr/hardware/cpu?q=intel&page=2&pageSize=24&sort=za`
- `https://localhost:7009/tr/hardware/cpu/cpu-intel-core-i9-14900ks`
- `https://localhost:7009/tr/hardware/gpu/gpu-amd-rx-7900-xtx`

Doğrulama sunucuları işlem sonunda kapandı; yukarıdaki komut uygulamayı başlatır. UserBenchmark içeriklerinin Production görünürlüğü bu çalışma kapsamında açılmadı.
