# PcBenchmark 6. Aşama — RAM / SSD / HDD / USB Teknik Özellik Analizi

11 Ekim 2026, `feature/backend`. Önceki 5A/5B değişiklikleri korunmuştur. Yeni proje, commit veya push yoktur.

**Sonuç: mevcut 2.716 ürünün 487'sinde kesin kaynak kimliği bulundu; güvenilirliği ve yeniden kullanım hakkı birlikte doğrulanmış gerçek aktarım adayı sayısı 0'dır.** Kesin kimlik, teknik alan doğrulaması veya lisans izni değildir. Hiçbir gerçek SQL verisi değiştirilmedi.

## Gerçek SQL ve kaynaklar

`localhost/PcBenchmark`, mevcut Development User Secrets bağlantısı kullanıldı. Hardware 5.289; BenchmarkResults 5.289; RAM 91, SSD 1.023, HDD 990, USB 612. RamSpecifications ve SsdSpecifications başlangıç ve bitişte 0 kayıt. CPU/GPU sayıları 1.427/1.146 olarak kaldı.

| İndirilen kaynak / dosya | RAM | SSD | HDD | USB flash | Hariç tutulan | Lisans / veri kökeni | Gerçek import |
|---|---:|---:|---:|---:|---:|---|---|
| [docyx](https://github.com/docyx/pc-part-dataset), `memory`, `internal-hard-drive`, `external-hard-drive` CSV/JSON | 13.553 | 4.677 | 1.754 | 0 | 30 bilinmeyen medya + 690 harici disk | MIT beyanı; README verinin PCPartPicker'dan scrape edildiğini söylüyor. Repository lisansı upstream veri haklarını kanıtlamıyor. | Engelli |
| [iBlessi](https://github.com/iBlessi/pc-builder-parts), `pc-builder-parts.json` | 13 | 15 | 0 | 0 | Diğer kategoriler işlenmedi | CC BY 4.0; TechFuel HQ. İlgili 28 ürünün upstream URL'si yok; üçüncü taraf hakları doğrulanmadı. | Engelli |
| [BuildCores](https://github.com/buildcores/buildcores-open-db), `open-db/RAM/*.json`, `open-db/Storage/*.json` | 4.876 | 2.508 | 967 | 0 | 22 SSHD + 2 belirsiz | CC BY-NC-SA 4.0; topluluk ve satıcı/üretici referansları. Ticari grant ve upstream hakları gerekli. | Engelli |

docyx dosyalarında toplam 20.704 satır/nesne; kabul edilen kategori ürünü 19.984. BuildCores'ta toplam 8.375 nesne; kabul edilen 8.351. iBlessi tüm JSON'da 126 donanım içeriyor; bu aşamada yalnızca 28 RAM/SSD ürünü incelendi. Kaynak kayıtları kaynak bazında sayıldı; farklı veri setlerindeki ürünler bu tablo için birleştirilmedi. Benzersiz SQL donanım sayıları aşağıda HardwareId üzerinden tekilleştirildi.

Ham dosyalar repo dışındadır: `%LOCALAPPDATA%\Temp\PcBenchmark-Storage-Stage6` ve önceki `%LOCALAPPDATA%\Temp\PcBenchmark-SourceAudit-20261010`. Scraper/API toplu ürün taraması çalıştırılmadı; mevcut GitHub dosyaları indirildi, önceki sabit BuildCores arşivinden ilgili klasörler yerelde çıkarıldı. Üretici erişim sınırlamaları aşılmadı. `outputs/storage-stage6` ve test sonuçları `.gitignore` ile yerel tutuldu; rapor JSON'u ham ürün gövdelerini, fiyatları, görselleri ve kaynak teknik değerlerini içermez.

Sabit revision'lar ve son GitHub commit kontrolü:

| Kaynak | Revision | Son commit | Alan doğrulama tarihleri / kaynak eksikleri |
|---|---|---|---|
| docyx | `c52a04ca9465c83997ed335f7767b09a2005dd26` | 23.07.2025 | Ürün bazında upstream URL ve doğrulama tarihi yok |
| iBlessi | `bf3a2c62b9fd1354c6e4425d35ad0d327d9f6304` | 01.10.2026 | RAM/SSD `last_verified`: 24/29.07.2026; 28/28 upstream URL eksik |
| BuildCores | `3ff68236937d6b08cb38369921cf053c95d3e4fc` | 10.10.2026 | Kabul edilen 8.351 üründe 892 upstream URL beyanı, 497 kaynak doğrulama tarihi var; 7.459 URL ve 7.854 tarih eksik |

Bu tarih ve URL beyanları tarafımızdan doğrulanmış alan kanıtı değildir. Gözlem zamanı ile kaynağın `last_verified`/`last_manually_spec_verified_at` zamanı ayrı tutulur. GitHub son commit kontrolü bu üç revision'ın halen son revision olduğunu doğruladı. Dosya ve lisans/README/NOTICE hash'leri yerel source register'dadır.

## Eşleştirme sonuçları

| Kaynak | Kategori | SQL | Kaynak ürün | ExactMatch | ReviewRequired | NotFound |
|---|---|---:|---:|---:|---:|---:|
| docyx | RAM | 91 | 13.553 | 0 | 70 | 21 |
| docyx | SSD | 1.023 | 4.677 | 0 | 541 | 482 |
| docyx | HDD | 990 | 1.754 | 0 | 189 | 801 |
| docyx | USB | 612 | 0 | 0 | 0 | 612 |
| iBlessi | RAM | 91 | 13 | 0 | 0 | 91 |
| iBlessi | SSD | 1.023 | 15 | 0 | 58 | 965 |
| iBlessi | HDD | 990 | 0 | 0 | 0 | 990 |
| iBlessi | USB | 612 | 0 | 0 | 0 | 612 |
| BuildCores | RAM | 91 | 4.876 | 45 | 7 | 39 |
| BuildCores | SSD | 1.023 | 2.508 | 287 | 51 | 685 |
| BuildCores | HDD | 990 | 967 | 155 | 30 | 805 |
| BuildCores | USB | 612 | 0 | 0 | 0 | 612 |

Kaynaklar birleştiğinde her HardwareId için önce çelişkisiz ExactMatch, sonra ReviewRequired, sonra NotFound değerlendirilir. Bir donanım yalnızca bir kez sayılır:

| Kategori | SQL | Benzersiz ExactMatch | ReviewRequired | NotFound | Belirsiz birim hariç potansiyel teknik alan | Güvenli aktarım |
|---|---:|---:|---:|---:|---:|---:|
| RAM | 91 | 45 | 36 | 10 | 362 | 0 |
| SSD | 1.023 | 287 | 333 | 403 | 1.072 | 0 |
| HDD | 990 | 155 | 90 | 745 | 466 | 0 |
| USB | 612 | 0 | 0 | 612 | 0 | 0 |
| Toplam | 2.716 | **487** | **459** | **1.770** | **1.900** | **0** |

Eşleştirme kuralları:

- Kategori ve normalize edilmiş marka aynı olmalıdır. `WD/WDC/Western Digital` gibi açık marka eşdeğerleri dışında farklı markalar birleştirilmez.
- Üretici parça numarası tam korunur; `-`, `/`, bölge/model son ekleri silinmez. UUID/placeholder veya geçersiz parça numaralı adaylar incelemeye gider.
- Tek bir parça numarası adayı veya tam model adayı gerekir. Marka ve aile benzerliği yalnızca ReviewRequired önerisidir.
- Kaynak ve SQL tam modelinin kapasite, RAM kit düzeni, DDR/hız/CL, HDD RPM ve form/arayüz ipuçları yalnızca kimlik çelişkisini yakalamak için kullanılır. Bu ipuçları teknik alanlara yazılmaz.
- Kaynağın açık teknik kapasite/modül/RPM/arayüz bilgisi kimlikle çelişirse aynı parça numarası bile otomatik aktarım için yeterli değildir.
- Çoklu kaynak/SQL kimliği, ortak part number sahipliği ve kaynaklar arası farklı değerler ReviewRequired olur. Farklı kapasite varyantlarının performansı kopyalanmaz.
- SSHD ayrı bir medya türü olduğu için HDD/SSD'ye otomatik atanmadı. docyx harici diskleri USB flash sayılmadı; Hardware.Kind hiçbir import kodunda değiştirilmez.

`outputs/storage-stage6/Storage-Stage6-TR.md` her kategoride 10 farklı gerçek SQL ürünü gösterir. RAM/SSD/HDD için gerçek kesin eşleşmeler; USB için açıkça NotFound örnekleri bulunur. USB eşleşmesi uydurulmadı. Tüm 13.580 kaynak/SQL kararı `storage-dry-run.json` içindedir.

## Potansiyel alanlar ve eksikler

Bu tablo yalnızca kesin kimlik adaylarının açık kaynak alanlarını sayar; değerler doğrulanmış veya aktarılabilir ilan edilmez.

| Kategori | Kaynakta bulunan potansiyel alanlar | Eksik veya engelli alanlar |
|---|---|---|
| RAM (45) | Kapasite 45; DDR türü 45; modül sayısı 45; modül kapasitesi 45; CL 45; form faktörü 45; ECC 45; Registered/Unbuffered 45; voltaj 2 | MT/s 0; voltaj 43 üründe yok. Kaynağın raporladığı MHz 45 üründe belirsiz birim/çıkarım nedeniyle aktarım dışı |
| SSD (287) | Kapasite 287; form faktörü 287; bağlantı bus 287; NVMe protokolü 105; PCIe nesli 106 | Sıralı okuma/yazma, TBW, random IOPS ve DRAM bilgisi bu kesin adaylarda 0; protokol 182, PCIe nesli 181 üründe yok |
| HDD (155) | Kapasite 155; form faktörü 155; bus 155; cache 1 | Yapılandırılmış RPM 0, okuma/yazma 0, CMR/SMR 0; cache 154 üründe yok |
| USB (0) | Yok | Kapasite, standardın orijinal/normalize karşılığı, konnektör, hızlar ve cihaz türü tamamı eksik |

JSON `PotentialUniqueFields=1945` ham alan önerisini sayar; buna **45 ReportedSpeedMhz** dahildir. Bu 45 çıkarılınca **1.900** potansiyel kullanılabilir alan kalır. Hiçbirinin alan doğrulaması ve kaynak kullanım hakkı birlikte tamamlanmadığından güvenli alan/donanım aktarımı yine 0'dır.

[docyx API](https://github.com/docyx/pc-part-dataset/blob/c52a04ca9465c83997ed335f7767b09a2005dd26/API.md) RAM `speed` birimini MHz olarak beyan eder. [BuildCores RAM şeması](https://github.com/buildcores/buildcores-open-db/blob/3ff68236937d6b08cb38369921cf053c95d3e4fc/schemas/RAM.schema.json) de MHz ve ürün adından ipuçlarını belirtir. Bu sayıların MT/s olduğu varsayılmadı. docyx kapasitesi yalnızca açık `modules` alanlarının çarpımından hesaplandı; model adından üretilmedi. SSD `cache` sayısı DRAM varlığına dönüştürülmedi. BuildCores ürün adında yazan RPM/okuma/yazma hızları çıkarılmadı.

## Resmî üretici kaynak araştırması

Bu adresler alan ve izin araştırması içindir; sayıları dataset eşleştirme toplamlarına dahil değildir. Bu kataloglar toplu indirilmedi veya scrape edilmedi.

| Üretici | Resmî katalog / indirilebilir belge | Kullanım koşulu / durum |
|---|---|---|
| Kingston RAM | [Memory Finder, spec sheet PDF bağlantıları](https://www.kingston.com/en/memory?memorytype=desktop+and+laptop+memory) | [Legal Statement](https://www.kingston.com/en/company/legal-statement): içerik yeniden kullanımı için Kingston temsilcisinin izni gerekir |
| Corsair RAM | [Vengeance ürün sayfası](https://www.corsair.com/us/en/p/memory/cmk32gx5m2b6000z30/vengeance-32gb-2x16gb-ddr5-dram-6000mhz-c30-memory-kit-black-cmk32gx5m2b6000z30) | [Terms of Use](https://www.corsair.com/us/en/s/terms-of-use): ticari yeniden yayımlama/çıkarım için yazılı izin kısıtları; tarama yapılmadı |
| Crucial RAM | [Basics indirilebilir SKU/DDR/MT/s/CL/voltaj flyer](https://content.crucial.com/content/dam/crucial/dram-products/basics/flyer/crucial-basics-memory-productflyer.pdf) | Belge all rights reserved; Crucial doğrudan koşul sayfasına erişim doğrulanamadı. [Micron Terms](https://www.micron.com/legal/terms-of-use) ticari yeniden kullanım hakkını kanıtlamaz; uygulanabilir Crucial veri izni gerekir |
| G.Skill RAM | [Ürün specification kataloğu](https://www.gskill.com/specification) | [Legal Information](https://www.gskill.com/legal): açık ticari veri yeniden yayımlama izni doğrulanmadı; belirli SKU sayfasına erişim başarısız, erişim aşılmadı |
| Samsung SSD | [İndirilebilir SSD documents](https://semiconductor.samsung.com/consumer-storage/support/documents/) / [970 EVO datasheet](https://download.semiconductor.samsung.com/resources/data-sheet/Samsung-NVMe-SSD-970-EVO-Data-Sheet_Rev.1.0.pdf) | [Legal](https://semiconductor.samsung.com/legal/): belgeler için açık veri lisansı yok; ilgili kullanım izni gerekir |
| Western Digital HDD | [WD Gold PDF](https://documents.westerndigital.com/content/dam/doc-library/en_us/assets/public/wd/product/internal-storage/wd-gold/data-sheet-wd-gold-hdd.pdf) | [Terms of Use](https://www.westerndigital.com/legal/terms-of-use): ticari yeniden yayımlama için yazılı izin gerekir |
| Seagate HDD | [BarraCuda model bazlı product manual PDF](https://www.seagate.com/www-content/product-content/barracuda-fam/barracuda-new/en-us/docs/100804187d.pdf) | [Website Terms](https://www.seagate.com/legal/website-use-terms-and-conditions/): açık ticari toplu veri yeniden yayımlama izni doğrulanmadı |
| Kingston SSD/USB | [KC3000 PDF](https://www.kingston.com/datasheets/KC3000_en.pdf) / [HyperX Savage PDF](https://www.kingston.com/datasheets/hxs3_us.pdf) | Kingston izin şartı; kapasiteye özel ayrı performans değerleri mevcut, tüm varyantlara ortak hız kopyalanamaz |
| Crucial SSD | [P5 Plus PDF](https://eu.crucial.com/content/dam/crucial/archive/ssd/p5-plus/b2c/crucial-P5-plus-productflyer-consumer.pdf) | SKU ve kapasite bazlı değerler mevcut; yeniden yayımlama izni henüz doğrulanmadı |
| SanDisk USB | [Extreme PRO USB PDF](https://documents.sandisk.com/content/dam/asset-library/en_us/assets/public/sandisk/product/usb-flash/extreme-pro-usb-3-1/data-sheet-extreme-pro-usb-3-1.pdf) | [Terms of Use](https://www.sandisk.com/en-gb/legal/terms-of-use): açık ticari veri yeniden kullanım hakkı doğrulanmadı |
| Samsung USB | [USB Memory Brochure](https://download.semiconductor.samsung.com/resources/brochure/Samsung_USB_Memory_Brochure_10129597011023.pdf) | Samsung izin ve varyant doğrulaması gerekir |

Resmî olmak teknik kanıt için yararlıdır; veri yayımlama izni yerine geçmez. [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) ticari kullanıma izin verir ancak atıf, lisans bağlantısı, değişiklik beyanı ve diğer gerekli hakların değerlendirilmesini ister. iBlessi için lisans beyanı üçüncü taraf hak zincirini doğrulamıyor. [BuildCores licensing guide](https://github.com/buildcores/buildcores-open-db/blob/3ff68236937d6b08cb38369921cf053c95d3e4fc/docs/licensing/README.md) ticari kullanım için yetkili hak sahibinin yazılı grant'ini ve gereken katkıcı izinlerini açıkça ister; hazır sözleşme şablonu imzalanmış izin sayılmaz. Ordinary product facts üzerindeki haklarla kod, derleme/veritabanı hakları ve üçüncü taraf belge/görsel hakları birbirine karıştırılmadı.

## Model, provenance ve migration

- Mevcut RamSpecifications: CapacityGb, MemoryType, SpeedMtPerSecond, ModuleCount korunur.
- Mevcut SsdSpecifications: CapacityGb, Interface, FormFactor, ReadMegabytesPerSecond, WriteMegabytesPerSecond korunur. Yeni bus/protokol değerleri eski tek Interface alanına sıkıştırılmaz.
- Yeni HddSpecifications: mevcut HardwareId PK/FK, nullable CapacityGb, Rpm, ConnectionBus, CacheMb, FormFactor, Read/WriteMegabytesPerSecond, RecordingTechnology.
- Yeni UsbSpecifications: mevcut HardwareId PK/FK, nullable CapacityGb, UsbStandard, UsbStandardOriginal, Connector, Read/WriteMegabytesPerSecond, DeviceClass. Bu sınıf Hardware.Kind değiştirmez.
- Yeni SpecificationDataSources: kaynak adı/URL, lisans/URL, revision/hash, atıf/değişiklikler, ImportAllowed, commercial/upstream doğrulamaları, yazılı izin referansı ve hak inceleme tarihi. SQL check constraint izin alanları olmadan ImportAllowed=true kabul etmez.
- Yeni StorageFieldObservations: HardwareId, SourceId, ProductId, Field, Value, Unit, SourceUrl, ObservedAt, Verified, VerificationReference, IdentityEvidence. `(HardwareId, SourceId, ProductId, Field)` unique index; farklı kaynaklar ayrı kalır.

RAM ek alanları ve SSD PCIe/protokol/TBW/IOPS/DRAM alanları nullable alan gözlemleriyle şimdiden temsil edilir; bilinmeyen için satır yoktur. RAM için ileride nullable ModuleCapacityGb, CasLatency, Voltage, FormFactor, Ecc, Registration; SSD için nullable ConnectionBus, Protocol, PcieGeneration, Tbw, RandomReadIops, RandomWriteIops ve DramCache typed kolonları değerlendirilebilir. Şimdiki boş tablolara gereksiz kolon eklenmedi; provenance alanları aynı veri için kanıtsız teknik sütun doldurmayı engeller.

Yeni migration'lar:

1. `20261010213429_AddStorageSpecificationEvidence`: iki kaynak/alan kanıtı tablosu.
2. `20261011010123_AddHddUsbSpecifications`: iki HDD/USB projection tablosu.

`outputs/storage-stage6/storage-migrations.sql` önceki AddHardwareCsvImportSupport sonrasından başlayan **idempotent SQL scriptidir**; sadece dört yeni tablo/index/FK/check ve EF migration geçmişi için standart script ifadeleri içerir. **Script çalıştırılmadı.** InitialCreate ve AddHardwareCsvImportSupport migration dosyaları değiştirilmedi; güncel model snapshot EF tarafından güncellendi. `migrations has-pending-model-changes`: model farkı yok.

Yeni tablolara katalog okuması varsayılan kapalıdır: `StorageSpecifications:ReadApprovedEvidence=false` (varsayılan). Mevcut veritabanında yeni tablolar olmadan katalog/detay/karşılaştırma çalışır. Flag yalnızca iki migration ve izinler ayrı onaylandıktan sonra açılabilir. Razor yalnızca Verified alanları ve izinli source kayıtlarını gösterir; çelişkili değerler gösterilmez. Eksik detay/karşılaştırma alanı TR'de “Veri bulunmuyor” gösterir. Production UserBenchmark görünürlük politikası ve IsComparable=false yaklaşımı değişmedi; kazanan/yüzdesel üstünlük hesaplanmadı.

## Import altyapısı ve ayrı gerçek aktarım planı

Mevcut Importer'a `--storage-spec-dry-run --manifest <local-inputs.json> --report outputs/storage-stage6` eklendi. Manifest yalnızca adapter, yerel Path, sabit Revision içerir; bağlantı secret'ları rapora çıkmaz. `docyx` CSV/JSON, `iblessi` JSON, `buildcores` JSON ve yerel inceleme için `reviewed-csv`/`reviewed-json` okunur. Okuma async, CancellationToken destekli, boyut/kimlik/CSV/JSON duplicate property kontrolleri ile sınırlıdır. Hiçbir adapter internet taraması veya kullanım izni verme işlemi yapmaz.

Servis `ImportApprovedAsync` altyapısı test amacıyla ve ileride ayrı onay için hazırdır; **bu aşamanın CLI'sinde gerçek storage specification import komutu yoktur**. Ayrı onay, Input ImportAllowed=true, exact snapshot hash/revision/lisans/atıf ile eşleşen kalıcı rights kaydı ve alan bazlı Verified/kanıt referansı birlikte gereklidir. Native kaynakların tamamı ImportAllowed=false döner; otomatik izin verme yoktur.

Gelecek onaylı aktarımda Serializable transaction içinde kimlikler tekrar sorgulanır, batch SaveChanges yapılır, tüm çalışma sonunda tek commit olur. Gecikmiş çelişkide önceki batch'ler de rollback edilir. Benzersiz alan index'i ve mevcut gözlem kontrolü aynı import tekrarında yeni satır oluşmasını engeller. Mevcut dolu farklı değer üzerine yazılmaz. Uygun RAM/SSD alanları mevcut tablolarına; HDD/USB alanları yeni nullable tablolarına projekte edilir. Bus/protokol ve ek alanlar ayrı kanıt satırlarında kalır. Benchmark, Hardware kimliği, UpdatedAt, IsPublished ve kaynak benchmark kayıtları değiştirilmez; yeni Hardware oluşturulmaz.

Gerçek aktarım öncesinde gerekenler:

1. Kaynak release'i ve ticari/yeniden yayımlama kapsamı için hak zinciri; gerekiyorsa yetkili taraflardan yazılı izin.
2. 487 kimlik adayında MPN/kapasite/modül/platform/arayüz doğrulaması ve her alan için birincil belge/SKU/sayfa kanıtı; topluluk/satıcı verified işareti tek başına yeterli değil.
3. RAM hız birimi ve JEDEC/XMP/EXPO profili; HDD için gerçek yapılandırılmış RPM/CMR/SMR; USB için kapasite, konnektör ve flash/harici SSD ayrımı.
4. Atıf, lisans URL ve dönüştürme beyanının gösterim/yeniden dağıtım planı; BuildCores için NC-SA yükümlülüklerini değiştiren izin varsa açık kapsamı.
5. Migration/script ve gerçek import için kullanıcının **ayrı onayı**. Bu rapor bir izin kaydı değildir.

## Dry run, testler ve SQL değişmezliği

Restore başarılı. Solution build 0 hata / 0 uyarı. **218 test başarılı, 0 başarısız, 0 atlanan**; 38'i yeni StorageSpecificationTests, önceki 180 test korunuyor. Yeni testler RAM kit/hız/CL, SSD kapasite, HDD RPM, USB nesil/orijinal değer, tam MPN, gerçek şemalı CSV/JSON, null/eksik alanlar, duplicate, çoklu kaynak, rights/hash gate, cancellation, salt okunurluk, idempotency ve geç çelişkide tüm transaction rollback'ini kapsar. Yazma testleri sadece geçici SQLite'da çalışır; gerçek SQL yazımı yoktur.

Gerçek docyx CSV + iBlessi/BuildCores JSON dry run ile docyx JSON dry run'ın 13.580 ürün/kaynak kararı ve kategori sonuçları aynı: `csv-json-parity.json`. DatabaseUnchanged=true; SavedRows=0; SafelyImportableHardware=0.

Gerçek SQL üzerindeki 26 HTTP kontrolü: dört kategori için TR/EN katalog, detay ve karşılaştırma; CPU/GPU katalog regression. Hepsi 200; migration olmadan yeni şemaya sorgu gönderilmedi. Tüm testlerde Production/unpublished/TR/EN/arama/sıralama/kategori ayrımı kontrolleri de geçti. Görsel mobil screenshot QA yapılmadı; mevcut Bootstrap/Razor tasarımına CSS/layout değişikliği eklenmedi.

Bağımsız SQL önce/sonra snapshot'ları tüm Hardware, BenchmarkResults, PartNumbers, ExternalReferences ve eski schema kolonlarında birebir eşittir. Donanım hash'i:

`97E6675727B6F2B74BA1D356AF5F07A589B4CE3A759DB6D59B591AF5DA802DD3`

Benchmark hash'i:

`077D091F99EE0FA295453BFEEBB9105A0B4524FF5EB3BB9D036D954795CC632C`

Yeni dört tablo SQL'de yok; yeni migration'lar uygulanmadı. Uygulanmış migration'lar yalnızca InitialCreate ve AddHardwareCsvImportSupport. Publication count 5.289 olarak aynı kaldı; Production kaynak engeli bu sayıya rağmen çalışır.

Yerel Development sunucusu `https://localhost:7009` / `http://localhost:5102` üzerinde açıktır; dört kategori `/tr/hardware/ram|ssd|hdd|usb` ve `/en` karşılıklarıdır. Yeni evidence okuması kapalı, veriler halen gerçek SQL katalog kayıtlarıdır.

## Dosya kapsamı

6. aşama **26 dosyada** değişiklik içerir: 12 mevcut dosya ve 14 yeni dosya. Git çalışma ağacında 5A/5B'den kalan commit edilmemiş değişiklikler de vardır; yalnızca 14 değiştirilmiş dosya şeklinde toplam verilmemelidir. `git status --untracked-files=all` toplam 61 dosya gösteriyor: 21 izlenen değişiklik ve 40 izlenmeyen dosya. Bunların 46'sı kaynak/dokümantasyon, 15'i önceki yerel çıktıdır; yeni aşamanın yerel çıktıları ignore edilir. Önceki dosyalar silinmedi veya tekrar oluşturulmadı. Ayrıntılı güncel git envanteri yerel `workspace-state.json` içindedir.

14 yeni dosya:

| Dosya | Amaç |
|---|---|
| `PcBenchmark.Core/Models/StorageSpecificationEvidence.cs` | Kimlik, claim, dataset, source ve gözlem modelleri |
| `PcBenchmark.Core/Models/StorageSpecifications.cs` | Nullable HDD/USB modelleri |
| `PcBenchmark.Core/Services/StorageSpecificationMatcher.cs` | Varyant/MPN/marka eşleştirme ve USB normalizasyonu |
| `PcBenchmark.Importer/StorageSpecificationConsole.cs` | SELECT-only CLI ve Türkçe rapor |
| `PcBenchmark.Infrastructure/Data/StorageEvidenceConfiguration.cs` | EF tablo/index/check/FK yapılandırması |
| `PcBenchmark.Infrastructure/Import/StorageDatasetReader.cs` | CSV/JSON kaynak adapter'ları |
| `PcBenchmark.Infrastructure/Services/StorageEvidenceVisibility.cs` | Varsayılan kapalı evidence okuma ayarı |
| `PcBenchmark.Infrastructure/Services/StorageSpecificationEnrichment.cs` | Analiz/audit ve ayrı onaylı transaction altyapısı |
| `PcBenchmark.Infrastructure/Migrations/20261010213429_AddStorageSpecificationEvidence.cs` | Provenance migration |
| `PcBenchmark.Infrastructure/Migrations/20261010213429_AddStorageSpecificationEvidence.Designer.cs` | EF generated target model |
| `PcBenchmark.Infrastructure/Migrations/20261011010123_AddHddUsbSpecifications.cs` | HDD/USB migration |
| `PcBenchmark.Infrastructure/Migrations/20261011010123_AddHddUsbSpecifications.Designer.cs` | EF generated target model |
| `PcBenchmark.Tests/StorageSpecificationTests.cs` | 38 yeni test |
| `docs/StorageSpecifications-Stage6.md` | Bu rapor |

12 mevcut dosyada 6. aşama değişikliği: `.gitignore`; `PcBenchmark.Core/Models/Hardware.cs`; `PcBenchmark.Importer/Program.cs`; `PcBenchmark.Infrastructure/Data/PcBenchmarkDbContext.cs`; `PcBenchmark.Infrastructure/DependencyInjection.cs`; `PcBenchmark.Infrastructure/Migrations/PcBenchmarkDbContextModelSnapshot.cs`; `PcBenchmark.Infrastructure/Services/HardwareCatalog.cs`; `PcBenchmark.Web/Services/SpecificationRows.cs`; üç `SharedResource*.resx`; `PcBenchmark.Web/Views/Hardware/Detail.cshtml`.

Navbar, home, katalog markup, JS ve CPU/GPU enrichment dosyalarındaki önceki değişiklikler korunmuştur; bu aşamada frontend branch'ine geçilmedi veya o branch'e yazılmadı.

**“Mevcut 2.716 RAM/SSD/HDD/USB kaydının kaçına güvenilir ve yeniden kullanım hakkı doğrulanmış teknik özellik aktarabiliriz?” — Bugün 0.** 487 kesin kimlik ve 1.900 belirsiz birim hariç potansiyel alan, yazılı hak/alan doğrulamasından sonra yeniden değerlendirilecek aday kapsamıdır; izin yerine geçmez.
