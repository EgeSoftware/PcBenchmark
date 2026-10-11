# PcBenchmark 5B — RAM ve depolama katalogları

10 Ekim 2026 · `feature/backend` · mevcut .NET 10 MVC projesi.

**Sonuç:** Gerçek localhost/PcBenchmark SQL veritabanında **2.716 kayıt** yalnız IsPublished=false → true değişikliğiyle Development kataloğunda görünür hale getirildi. RAM/SSD/HDD/USB katalogları, detayları ve aynı kategori karşılaştırmaları TR/EN çalışıyor. UserBenchmark kayıtları Production’da gizli; puanlardan kazanan/yüzde üstünlük hesaplanmıyor.

## 1. Gerçek SQL sayıları ve güncellenen kayıtlar

| Kategori | SQL kayıt | Önce yayınlanmış | Yeni yayınlanan | Sonra yayınlanmış | HardwareId |
|---|---:|---:|---:|---:|---|
| RAM | 91 | 0 | 91 | 91 | 2576–2666 |
| SSD | 1023 | 0 | 1023 | 1023 | 2667–3689 |
| HDD | 990 | 0 | 990 | 990 | 3690–4679 |
| USB | 612 | 0 | 612 | 612 | 4680–5291 |
| **Toplam** | **2.716** | **0** | **2.716** | **2.716** | Tam ID listesi makine raporunda |

CPU 1.427 / GPU 1.146 kayıt ve yayın durumları korundu. Hardware toplamı 5.289, BenchmarkResults 5.289, HardwarePartNumbers 2.365. RamSpecifications/SsdSpecifications **0/0**; CPU/GPU ve diğer teknik özellikler de değişmedi. HDD/USB için ayrı specification entity/table mevcut modelde yok; HardwareKind.Hdd/Usb ile ortak Hardware, benchmark, dış referans ve parça numarası tabloları kullanılıyor. İleride doğrulanmış teknik veri olmadıkça yeni HDD/USB specification şeması oluşturmak gerekmez.

**Yazılan tek alan:** Hardware.IsPublished. Brand, Model, Slug, UpdatedAt, benchmark skorları/rank/samples/IsComparable, teknik özellikler, kaynak ve parça numarası satırlarına INSERT/UPDATE/DELETE yapılmadı. Güncellenen kayıtların tam ID listesi `import-output/storage-stage5b/live-verification.json` içindeki ChangedHardwareIds alanında, her satırın marka/model/slug durumu publication raporundadır.

### Yayınlama öncesi doğrulama

Mevcut UserBenchmarkCsvReader ve HardwareNormalization kullanılarak Downloads’taki dört orijinal CSV yalnız okunur açıldı, hash alındı ve işlem bitene kadar dosyalar değişikliğe karşı kilitlendi. Marka, tam model, tür, source product ID, IdentityKey, SourceUrl, LastFingerprint, deterministik slug ve gerekiyorsa hashli slug çakışma çözümü karşılaştırıldı. SQL parça numarası kümesi kaynakla eşit olmalı; bir parça numarasının birden çok kaynak kimliğine bağlanması inceleme nedeni olur.

Latest benchmark aynı HardwareId/ExternalReferenceId/SourceId ve türde olmalı, score/rank/samples kaynakla eşit olmalı; IsComparable=false, MeasuredAt=null ve Metric.Unit=null politikası korunmalı. Kaynak UserBenchmark ve doğru HTTPS kategori hostu, desteklenen Rating/SpeedTest ürün kimliği olmalı. Geçersiz orijinal CSV satırları yayınlama kanıtı sayılmadı. Mevcut 2.716 SQL kaydında **0 inceleme/kaynak hatası** çıktı. Önceki importta incelemeye/geçersizliğe ayrılmış, SQL’e alınmamış CSV satırları bu çalışmada aktarılmadı.

Bu doğrulama yayınlanmış CSV ile mevcut SQL kimliğinin tutarlılığıdır; UserBenchmark web sitesinin canlı içerik doğrulaması veya ticari yeniden kullanım izni değildir. URL’nin son okunabilir slug’ı teknik özellik kaynağı sayılmaz. Kapasite/hız/DDR/RPM oradan veya model adından çıkarılmadı. Scraping yapılmadı.

