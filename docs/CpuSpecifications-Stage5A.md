# CPU teknik özellik analizi — Aşama 5A

10 Ekim 2026 tarihinde `feature/backend` üzerinde, mevcut Development User Secrets bağlantısıyla gerçek SQL Server verileri salt okunur incelendi. Bu aşama bir veri aktarımı değildir: kaydedilen satır **0**, uygulanmış migration **0**. Frontend, katalog, karşılaştırma ekranları, benchmark import davranışı ve mevcut migration dosyaları değiştirilmedi.

## Gerçek veritabanı ve Dry Run

| Ölçüm | Sonuç |
|---|---:|
| Hardware | 5.289 |
| BenchmarkResults | 5.289 |
| Yayınlanmış Hardware | 2.573 |
| Toplam CPU | 1.427 |
| Intel CPU | 1.016 |
| AMD CPU | 407 |
| Diğer CPU — SNAPDRAGON | 4 |
| CpuSpecifications kaydı | 0 |
| Tek tek doğrulanmış resmî ürün kaynağı | 10 |
| ExactMatch | 9 |
| ReviewRequired | 1 |
| Tamamlanmış aramada NotFound | 0 |
| Henüz değerlendirilmemiş — NotAssessed | 1.417 |
| Veritabanına kaydedilen teknik özellik | 0 |

İncelenen 10 modelde eşleştirme oranı **%90**; tüm CPU kataloğunda doğrulanmış kesin eşleşme kapsamı **9/1.427 = yaklaşık %0,63**. Kaynak araştırması kapsamı **10/1.427 = yaklaşık %0,70**. Bunlar tüm katalogda başarı sağlandığı anlamına gelmez. Üreticilerin kullanım koşulları nedeniyle 1.427 ürünün tamamı için toplu kaynak taraması yapılmadı. Kanıt bulunmaması ile tamamlanmış aramada ürün bulunamaması ayrı tutulur: `Status=null` değerlendirilmemiştir; yalnızca açık `CompletedSearches` kaydı bulunan, kanıtsız ürün `NotFound` olur.

`Hardware` satırları (CPU özellikleri ve IsPublished dahil) ve `BenchmarkResults` içerikleri için SHA-256 özetleri analiz öncesinde ve sonrasında aynı çıktı. `DatabaseUnchanged=true`; iki çalıştırmada da sayılar ve içerik özetleri değişmedi. Bu kontrol bu tabloların içeriklerini kapsar; tüm SQL Server instance'ı için yedek veya dışarıdan eşzamanlı yazma denetimi değildir. Analiz kodu SELECT dışında SQL çalıştırmaz.

## Resmî kaynaklar ve kullanım koşulları

