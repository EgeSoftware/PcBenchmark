# PcBenchmark — 2. Aşama CSV import raporu

> Bu dosya altyapı hazırlama aşamasının tarihsel raporudur. 10 Ekim 2026'da kullanıcı onayıyla migration ve gerçek aktarım tamamlandı. Güncel SQL Server sonucu ve Unicode parça numarası düzeltmesi için [gerçek aktarım raporunu](CsvImport-SqlServer-Result.md) okuyun.

10 Ekim 2026. Çalışma branch'i: `feature/backend`. Başlangıç çalışma ağacı temizdi; branch mevcut `Ege` kodundan oluşturuldu. Commit ve push yapılmadı.

## Gerçek dosyalar ve Dry Run

Dosyalar doğrudan `C:\Users\egese\Downloads\` içinden, salt okunur açıldı. Taşınmadı, kopyalanmadı veya değiştirilmedi. Uygulama için sahte veri üretilmedi. Başlık satırları veri sayısına dahil değildir.

| Dosya | Veri satırı | Benzersiz kaynak kimliği adayı | Yeni Hardware | İnceleme satırı | Geçersiz | Tam tekrar |
|---|---:|---:|---:|---:|---:|---:|
| CPU_UserBenchmarks.csv | 1.427 | 1.427 | 1.427 | 0 | 0 | 0 |
| GPU_UserBenchmarks.csv | 1.192 | 1.171 | 1.148 | 39 | 0 | 5 |
| RAM_UserBenchmarks.csv | 221 | 133 | 91 | 129 | 0 | 1 |
| SSD_UserBenchmarks.csv | 1.158 | 1.081 | 1.023 | 121 | 14 | 0 |
| HDD_UserBenchmarks.csv | 1.031 | 1.004 | 990 | 30 | 11 | 0 |
| USB_UserBenchmarks.csv | 645 | 618 | 612 | 12 | 21 | 0 |
| **Toplam** | **5.674** | **5.434** | **5.291** | **331** | **46** | **6** |

5.434 sayısı doğrulanmış fiziksel donanım sayısı değildir: kaynak ürün kimliği + tür + normalize marka + tam model temelinde oluşan aday sayısıdır. Bunların 143'ü inceleme gerektirir; mevcut kurallarla otomatik aktarılabilecek tahmini benzersiz donanım sayısı 5.291'dir. Birden fazla parça numarası, tek bir inceleme kimliğine birden çok CSV satırı bağlayabilir. İnceleme tamamlanınca sayılar değişebilir.

Altı dosyada da ayırıcı virgül, BOM yok, tüm içerik katı UTF-8 çözümlemesini geçiyor. RAM/SSD/HDD/USB içerikleri ayrıca ASCII ile uyumludur; BOM olmayan ASCII içerikten dosyanın üretildiği tarihsel kodlama kesin olarak belirlenemez. Doğrulanan başlık sırası:

`Type,Part Number,Brand,Model,Rank,Benchmark,Samples,URL`

Ondalık ayırıcı gerçek dosyalarda noktadır. Ayrıştırıcı bilgisayarın kültür ayarına bağlı değildir. Noktalı virgül veya tab ayracı kullanılan dosyalarda virgüllü ondalıkları da destekler; binlik ayıracı tahmin etmez. Tırnaklı alanlar, çift tırnak kaçışları, alan içi satır sonları ve gerçek dosyalardaki `2.5"` gibi tırnaksız inç işaretleri korunur. Fiziksel satır numarası raporlanır. Kayıt başına 16.384 karakter sınırı vardır; bilinmeyen kodlama tahmin edilmez. UTF-8 BOM ve UTF-16 LE/BE BOM da desteklenir.

Nihai çalışma özetinde mevcut Hardware, Brands, Manufacturers, BenchmarkSources, BenchmarkMetrics ve BenchmarkResults tablolarının her birinde **0 kayıt** okundu. Bu yüzden mevcut eşleşme, güncelleme ve değişmeden kalan kayıt sayıları **0**. Import şeması henüz yok (`SchemaReady=false`). Dry Run bunu destekleyerek yalnızca eski şemadaki kolonları seçer; migration uygulamaz.

Diğer sonuçlar: 28 slug çakışması deterministik kimlik ekiyle çözüldü; 0 yazılan batch, 0 başarısız batch. Önceki ara rapordaki 121 geçersiz satır nihai sonuç değildir: gerçek dosyalardaki inç işaretleri için ayrıştırıcı düzeltildikten sonra bu sayı 46 oldu.

Yerel, Git tarafından hariç tutulan ayrıntılı çıktılar:

- `import-output/20261010-132148-4835234.import-summary.json`
- `import-output/20261010-132148-4835234.import-report.jsonl`

JSONL dosyasında 5.674 satırın her biri için dosya, fiziksel satır, durum, kimlik anahtarı, kaynak ürün kimliği, hedef slug, mevcutsa Hardware ID, parça numarası ve açıklama bulunur. Dry Run'da henüz oluşmamış ürünlerin Hardware ID'si null'dır; slug planlanan hedefi belirtir. Gerçek import sırasında ID, transaction tamamlandıktan sonra rapora yazılır. İnceleme satırlarının henüz hedef donanımı yoktur.

### Geçersiz ve tekrarlı satırlar

45 satırda marka boş; marka model metninden tahmin edilmez. SSD dosyasının 1.159. satırında Benchmark=0 ve Samples=0 vardır; sıfır örnekli kayıt ölçüm olarak kabul edilmez. Orijinal dosyalar düzeltilmedi.

Geçersiz satırların fiziksel numaraları:

- SSD: 689, 780, 800, 831, 1006, 1007, 1024, 1041, 1053, 1077, 1132, 1156, 1157, 1159.
- HDD: 278, 289, 302, 316, 361, 411, 509, 553, 584, 613, 929.
- USB: 46, 148, 180, 198, 279, 348, 429, 458, 469, 476, 490, 501, 502, 523, 527, 530, 540, 546, 616, 637, 643.

Tam tekrarlar: GPU 206, 364, 446, 614, 931; RAM 34. İlk karşılıkları korunur; yinelenen satır donanım veya ölçüm oluşturmaz.

331 inceleme satırının 313'ü (129 kimlik), aynı kaynak kimliğinde farklı/eksik parça numaraları nedeniyle bekletildi. Diğer 18 satırda (14 kimlik), aynı tür ve markada bir parça numarası farklı kaynak kimliklerinde kullanılıyor. Bu çakışmalar basit onay listesiyle atlanamaz; manuel uzlaştırma gerekir.

## Mimari ve eşleştirme kararları

Mevcut Hardware, BenchmarkSource, BenchmarkMetric, BenchmarkResult, HardwareCatalog, BenchmarkImportService ve DbContext incelendi. Eski ölçüm import servisi korunur; yeni CSV adaptörü ayrı `IHardwareCsvImportService` olarak mevcut DI yapısına eklenir. Genel dosya yükleme veya import HTTP endpoint'i yoktur.

Ürün kimliği URL'deki `Rating` veya `SpeedTest` numarasından ve donanım türünden türetilir. Harici eşleştirme anahtarı bunun yanı sıra marka ve tam modeli de içerir. Aynı URL'yi paylaşan Asus/MSI/Nvidia gibi farklı ürünler birleştirilmez. Modeldeki kapasite, varyant, zamanlama ve benzeri ayırt edici metinler silinmez; yalnızca Unicode/boşluk temizliği yapılır. Marka için sınırlı açık alias kuralları ve tutarlı büyük/küçük harf normalizasyonu vardır.

Farklı parça numaralarının aynı fiziksel ürünü temsil ettiği CSV'den kesin olarak anlaşılamaz. Bu gruplar varsayılan olarak bekletilir. İnsan incelemesiyle doğrulanan kimlikler, JSON anahtar listesiyle kabul edilebilir; böylece aynı Hardware altında birden fazla HardwarePartNumber saklanır. Daha önce saklanmış parça ilişkileri tekrar importta yeniden onay istemez; yeni bir parça eklenirse yeniden inceleme gerekir. Çelişen puan/örnek/sıralama/URL değerleri ve farklı kimlikte kullanılan aynı parça numarası, bu listeyle zorla birleştirilmez. Eski bir Hardware ile aynı marka/model bulunduğunda harici referans yoksa otomatik eşleştirme yapılmaz; manuel referans eşleştirmesi gerekir.

Başlangıç slug'ı tür/marka/modelden oluşur. Çakışmada tam SHA-256 kimlik eki kullanılır ve 180 karakter sınırına uyulur. Kaynak + kimlik unique indeksi, slug unique indeksi ve transaction içindeki yeniden okuma mükerrer yazmaları engeller. Aynı dosyanın tekrarı Hardware, ölçüm ve değişiklik batch'ini çoğaltmaz. Değişen puanlar eski BenchmarkResult üzerine yazılmaz; yeni gözlem eklenerek geçmiş korunur.