Publication işlemi Development ve yalnız yerel PcBenchmark hedefiyle sınırlı console komutunda yürütüldü. Serializable transaction içinde yeniden okuma/validasyon, yalnız whitelist HardwareId’lerine IsPublished güncellemesi, beklenen satır sayısı ve içerik hash kontrolü yapıldı; uyumsuzluk rollback sebebi. Servis testi tekrar aktarımın 0 değişiklikle idempotent olduğunu doğrular. Web’den yayınlama endpoint’i açılmadı.

## 2. Katalog, detay ve karşılaştırma

| Sayfa | Durum |
|---|---|
| /tr/hardware/ram · /en/hardware/ram | 91 gerçek kayıt; marka/model/MPN araması, marka filtresi, sayfalama ve bütün sıralamalar |
| /tr/hardware/ssd · /en/hardware/ssd | 1.023 gerçek kayıt; aynı özellikler |
| /tr/hardware/hdd · /en/hardware/hdd | 990 gerçek kayıt; aynı özellikler |
| /tr/hardware/usb · /en/hardware/usb | 612 gerçek kayıt; aynı özellikler |
| /{tr,en}/hardware/{ram,ssd,hdd,usb}/{slug} | Marka/model/tür, varsa MPN, kaynak adı, score/rank/samples, HTTPS kaynak bağlantısı ve nullable teknik satırlar |
| /{tr,en}/compare/{ram,ssd,hdd,usb}/{left}/{right} | Aynı kategoride iki ürün; teknik satırlar ve kaynak gözlemleri yan yana, farklı kategori 404, aynı ürün 400 |
| /{tr,en}/hardware/{kind}/search ve /selection | Dört yeni kategori için sınırlı arama, no-store ve kayıtların yeniden doğrulanması |

A–Z/Z–A, score-desc/score-asc, rank ve samples SQL tarafında sıralanır. Sayfalama Skip/Take ve Count ile SQL’de, sayfa boyutu 1–100 aralığında; varsayılan 24. Aynı puan/örneklem/model durumunda Id ile kararlı sıralama korunur. Arama/filter EF parametreleriyle uygulanır; AsNoTracking, mevcut kolon indeksleri ve çevreye göre cache ayrımı korundu. Boş sonuçlar TR/EN mesaj verir.

Detail/compare ortak Razor şablonları kullanılır. RAM için Capacity/MemoryType/SpeedMtPerSecond/ModuleCount, SSD için Capacity/Interface/FormFactor/Read/Write alanları mevcut nullable tablolardan gösterilir. HDD/USB teknik değerleri modelde olmadığından Veri yok / Not available kalır. Mevcut model teknik verinin doğrulama bayrağını taşımıyor; bu aşamada hiçbir specification verisi oluşturulmadı veya doğruymuş gibi adlardan türetilmedi.

BenchmarkComparer.IsComparable=false politikasına dokunulmadı. Tüm 5.289 gerçek UserBenchmark sonucu false kalır. Kaynak puanı ile kaynak sırası ayrı gözlem olarak gösterilir; yüzde fark veya kazanan üretilmez. Vanilla JavaScript seçim kuralları altı kategoriye genişletildi; farklı kategori karıştırma, duplicate/seçim limiti ve sunucu yeniden doğrulaması korunur.

## 3. Tasarım, SEO ve güvenlik

Dark/light CSS ve Bootstrap 5 tasarımı korunarak yalnız ortak kart aksiyonları, teknik satırlar, kategori dropdown’u ve ana sayfa HDD/USB kartları eklendi. Yeni tema/CSS dosyası oluşturulmadı. Katalog ikonları HDD/USB’ye ayrıldı. TR/EN kaynaklara yalnız gereken etiket/açıklamalar eklendi. Navbar eski CPU/GPU karşılaştırma ve builder bağlantılarını korur. Catalog.cshtml içindeki mevcut hatalı tek-byte orta nokta UTF-8 olarak düzeltildi.

Canonical/hreflang, kategoriye göre title/description, Product/breadcrumb JSON-LD ve Razor HTML kodlaması korunur. Local Development önizlemesi için Site:BaseUrl yalnız süreç ortamında https://localhost:7009 verildi; appsettings/User Secrets dosyası değiştirilmedi. Source URL https doğrulaması ve noopener noreferrer bağlantıları mevcut. Arama SQL injection ve metadata/query XSS testleri geçti.