| Kaynak | Erişim / veri seçeneği | Bu aşamadaki karar |
|---|---|---|
| [Intel ARK](https://www.intel.com/content/www/us/en/ark.html) | Katalog ve incelenen bireysel ürün sayfaları erişilebilir. | Model bazlı kaynak araştırması yapılabilir; otomatik toplu tarama açılmadı. |
| [Intel karşılaştırma dışa aktarma açıklaması](https://www.intel.com/content/www/us/en/support/articles/000027710/processors.html) | Intel, kullanıcı arayüzündeki karşılaştırmanın Excel'e aktarılmasını belgeliyor. | Dışa aktarma imkânı ticari yeniden kullanım izni değildir. |
| [Intel desktop karşılaştırma tablosu](https://www.intel.com/content/www/us/en/support/articles/000005505/processors.html) | Resmî Excel ve PDF bağlantıları var; tüm eski/mobil/server modellerini kapsadığı doğrulanmadı. | Dosyalar topluca indirilmedi, okunmadı veya içe aktarılmadı. İzinli dosya sağlanırsa ayrı adaptör değerlendirilebilir. |
| [Intel kullanım koşulları](https://www.intel.com/content/www/us/en/legal/terms-of-use.html) | 4.1.14 yazılı izin olmadan bot/script/scraping erişimini kısıtlıyor; 4.1.16–17 veri madenciliği ve sistematik indirmeyi kısıtlıyor. | Otomatik veri toplayan Intel adaptörü oluşturulmadı. |
| [AMD spesifikasyon merkezi](https://www.amd.com/en/products/specifications.html) | Güncel merkez ve incelenen bireysel CPU sayfaları erişilebilir. Merkez, istenen [processor tablosuna](https://www.amd.com/en/products/specifications/processors.html) bağlantı veriyor. | Büyük processor tablosu araştırma aracının 4 MiB içerik sınırına takıldı; bundan sayfanın kapalı veya mevcut olmadığı sonucu çıkarılmadı. |
| AMD API / CSV / Excel | Güncel, belgelenmiş ve PcBenchmark kullanımına izin veren kamu CPU API'si veya toplu dosya lisansı doğrulanamadı. | Sayfa içi JSON uçları tersine mühendislikle kullanılmadı; CSV varmış gibi varsayılmadı. |
| [AMD kullanım/telif koşulları](https://www.amd.com/en/legal/copyright.html) | Kişisel/bilgilendirme amaçlı kullanım açıklanıyor; ticari/kamuya açık kopyalama ve dağıtım için yazılı izin gereksinimi var. | Ticari yeniden kullanım hakkı doğrulanmış sayılmadı; AMD bulk scraping adaptörü oluşturulmadı. |

Intel için de çalışır, güncel ve bu kullanım için izinli bir kamu ARK API'si doğrulanamadı. [2026 Intel destek başlığında](https://community.intel.com/t5/Mobile-and-Desktop-Processors/Requesting-replacement-for-retired-ARK-OData-API/m-p/1755751) eski OData erişimi ve yerine geçecek API soruluyor. Kullanıcı gönderisi eski endpoint'in durumuna ilişkin bağımsız doğrulama değildir; bu nedenle eski `odata.intel.com` adresi uygulanabilir API olarak sunulmadı.

SNAPDRAGON kayıtları `X Elite 84100`, `X Elite 80100`, `X Elite 78100`, `X Plus 64100` adlarını kullanıyor. [Qualcomm'un resmî X Elite ürün özeti](https://www.qualcomm.com/content/dam/qcomm-martech/dm-assets/documents/Product-Brief-Snapdragon-X-Elite.pdf) üretici kaynak adayıdır; `X1E-84-100` gibi kimlikleri mevcut kısaltılmış adlarla otomatik birleştirmiyoruz. Bu dört kayıt değerlendirilmemiş kapsamda kaldı. Qualcomm izin/yeniden kullanım incelemesi bu Intel/AMD örnek çalışmasına dahil değildir.

Güvenli devam yolu: üreticiden API/Excel/veri feed'i için yazılı erişim ve yeniden kullanım izni veya bu hakları açıkça veren lisanslı veri sağlayıcı dosyası edinmek. Lisans; ticari/kamuya açık gösterim, saklama, güncelleme sıklığı, alan kapsamı, kaynak atfı ve izin süresini kapsamalı. Manuel Excel indirme veya robots.txt tek başına bu hakları sağlamaz. Alternatif olarak ürün bazında insan incelemesi sürdürülebilir; bu da yeniden kullanım izni konusunu kendiliğinden çözmez. Üreticilere mesaj gönderilmedi.

## Gerçek katalogdan 10 kaynak/eşleştirme örneği

| Hardware.Id | Mevcut model | Üretici segmenti | Sonuç | Kaynak |
|---:|---|---|---|---|
| 1 | Intel Core i9-14900KS | Desktop | ExactMatch | [ARK 237504](https://www.intel.com/content/www/us/en/products/sku/237504/intel-core-i9-processor-14900ks-36m-cache-up-to-6-20-ghz/specifications.html) |
| 2 | Intel Core i9-14900KF | Desktop | ExactMatch | [ARK 236787](https://www.intel.com/content/www/us/en/products/sku/236787/intel-core-i9-processor-14900kf-36m-cache-up-to-6-00-ghz/specifications.html) |
| 3 | Intel Core i9-14900K | Desktop | ExactMatch | [ARK 236773](https://www.intel.com/content/www/us/en/products/sku/236773/intel-core-i9-processor-14900k-36m-cache-up-to-6-00-ghz/specifications.html) |
| 6 | Intel Core i7-14700K | Desktop | ExactMatch | [ARK 236783](https://www.intel.com/content/www/us/en/products/sku/236783/intel-core-i7-processor-14700k-33m-cache-up-to-5-60-ghz/specifications.html) |
| 36 | Intel Core i9-14900HX | Mobile | ExactMatch | [ARK 235995](https://www.intel.com/content/www/us/en/products/sku/235995/intel-core-i9-processor-14900hx-36m-cache-up-to-5-80-ghz/specifications.html) |
| 26 | AMD Ryzen 7 7800X3D | Desktop | ExactMatch | [AMD ürün sayfası](https://www.amd.com/en/products/processors/desktops/ryzen/7000-series/amd-ryzen-7-7800x3d.html) |
| 44 | AMD Ryzen 9 7950X3D | Desktop | ExactMatch | [AMD ürün sayfası](https://www.amd.com/en/products/processors/desktops/ryzen/7000-series/amd-ryzen-9-7950x3d.html) |
| 52 | AMD Ryzen 9 7950X | Desktop | ExactMatch | [AMD ürün sayfası](https://www.amd.com/en/products/processors/desktops/ryzen/7000-series/amd-ryzen-9-7950x.html) |
| 64 | AMD Ryzen 5 7600X | Desktop | ExactMatch | [AMD ürün sayfası](https://www.amd.com/en/products/processors/desktops/ryzen/7000-series/amd-ryzen-5-7600x.html) |
| 84 | AMD Ryzen 7 5800X3D | Desktop | ReviewRequired | [AMD ürün sayfası](https://www.amd.com/en/products/processors/desktops/ryzen/5000-series/amd-ryzen-7-5800x3d.html) |

5800X3D'nin katalog parça numarası `100-100000651WOF`; güncel sayfada kutulu numara `100-100000651POF`, tray numarası `100-000000651`. Sayfa aynı zamanda Anniversary Edition içeriyor. Bu paket/varyant farkı otomatik kabul edilmedi; bu satır için değer güncelleme önerisi üretilmedi. Intel örneklerinde tam marka/model kimliği doğrulandı, üretici sipariş/parça numaraları ayrıca doğrulanmadı; rapor bunu açıkça belirtir. Dört kesin AMD örneğinde katalog parça numarası üreticinin kutulu numarasıyla da eşleşir. `ExactMatch` teknik alanların her birinin bulunduğu veya kullanım izni verildiği anlamına gelmez.

## Eksik alanlar ve fark analizi

| Mevcut CpuSpecifications alanı | Eksik CPU |
|---|---:|
| Cores | 1.427 |
| Threads | 1.427 |
| BaseClockGhz | 1.427 |
| BoostClockGhz | 1.427 |
| Socket | 1.427 |
| PowerWatts | 1.427 |

L2/L3, aile, nesil/seri, mimari, üretim teknolojisi, DDR bellek desteği, PCIe ve çıkış tarihi mevcut şemada temsil edilmiyor. Bunlara “SQL'de null alan” demiyoruz; raporda `NotRepresentedInSchema` olarak ayrı listelenir. Kaynak gözlemlerinde mevcut alanlarla uyumlu **40 eksik değer önerisi**, şema/semantik genişletme gerektiren **107 gözlem** var. Kesin eşleşen dokuz üründe toplam **147 alan gözlemi**; incelemeye ayrılan üründe ayrıca 17 kaynak gözlemi var, ancak güncelleme önerisi yok. Hiçbiri SQL'e kaydedilmedi.

Intel hybrid CPU'larda P-core ve E-core temel frekansları ayrı tutulur; tek `BaseClockGhz` değeri seçilmez. Intel `Processor Base Power` ve `Maximum Turbo Power`, AMD `Default TDP` ayrı alan türleridir; mevcut `PowerWatts` alanına veya gerçek tüketim ölçümüne dönüştürülmez. Intel'in vendor etiketi `Intel 7` sayısal nm tahminine dönüştürülmez. CPU ve I/O die üretim teknolojileri ayrı gözlemlerdir. `Smart Cache` alanı bağımsız `SmartCacheMb` olarak tutulur; kaynak etiketi sessizce “L3” yapılmaz. Kod adı mimari, seri adı nesil sayılmaz. Intel çeyrek çıkış tarihleri `2024-Q1` gibi `Quarter` hassasiyetinde, AMD tam tarihleri `Day` hassasiyetinde tutulur; gün uydurulmaz.

## Oluşturulan kod ve çalışma biçimi

- `PcBenchmark.Core/Models/CpuSpecificationEvidence.cs`: EF tablosu olmayan kimlik, kaynak, alan bazlı kanıt, gözlem tarihi, doğrulama, erişim durumu, eşleştirme ve fark DTO'ları.
- `PcBenchmark.Core/Services/CpuSpecificationMatcher.cs`: tam marka/model eşleştirme, son ek/revizyon/segment/parça numarası kontrolü; resmî HTTPS ürün adresi ve alan birimi/tarih/doğrulama kontrolü; mevcut/değişecek değerlerin ayrımı.
- `PcBenchmark.Infrastructure/Services/CpuSpecificationAnalysis.cs`: AsNoTracking ve async SELECT sorguları, CancellationToken, CPU/marka/eksik alan dağılımı, belirsiz eşleşme raporu, öncesi/sonrası içerik özeti.
- `PcBenchmark.Infrastructure/Data/SelectOnlyCommandInterceptor.cs`: bu analize ayrılan DbContext'te SELECT dışındaki ve birden fazla SQL ifadesi içeren komutların reddi. Normal web/import DI bağlamına eklenmez.
- `PcBenchmark.Importer/CpuSpecificationConsole.cs`: sınırlı yerel JSON kanıt dosyasını okuyan, yalnızca Dry Run çalıştıran komut. Ağdan veri toplamaz; migration/import modu yoktur.
- `PcBenchmark.Importer/Program.cs`: mevcut CSV modundan ayrı `--cpu-spec-dry-run` yönlendirmesi ve yardım metni. Bu mod `--import` veya CSV parametreleriyle birleştirilemez.
- `PcBenchmark.Tests/CpuSpecificationTests.cs`: son ekler, varyantlar, marka/segment/part number, resmî kaynak ve alan doğrulama, eksik veri, idempotent analiz, belirsiz/aynı model kayıtları, tarih/birimler, iptal ve SQL yazma engeli.
- `docs/CpuSpecifications-Stage5A.md`: bu rapor ve uygulanmayan şema önerisi.

Mevcut `HardwareCatalog` CPU özelliklerini zaten içeriyor; detay/karşılaştırma ekranı altı mevcut alanı ve eksik veri mesajını kullanıyor. Şu an tüm teknik veriler eksik olduğu için mevcut ekranlar aynı davranışı sürdürür. `BenchmarkImportService` benchmark içindir; teknik özellik verisi bu servise veya BenchmarkResults'a gönderilmez. `HardwareExternalReferences` ve `HardwarePartNumbers` SQL'den okunarak mevcut kimlik korunur. Bunların kaynak FK'sı `BenchmarkSource` olduğundan Intel/AMD için sahte benchmark kaynağı oluşturulmaz.

Yerel `import-output/cpu-spec-stage5a/` altında gerçek SQL snapshot'ı, insan tarafından incelenmiş 10 ürünlük `reviewed-evidence.json`, ilk analiz ve kaynaklı Dry Run JSON raporları bulunur. Bu klasör zaten `.gitignore` kapsamındadır; CSV, secrets veya geçici raporlar Git'e eklenmedi. Geçici `import-output/catalog-operations/Program.cs` aracına yalnızca ilk salt okunur CPU envanteri için bir dal eklendi; bu araç da Git dışında kalır.

Yeniden çalıştırma:

```powershell
dotnet run --project PcBenchmark.Importer -- --cpu-spec-dry-run --report "import-output/cpu-spec-stage5a"

dotnet run --project PcBenchmark.Importer -- --cpu-spec-dry-run --evidence "import-output/cpu-spec-stage5a/reviewed-evidence.json" --report "import-output/cpu-spec-stage5a/reviewed"
```

İlk komut yalnızca SQL envanterini değerlendirir; dış kanıt olmadığında tüm CPU'lar `NotAssessed` olur. İkinci komut yerel, gözden geçirilmiş kanıtı kullanır. JSON örnek dosyası repoya dahil değildir; başka checkout'ta lisansı/kaynağı incelenmiş bir dosya sağlanmalıdır. Dosyanın `Products` ve `CompletedSearches` dizileri olmalı; model şeması Core DTO dosyasındadır. Kanıt en fazla 8 MiB, en fazla 10.000 ürün, ürün başına en fazla 40 alan içerir. Resmî adres tek başına yeterli değildir; gerçek ürün sayfasının okunması, kimlik inceleme notu, alan kaynağı, gözlem tarihi ve doğrulama gerekir. Bilinmeyen JSON üyeleri/enum sayıları reddedilir. `WrittenPermission` yazmak bu aşamada hiçbir import özelliği açmaz: `ImportSupported=false` sabittir.

Development'ta mevcut `ConnectionStrings:PcBenchmark` User Secrets'tan, diğer ortamlarda ortam yapılandırmasından okunur. Bağlantı bilgisi kaynak dosyalarına ve raporlara yazılmaz. Kodda HTTP istemcisi, public endpoint, SaveChanges, ExecuteUpdate veya migration çağrısı yoktur. Belleğe tüm kaynak sitesi alınmaz; çalışma mevcut 1.427 CPU envanteri ve sınırlı yerel kanıtla sınırlıdır. İçerik denetimi mevcut 5.289 Hardware ve 5.289 benchmark satırını da okur.

## İleride önerilen şema — oluşturulmadı, uygulanmadı

Bu Dry Run için mevcut SQL şeması yeterli. Kullanılabilir lisanslı veri kaynağı doğrulanmadığından migration üretmek erken olur; mevcut migration/snapshot değiştirilmedi.

İzin ve veri sözleşmesi netleştiğinde öneri:

1. Mevcut `CpuSpecifications` altı alanını koru. Sık kullanılan alanlar için nullable `L2CacheMb`/`L3CacheMb`/`SmartCacheMb` (`decimal(10,3)`), `TdpWatts`/`ProcessorBasePowerWatts`/`MaximumTurboPowerWatts` (`decimal(10,3)`), P/E temel frekansları (`decimal(6,3)`), `Family`, `Series`, `Generation`, `CodeName`, `Architecture`, üretici teknoloji etiketleri (`nvarchar`, sınırlı uzunluk) önerilir. `PowerWatts` otomatik doldurulmaz. Bellek/PCIe çoklu değerleri ve çıkış tarihi hassasiyeti tek yanıltıcı scalar'a indirilmemeli; nihai veri sözleşmesiyle nullable alan/JSON biçimi belirlenmeli.
2. `SpecificationSources`: teknik özellik kaynağının adı, resmî adresi, koşul/lisans referansı, gözden geçirme tarihi, izin kapsamı/sona erme tarihi. `BenchmarkSources` ayrımı korunur; isim benzersiz indeksli olmalı.
3. `CpuSpecificationObservations`: HardwareId, SpecificationSourceId, üretici ürün kimliği, segment/varyant, FieldKey, sayısal/metinsel değer, birim, date precision, SourceUrl, SourceLabel, ObservedAt, doğrulama durumu, inceleme notu ve değer/parmak izi. Alan bazlı geçmiş append-only tutulur; kaynak kimliği/parmak iziyle ikinci import mükerrer gözlem üretmez. `(HardwareId, FieldKey, ObservedAt)` okuma indeksi; `(HardwareId, SourceId, ProductId, FieldKey, Fingerprint)` idempotency benzersiz indeksi önerilir. FK'lar mevcut Hardware'e ve SpecificationSources'a `Restrict` davranışıyla bağlanmalı.

Bu iki provenance tablosu, alanların farklı kaynaklardan ve zamanlardan gelmesini ve düzeltme geçmişini korumak için gerekçelidir; mevcut CSV benchmark batch'lerini teknik özellik batch'i gibi kullanmayız. Üretici kutulu/tray varyant ilişkileri veri sözleşmesinde açıkça yer almalı. Mevcut kayıtlar yeni nullable alanlarla korunur; backfill ve yayın durumu değişikliği yapılmaz. Eski migration'lara dokunmadan ayrı migration ve SQL scripti hazırlanır; uygulama ayrı onaya bağlıdır.

Gelecekteki adaptör yalnızca izinli local CSV/Excel/API sözleşmesine göre yazılmalı: erişim/yeniden kullanım kapısı, async akış, sınırlı batch, idempotent gözlem, alan bazlı fark ve mevcut değer çakışmasının insan onayı, transaction içinde gözlem + onaylı CpuSpecifications güncellemesi, ilgili katalog cache'inin temizlenmesi. Kaynak veya ürün eşleşmesi belirsizse yazma yapılmamalı.

## Test ve onay durumu

Yeni CPU analiz testleri: **35 başarılı, 0 başarısız**. Son solution build ve tüm test sonuçları aşağıdaki doğrulama bölümünde kaydedilir.

Gerçek teknik özellik aktarımından önce gerekenler: üretici/sağlayıcı erişim ve ticari yeniden kullanım izni; sürdürülebilir veri dosyası/API sözleşmesi; 5800X3D paket farkı ve diğer belirsiz kimliklerin incelenmesi; tam katalog için doğrulanmış kaynak kapsamı; alan/power/tarih semantiği ve migration SQL incelemesi; ardından kullanıcının migration ve teknik özellik importu için açık onayı. Bu aşamada bu işlemlerin hiçbiri uygulanmadı. Commit/push yapılmadı.

## Son doğrulama

- `dotnet restore PcBenchmark.slnx`: başarılı, projeler güncel.
- `dotnet build PcBenchmark.slnx`: başarılı, **0 uyarı / 0 hata**.
- `dotnet test PcBenchmark.Tests`: **128 başarılı / 0 başarısız / 0 atlanan**; mevcut testler korundu, 35 yeni CPU testi eklendi. Test yazmaları yalnızca test fixture'larının geçici SQLite veritabanlarına yapıldı.
- Son kodla gerçek SQL Server analizi tekrarlandı: 1.427 CPU, 10 kaynak, 9 ExactMatch, 1 ReviewRequired, 0 NotFound, 1.417 NotAssessed; `SavedRows=0`, `ImportSupported=false`, `DatabaseUnchanged=true`.
- Son yerel makine raporu: `import-output/cpu-spec-stage5a/final/20261010-160605-9642548.cpu-spec-dry-run.json`.
- Hardware SHA-256: `A7BDD37A9C3ED2D7030DA9821DC2B4EA03CE510FFCC338F9C0DF161A0C2FE469`.
- BenchmarkResults SHA-256: `077D091F99EE0FA295453BFEEBB9105A0B4524FF5EB3BB9D036D954795CC632C`.
- İlk kaynaklı çalışma, yeniden kontrol ve son çalışmada aynı içerik özetleri doğrulandı. Son SQL durumu: 5.289 Hardware, 5.289 benchmark, 2.573 yayınlanmış ürün, 0 CpuSpecifications kaydı. Teknik veri halen SQL'e aktarılmadı.
- `git diff --check`: temiz. Branch `feature/backend`. Değişiklikler yalnızca listelenen backend/console/test/rapor dosyalarında; Razor/CSS/JS ve mevcut migration dosyalarında değişiklik yok. Yerel rapor/kanıt dosyalarının Git tarafından hariç tutulduğu doğrulandı.