UserBenchmark için kategoriye özel `userbenchmark-{kind}-csv-aggregate` metrikleri oluşturulabilir. Kaynak URL'si ve ayrıntılı ürün URL'si saklanır. Rank, SourceId'ye bağlı BenchmarkResult üzerinde tutulur. Birim ve metodoloji doğrulanmadığından Unit=null, MeasuredAt=null, IsComparable=false; metodoloji ve senaryo metni eksik koşulları açıkça belirtir. ObservedAt/import tarihi ayrı alanlardır. Geekbench, Cinebench veya FPS ile eşdeğerlik varsayılmaz. Aynı kaynaktan gelen iki CSV sonucu da koşulları doğrulanmadan BenchmarkComparer tarafından karşılaştırılmaz.

CPU çekirdeği/soketi, GPU VRAM, RAM hızı, SSD kapasite/okuma hızı ve CSV'de bulunmayan tüm teknik bilgiler üretilmez; specification ilişkileri null kalır. Marka, üreticiyle eşit kabul edilmez; ManufacturerId null olabilir.

IsPublished varsayılan false'dur. Açık `--publish` tercihiyle kabul edilen ürünler yayımlanabilir. Mevcut CPU/GPU/RAM/SSD katalogları ve parça numarası araması bunları kullanabilir. HDD/USB enum ve mevcut katalog route'u üzerinden desteklenir; yeni detay/karşılaştırma tasarımı yapılmaz. CPU/GPU detayında en güncel CSV gözlemi gösterilir; eski gözlemler veritabanında kalır. Bilinmeyen tarih/üretici/birim doğru gösterilsin diye mevcut Razor'a küçük uyarlamalar ve kaynak sıralaması/gözlem tarihi alanları eklenmiştir; HTML/CSS/JS tasarımı korunur.

Dosyalar async ve CancellationToken ile okunur; ayrıntılı rapor akış halinde yazılır. Bellekte tam dosya içeriği yerine eşleştirme/tekrar için küçük kimlik ve parça metadatası tutulur; bu metadata benzersiz kimlik/satır sayısıyla büyür. EF tracker sadece yazılan batch'i tutar ve batch sonunda temizlenir. Varsayılan batch 200, geçerli aralık 1–1000'dir. Her batch Serializable transaction içindedir; rollback tüm donanım/kaynak/metrik/parça/sonuç yazmalarını birlikte geri alır. Önceki tamamlanan batch'ler korunur; hata sonrası çalışma durur ve tekrar çalıştırma eksik kayıtlarla devam eder. İptal halinde tamamlanan batch'ler korunur.

EF sorguları parametreli çalışır; metadata SELECT sorguları sabit metindir ve kullanıcı girdisi birleştirmez. Bağlantı metni kaynak kodda veya raporda bulunmaz. Konsol EF provider loglarını kapatır ve beklenmeyen hata mesajlarını hassas bağlantı ayrıntılarıyla yazdırmaz. SQL güvenlik ayarları değiştirilmez.

## Migration ve SQL etkisi

Migration: `20261010131343_AddHardwareCsvImportSupport`. SQL: `docs/AddHardwareCsvImportSupport.sql`, yalnızca InitialCreate → yeni migration farkını içerir. InitialCreate ve Designer dosyaları değişmedi. SQL scripti üretildi, çalıştırılmadı.

Üç yeni tablo gerekçesi:

| Tablo | Alanlar ve amaç |
|---|---|
| HardwareExternalReferences | Id, HardwareId, SourceId, IdentityKey, ProviderProductId, NormalizedBrand/Model, SourceUrl, LastFingerprint, FirstSeenAt/LastSeenAt. Harici kaynak kimliği ve güvenli/idempotent eşleştirme. |
| HardwarePartNumbers | Id, ExternalReferenceId, Value, NormalizedValue. Tek ürünün doğrulanmış farklı parça numaraları. |
| BenchmarkImportBatches | Id, SourceId, FileName, FileSha256, EncodingName, Delimiter, ImportedAt, FirstLine, LastLine, ChangedRows. Dosya kökeni ve atomik değişiklik geçmişi. |

Mevcut tablo değişiklikleri:

- Hardware.ManufacturerId nullable olur; mevcut üretici referansları korunur.
- BenchmarkMetrics.Unit nullable olur; mevcut birimler korunur.
- BenchmarkResults.MeasuredAt ve SampleCount nullable olur; mevcut tarih/örnek sayıları korunur.
- BenchmarkResults'a ExternalReferenceId (nullable bigint), ImportBatchId (nullable bigint), ObservedAt (nullable datetimeoffset), Rank (nullable int), IsComparable (bit, default true) eklenir. Önceki ölçümler varsayılan true ile korunur; yeni CSV sonuçları false yazar.
- Geçerlilik check constraint'i negatif puanı ve doluysa pozitif olmayan örnek sayısı/sıralamayı reddeder; null eksik alanlara izin verir.