UserBenchmark hem benchmark kaynakları hem HardwareExternalReferences üzerinden Production’da filtrelenir. IsPublished=true iznin verildiği anlamına gelmez; görünürlük politikası yalnız IHostEnvironment.IsDevelopment ile yerel kaynakları açar. UserBenchmark kayıtları Development’ta da noindex,follow ve sitemap dışıdır. RAM/SSD’nin gelecekte izinli gerçek içeriği için genel indexability desteklendi; bu aşamada kaynaksız/izin belirsiz donanım sitemap’e girmedi.

Frontend branch’ine geçilmedi, merge/checkout yapılmadı; değişiklikler feature/backend çalışma ağacında küçük ortak şablon/etiket değişiklikleriyle sınırlı. Önceki CPU enrichment değişiklikleri korundu.

## 4. Test ve gerçek veri doğrulaması

- Solution build: **0 uyarı / 0 hata**; ardından son console hedef koruması için Importer build de 0/0.
- Son solution test: **180 başarılı / 0 başarısız / 0 atlanan**. Önceki 141 test korunarak 39 RAM/depolama/yayınlama testi eklendi. Test yazmaları yalnız izole SQLite/sentetik CSV fixture’larında; gerçek SQL publication işlemi ayrı yetkilendirilmiş console komutuyla.
- Dört kategori için TR/EN katalog/detail/comparison/search/selection, marka filtresi, 6 sıralama, SQL sayfalama, boş sonuç, unpublished, cross-kind, duplicate, Production ve sitemap; XSS ve bilinmeyen özellik üretmeme testleri mevcut.
- Publisher testi: hatalı kaynak dışlama, yalnız IsPublished değişikliği, benchmark/teknik/provenance hash koruması, tekrar işlem 0 güncelleme, Production reddi.
- DOM’suz comparison-state.js kuralları gerçek dosyadan CPU/GPU/RAM/SSD/HDD/USB için çalıştırıldı; karışık ve desteklenmeyen türler reddedildi.
- Gerçek SQL’e bağlı çalışan Development ve geçici loopback Production sunucularında **157 HTTP kontrolü**, 8 kategori/dil senaryosu geçti. Sıralamalar gerçek benchmark değerleriyle, marka filtresi gerçek SQL markalarıyla, detay ve karşılaştırma gerçek slug’larla doğrulandı.
- Bağımsız önce/sonra SQL snapshot’ı tam olarak 2.716 IsPublished değişikliği, benchmark/provenance/part/schema eşitliği gösterdi.

İlk test koşusunda TR etiket beklentisi dört testte mevcut Veri yok metniyle uyuşmuyordu; beklenti düzeltildi. O sırada paralel build test DLL kilidine takıldı; son build/test sırasıyla yürütüldü ve geçti. Windows Event Log erişim kısıtı için test sürecinde Logging__EventLog__LogLevel__Default=None kullanıldı. Görsel tarayıcı bağlantısı mevcut değildi; screenshot/mobile viewport görsel QA yapılmadı. Mobil yapı Bootstrap responsive grid/table/navbar ve test edilmiş HTML üzerinden doğrulandı.

## 5. Değiştirilen dosyalar

- `PcBenchmark.Core/Services/HardwareContent.cs`
- `PcBenchmark.Importer/Program.cs`
- `PcBenchmark.Importer/StoragePublicationConsole.cs`
- `PcBenchmark.Infrastructure/Services/HardwareCatalog.cs`
- `PcBenchmark.Infrastructure/Services/StorageCatalogPublication.cs`
- `PcBenchmark.Web/Controllers/HardwareController.cs`
- `PcBenchmark.Web/Services/SpecificationRows.cs`
- `PcBenchmark.Web/Views/Hardware/Catalog.cshtml`
- `PcBenchmark.Web/Views/Hardware/Detail.cshtml`
- `PcBenchmark.Web/Views/Home/Index.cshtml`
- `PcBenchmark.Web/Views/Shared/_Layout.cshtml`
- `PcBenchmark.Web/wwwroot/js/comparison-state.js`
- `PcBenchmark.Web/Resources/SharedResource.resx`
- `PcBenchmark.Web/Resources/SharedResource.tr.resx`
- `PcBenchmark.Web/Resources/SharedResource.en.resx`
- `PcBenchmark.Tests/CatalogTests.cs`
- `PcBenchmark.Tests/StorageCatalogTests.cs`
- `PcBenchmark.Tests/StoragePublicationTests.cs`
- Bu rapor: `docs/StorageCatalog-Stage5B.md`.