İndeksler:

- Mevcut Hardware.Slug unique; Kind/IsPublished/Model katalog indeksi ve marka/üretici FK indeksleri korunur.
- Eski HardwareId/SourceId/MetricId/Scenario/MethodologyVersion/MeasuredAt unique indeksi, yalnızca MeasuredAt dolu sonuçları kapsayan filtreyle yeniden oluşturulur. Eski kayıtlar aynı benzersizlik korumasına sahiptir.
- BenchmarkResults: unique (ExternalReferenceId, ImportBatchId), iki alan da doluysa; ayrıca ImportBatchId FK indeksi.
- HardwareExternalReferences: unique (SourceId, IdentityKey); (SourceId, ProviderProductId) ve HardwareId indeksleri.
- HardwarePartNumbers: unique (ExternalReferenceId, NormalizedValue); ayrıca NormalizedValue indeksi.
- BenchmarkImportBatches: (SourceId, FileSha256) indeksi.

Altı yeni foreign key'in tamamı Restrict/NO ACTION: ExternalReference → Hardware ve BenchmarkSource; PartNumber → ExternalReference; ImportBatch → BenchmarkSource; BenchmarkResult → ExternalReference ve ImportBatch. Mevcut Source/Metric/Hardware ilişkileri korunur. Kaynak silinince import geçmişi zincirleme silinmez.

Yerel SQL Server'daki ilgili 17 mevcut indeks SELECT ile okundu; adları/unique bilgileri nihai JSON özettedir. Kaynak/metrik/marka unique indeksleri ve katalog indeksi doğrulandı.

Up migration uygulandığında eski Hardware veya benchmark kaydı silinmez, mevcut değerler yeniden yorumlanmaz; yeni nullable alanlar null kalır ve yeni tablolar boş oluşur. Şema değişiklikleri ve indeks yeniden oluşturma nedeniyle uygulama geçişi migration ile birlikte planlanmalıdır. Down metodu, yeni import kayıtları veya eski şemaya taşınamayan null bilgiler varsa THROW ile durur; üretici=0, örnek=0 veya sahte tarih/birim atamaz. SQL scriptindeki tek INSERT, migration uygulanırsa EF migration history kaydını oluşturur; veri seed/import içermez.

## Oluşturulan/değiştirilen dosyalar

Yeni:

- PcBenchmark.Core/Models/CsvImport.cs
- PcBenchmark.Core/Services/CsvImportContracts.cs
- PcBenchmark.Infrastructure/Data/CsvImportConfiguration.cs
- PcBenchmark.Infrastructure/Import/UserBenchmarkCsvReader.cs
- PcBenchmark.Infrastructure/Import/HardwareCsvImportService.cs
- PcBenchmark.Importer/PcBenchmark.Importer.csproj ve Program.cs
- PcBenchmark.Tests/CsvImportTests.cs
- PcBenchmark.Infrastructure/Migrations/20261010131343_AddHardwareCsvImportSupport.cs ve .Designer.cs
- docs/AddHardwareCsvImportSupport.sql ve docs/CsvImport.md

Değişen:

- .gitignore, PcBenchmark.slnx
- PcBenchmark.Core/Models/Hardware.cs ve Benchmark.cs
- PcBenchmark.Core/Services/Contracts.cs
- PcBenchmark.Infrastructure/Data/PcBenchmarkDbContext.cs, DependencyInjection.cs
- PcBenchmark.Infrastructure/Services/HardwareCatalog.cs
- PcBenchmark.Infrastructure/Migrations/PcBenchmarkDbContextModelSnapshot.cs
- PcBenchmark.Web/Controllers/HardwareController.cs
- PcBenchmark.Web/Views/Hardware/Detail.cshtml ve Compare.cshtml
- PcBenchmark.Web/Resources/SharedResource.resx, SharedResource.tr.resx, SharedResource.en.resx

CSV ve yerel import çıktıları .gitignore ile hariç tutuldu. Import JSONL/JSON dosyaları, test çıktıları ve build klasörleri repository'ye eklenmedi.

## Doğrulama

İstenen `dotnet restore PcBenchmark.slnx`, `dotnet build PcBenchmark.slnx` ve `dotnet test PcBenchmark.Tests` komutları çalıştırıldı. Restore ve build başarılı; build 0 uyarı/0 hata. **56/56 test geçti, 0 başarısız, 0 atlanan** (29 CSV import vakası ve 27 mevcut test). CSV testleri yalnızca geçici test klasörlerini ve bellek içi SQLite kullanır; test verileri SQL Server'a aktarılmaz.