InitialCreate, mevcut migration ve model snapshot dosyaları değişmedi. **Yeni migration gerekli olmadı.** Yeni proje veya frontend branch değişikliği yapılmadı. Commit/push yok.

## 6. SQL ve test kanıtları

Publication Hardware invariants SHA-256: `0853739E67917C3320F5018415A8EC5731689D2BEA9F7768C53F2EC100B0B943` (önce/sonra aynı; IsPublished bilinçli olarak hariç).
BenchmarkResults SHA-256: `077D091F99EE0FA295453BFEEBB9105A0B4524FF5EB3BB9D036D954795CC632C` (önce/sonra aynı).
Provenance/part SHA-256: `CE4D4C4D1CEAE61FBD07AC28986853F6AD2DC68AAB6C496B68C8F5849B56131A` (önce/sonra aynı).

- `import-output/storage-stage5b/*.storage-publication.json`: dry-run ve transaction sonrası kayıt bazlı yayınlama raporu.
- `import-output/storage-stage5b/live-verification.json`: tam güncellenen ID listesi ve 157 HTTP kontrolü.
- `outputs/storage-stage5b-tests/storage-stage5b.trx`: 180 test sonucu.
- `outputs/storage-stage5b-build.log`, `outputs/storage-stage5b-test.log`: build/test logları.
- Publication öncesi/sonrası bağımsız SQL snapshot’ları proje dışı geçici PcBenchmark-SourceAudit-20261010 klasöründeki storage-before.json / storage-after.json.

## 7. Siteyi açma adresleri

Development sunucusu açık bırakıldı: **https://localhost:7009** ve **http://localhost:5102** (HTTPS’e yönlendirilir). Test için açılan 127.0.0.1:5103 Production süreci kontrol sonunda kapatıldı.

| Kategori | TR katalog | EN katalog |
|---|---|---|
| RAM | https://localhost:7009/tr/hardware/ram | https://localhost:7009/en/hardware/ram |
| SSD | https://localhost:7009/tr/hardware/ssd | https://localhost:7009/en/hardware/ssd |
| HDD | https://localhost:7009/tr/hardware/hdd | https://localhost:7009/en/hardware/hdd |
| USB | https://localhost:7009/tr/hardware/usb | https://localhost:7009/en/hardware/usb |

| Kategori | Gerçek detay örneği | Gerçek karşılaştırma örneği |
|---|---|---|
| RAM | https://localhost:7009/tr/hardware/ram/ram-corsair-vengeance-rgb-ddr5-6000-c30-2x16gb | https://localhost:7009/tr/compare/ram/ram-corsair-vengeance-rgb-ddr5-6000-c30-2x16gb/ram-corsair-vengeance-rgb-ddr5-6400-c32-2x32gb |
| SSD | https://localhost:7009/tr/hardware/ssd/ssd-crucial-t710-m-2-4tb | https://localhost:7009/tr/compare/ssd/ssd-crucial-t710-m-2-4tb/ssd-crucial-t710-m-2-2tb |
| HDD | https://localhost:7009/tr/hardware/hdd/hdd-wd-gold-12tb-2017 | https://localhost:7009/tr/compare/hdd/hdd-wd-gold-12tb-2017/hdd-wd-gold-10tb-2016 |
| USB | https://localhost:7009/tr/hardware/usb/usb-mushkin-ventura-ultra-usb-3-0-240gb | https://localhost:7009/tr/compare/usb/usb-mushkin-ventura-ultra-usb-3-0-240gb/usb-mushkin-ventura-ultra-usb-3-0-60gb |

Sunucu sonradan kapanırsa mevcut https launch profiliyle `dotnet run --project PcBenchmark.Web --launch-profile https` çalıştırılabilir. Bu süreç Development ortamı ve mevcut User Secrets bağlantısını kullanır; kalıcı yapılandırma değişikliği yapılmadı.