Kapsanan senaryolar: geçerli CSV, BOM/tırnak/çok satırlı alan/inç işareti, açık sayı kültürü, eksik başlık/alanlar/opsiyonel değerler, hatalı puan/örnek/sıralama, bilinmeyen tür/yanlış dosya türü/URL, tekrarlar, farklı PN incelemesi ve onaylanmış ilişki, paylaşılan URL'deki farklı modeller, çelişen PN, ikinci import, slug çakışması, kaynak ayrımı/bilinmeyen tarih ve birim, değişiklik geçmişi, Dry Run'ın tüm tablo ve tracker'ı değiştirmemesi, SQL yazmasından sonra rollback, önceki batch'in korunması ve retry, eksik altıncı dosyada yazmayı önleyen preflight, yayın/katalog/parça araması, açık onay ve iptal.

EF `has-pending-model-changes` kontrolü: yeni migration ile model arasında fark yok. Konsolun `--import` komutu `--confirm-import` olmadan çıkış kodu 2 ile reddedilir.

Son Dry Run'ın dosya SHA-256 değerleri ilk doğrulamayla aynı; orijinal içerikler değişmedi. Son baseline sayımları da önceki sayımlarla aynı ve import şeması hâlâ uygulanmamış durumda. `git diff --check` geçti, InitialCreate dosyalarında diff yok, aktif branch `feature/backend`. .gitignore kontrolü kaynak CSV adlarını ve yerel raporları dışladığını doğruladı. Transaction yaklaşımı için [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions), nullable unique indeksler için [EF Core indexes](https://learn.microsoft.com/en-us/ef/core/modeling/indexes) dokümantasyonu kontrol edildi.

İlk sandbox restore denemesi NuGet erişimi nedeniyle, ilk MVC test denemesi Windows Event Log erişimi nedeniyle başarısız oldu; uygun erişimle tekrar çalıştırıldı. Nihai sonuçlar başarılıdır. Bu yeniden çalıştırmalar SQL Server üzerinde yazma içermedi.

## Çalıştırılabilir komutlar ve bekleyen manuel onay

Konsol, Web ile aynı `PcBenchmark-Web-Development` User Secrets kimliğini kullanır. Development'ta mevcut `ConnectionStrings:PcBenchmark` okunur; ortam değişkeni `ConnectionStrings__PcBenchmark` önceliklidir. Production'ta Development sırları yüklenmez. Bağlantı metnini kod veya komut örneğine koymak gerekmez.

Dry Run — şimdi güvenle tekrar çalıştırılabilir:

```powershell
dotnet run --project PcBenchmark.Importer -- --dry-run --input "C:\Users\egese\Downloads\"
```

Ek seçenekler gerçekten uygulanmıştır: `--report <klasör>`, `--batch-size <1..1000>`, `--reviewed-identities <json-dosyası>`, `--publish`, `--confirm-import`, `--help`. Varsayılan rapor klasörü `import-output`.

İnceleme dosyası bir JSON string dizisidir; yalnızca elle doğrulanan 64 karakterlik IdentityKey değerleri bulunmalıdır. Boş bir liste de geçerlidir:

```json
[]
```

Migration uygulama ve gerçek import **kullanıcı onayını bekliyor**. Aşağıdaki komutlar bu çalışma sırasında çalıştırılmadı; onaydan ve script incelemesinden sonra:

```powershell
dotnet ef database update AddHardwareCsvImportSupport --project PcBenchmark.Infrastructure --startup-project PcBenchmark.Web
dotnet run --project PcBenchmark.Importer -- --dry-run --input "C:\Users\egese\Downloads\"
dotnet run --project PcBenchmark.Importer -- --import --input "C:\Users\egese\Downloads\" --confirm-import
```

Son komut yalnızca kabul edilen kayıtları IsPublished=false olarak aktarır; inceleme/geçersiz satırlar atlanır ve raporlanır. İncelenmiş ürünleri yayımlamak için kullanıcı ayrıca `--publish` seçebilir. İlişkileri doğrulanmış parça grupları için kullanıcı kendi inceleme dosyasını `--reviewed-identities` ile geçebilir; tüm inceleme anahtarlarının otomatik onaylanması önerilmez.

Şu aşamada SQL Server'a CREATE/ALTER/DROP/INSERT/UPDATE/DELETE çalıştırılmadı; migration uygulanmadı, Hardware aktarılmadı. Yalnızca salt okunur Dry Run yapıldı. Gerçek import ve migration uygulaması açık onay gerektirir.
