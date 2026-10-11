# PcBenchmark — 8. Aşama: donanım genişletme backend raporu

11 Ekim 2026. Branch: `feature/hardware-expansion`. Başlangıç çalışma ağacı temizdi; branch bulunmadığından fetch edilen `origin/main` (`67edaee`) üzerinden oluşturuldu. `main` üzerine geçilmedi. Commit, push, reset, stash veya migration uygulaması yapılmadı.

## 1. Değişen backend dosyaları

| Alan | Dosyalar |
|---|---|
| Core modeller | `Models/Hardware.cs`, yeni `Models/HardwareExpansion.cs` |
| Core sözleşmeler ve kurallar | `Services/Contracts.cs`, `Services/PcBuildContracts.cs`, `Services/VerifiedCompatibilityService.cs`, yeni `Services/HardwareExpansionContracts.cs` |
| Infrastructure SQL mapping | `Data/PcBenchmarkDbContext.cs`, yeni `Data/HardwareExpansionConfiguration.cs`, `DependencyInjection.cs` |
| Kaynak adaptörleri | yeni `Infrastructure/Import/HardwareExpansionDatasetReader.cs` |
| Infrastructure servisler | `Services/HardwareCatalog.cs`, `Services/PcBuildService.cs`, yeni `Services/HardwareExpansionFactsProvider.cs`, yeni `Services/HardwareExpansionImportService.cs` |
| Önceki importer regresyonu | `Services/StorageSpecificationEnrichment.cs`: audit sorgusu anakartın yalnızca eski dört sütununu seçer; henüz uygulanmamış yeni sütunları okumaz |
| Importer CLI | `Program.cs`, yeni `HardwareExpansionConsole.cs` |
| Web backend | `Controllers/BuilderController.cs`: yeni slotların arama, JSON doğrulama, paylaşım ve ekleme parametreleri |
| Migration | `20261011121211_AddHardwareExpansionSpecifications.cs`, `.Designer.cs`, `PcBenchmarkDbContextModelSnapshot.cs` |
| Testler | yeni `HardwareExpansionTests.cs`, `PcBuilderTests.cs` içindeki artık desteklenen slot ve isteğe bağlı kontrol beklentileri |
| Belgeler/yerel çıktılar | bu rapor, `docs/AddHardwareExpansionSpecifications.sql`, `.gitignore` içinde yalnızca yeni yerel çıktı klasörleri |

Tablodaki Infrastructure, Core ve Importer yolları kendi `PcBenchmark.*` proje köklerine göredir. Hiçbir Razor, CSS, JavaScript, `wwwroot`, layout, navbar veya frontend partial dosyası değiştirilmedi. Mevcut katalog arama, filtre ve sıralama algoritmaları korunmuştur.

## 2. Donanım kategorileri

`HardwareKind` kimlikleri açıkça sabitlendi: Cpu=0, Gpu=1, Ram=2, Ssd=3, **mevcut Motherboard=4**, Hdd=5, Usb=6. Yeni değerler PowerSupply=7, Case=8, CpuCooler=9. SQL'deki string enum saklama biçimi değişmedi.

Yeni kategoriler mevcut `Hardware` modelini kullanır. Benchmark zorunluluğu, sahte puan, rank veya benchmark kaynağı oluşturulmaz. `IHardwareCatalog.SearchPageAsync`, `FindAsync` ve `ResolveBuilderAsync` yeni türleri servis seviyesinde destekler. Mevcut Razor kategori/detail route'ları altı kategoriyle sınırlı bırakıldı; dört kategorinin frontend sayfaları bu aşamanın kapsamında değildir.

## 3. Teknik özellik tabloları

İstenen tüm teknik alanlar nullable tanımlandı. Mevcut tekil adlı `MotherboardSpecification` tablosu yeniden adlandırılmadan dokuz nullable sütunla genişletildi. Yeni tablolar:

- `PowerSupplySpecifications`
- `CaseSpecifications`
- `CpuCoolerSpecifications`
- `HardwareSpecificationEvidence`: ürün/alan bazında kaynak URL'si, gözlem zamanı, doğrulama referansı ve kimlik kanıtı
- `HardwareSpecificationProductReferences`: benchmark kaynaklarından bağımsız ürün kimliği, varyant ve part number listesi

Teknik özellik tablolarında `HardwareId` birincil/yabancı anahtardır. Negatif veya uygun olmayan sıfır ölçümler check constraint ile engellenir; slot/port/bay sayılarında gerçek sıfır desteklenir. Liste alanları EF primitive collection ile JSON saklanır; eksik liste `null` kalır. `NoiseLevelDb` decimal(6,2)'dir. `SupportedMemorySpeeds` açıkça doğrulanmış MT/s değerleri içindir; MHz etiketli veya birimi belirsiz değerler buraya dönüştürülmez. `RadiatorSupport` yer/boyut kısıtlarını koruyabilen metin listesidir.

## 4–6. Kaynaklar, ürün sayıları ve lisanslar

Sayılar sabit GitHub snapshot'larının yerel CSV/JSON araştırmasından gelir; kaynaklar arasında tekilleştirilmiş ürün sayısı değildir. Ham dosyalar `%TEMP%/PcBenchmark-stage8-sources` içinde tutuldu; repoya ürün gövdeleri, fiyat, görsel veya üçüncü taraf açıklama eklenmedi. Scraper çalıştırılmadı.

| Kaynak | Anakart | PSU | Kasa | CPU soğutucu | Lisans beyanı | Upstream / ticari kullanım | ImportAllowed |
|---|---:|---:|---:|---:|---|---|---|
| [docyx/pc-part-dataset](https://github.com/docyx/pc-part-dataset) — indirilebilir CSV, JSON, JSONL | 4.973 | 3.438 | 6.626 | 2.851 | [MIT](https://github.com/docyx/pc-part-dataset/blob/c52a04ca9465c83997ed335f7767b09a2005dd26/LICENSE) | README: PCPartPicker'dan scrape edilmiş veri. Repo MIT beyanı üçüncü taraf veri haklarının aktarımını kanıtlamıyor; ticari veri yeniden kullanım izni doğrulanmadı. | false |
| [iBlessi/pc-builder-parts](https://github.com/iBlessi/pc-builder-parts) — JSON | 16 | 12 | 15 | 0 | [CC BY 4.0](https://github.com/iBlessi/pc-builder-parts/blob/bf3a2c62b9fd1354c6e4425d35ad0d327d9f6304/LICENSE) | TechFuelHQ; üreticiler, TechPowerUp ve Tom's Hardware referansları. Yayıncı ticari kullanıma izin veriyor; upstream hak zinciri ayrı doğrulanmadı. | false |
| [BuildCores OpenDB](https://github.com/buildcores/buildcores-open-db) — ürün başına JSON | 3.701 | 3.300 | 3.804 | 2.413 | [CC BY-NC-SA 4.0 / NOTICE](https://github.com/buildcores/buildcores-open-db/blob/3ff68236937d6b08cb38369921cf053c95d3e4fc/NOTICE.md) | Topluluk/üretici/satıcı referansları; üçüncü taraf içerik hakları ayrı. Ticari kullanım için uygun hak sahiplerinden yazılı grant gerekir; alınmadı. | false |

Attribution: docyx için MIT bildirimi ve kaynak; iBlessi için TechFuelHQ dataset adı, kaynak/lisans bağlantısı ve değişiklik açıklaması; BuildCores için OpenDB katkıcıları, revision/değişiklik açıklaması, lisans ve NOTICE korunmalıdır. BuildCores veritabanı uyarlamaları için ShareAlike koşulları ayrıca değerlendirilir. Hiçbir repository lisansı upstream hakların otomatik kanıtı sayılmadı.

| Snapshot | Revision |
|---|---|
| docyx | `c52a04ca9465c83997ed335f7767b09a2005dd26` |
| iBlessi | `bf3a2c62b9fd1354c6e4425d35ad0d327d9f6304` |
| BuildCores | `3ff68236937d6b08cb38369921cf053c95d3e4fc` |

Adaptörün aldığı açık alan kapsamı:

- docyx: anakart soketi/form factor/bellek slotu/azami bellek; PSU nominal Watt/form factor/verimlilik/modülerlik metni; kasa 3,5" yuvaları; soğutucu tek sayılı dB gözlemleri. Ürün adından DDR, soğutucu tipi, boyut veya soket çıkarılmaz. Gürültü aralığı tek sayıya indirgenmez; bool modülerlik metne tahminle çevrilmez.
- iBlessi: anakartın sekiz alanı; PSU'nun dört alanı; kasanın üç fiziksel alanı. `pcie_5_connectors` eski PCIe konnektör sayısı veya 12VHPWR kanıtı sayılmaz. Kaynağın TDP/TGP + sabit overhead/marj güç kuralı kullanılmaz. `form_factor` içine yazılmış ATX sürümünü form factor ve sürüme ayırmak ayrı alan doğrulaması gerektirir.
- BuildCores: anakartın açık socket/chipset/memory alanları; PSU Watt/sertifika/modülerlik/uzunluk/6+2 PCIe sayısı; kasa board/PSU form factor, GPU/soğutucu limitleri ve drive bay'leri; soğutucu socket/height/radiator/fan alanları. Eksik veya modele tam karşılık gelmeyen alanlar alınmaz. M.2 sayısı NVMe slot sayısı kabul edilmez; tüm schema alanlarının adaptörde materialize edildiği iddia edilmez.

Alan bazında doluluk sayıları ve snapshot SHA256 değerleri yerel Dry Run JSON'unda bulunur. Bunlar doğrulanmış teknik özellik sayısı değildir; bütün indirilen gözlemler `Verified=false` kalır.

Üretici kaynakları da ürün sayfası/datasheet ve CPU destek listesi seviyesinde incelendi:

| Üretici / incelenen örnek | İncelenen ürün | Kapsam | Toplu veri/lisans/ticari izin | ImportAllowed |
|---|---:|---|---|---|
| [MSI MAG B650 TOMAHAWK WIFI](https://www.msi.com/Motherboard/MAG-B650-TOMAHAWK-WIFI/Specification), [CPU destek rehberi](https://www.msi.com/support/technical_details/MB_CPU_Upgrade_Installation) | 1 anakart | soket, chipset, bellek, bağlantılar; model/BIOS bazında CPU listesi ayrı incelenmeli | Tüm katalog sayısı ve indirilebilir lisanslı CSV/JSON doğrulanmadı; upstream MSI; yeniden dağıtım/ticari veri izni belirsiz. Atıf ve izin koşulları ayrıca doğrulanmalı. | false |
| [Corsair RM750x CP-9020285-NA](https://www.corsair.com/us/en/p/psu/cp-9020285-na/rmx-series-rm750x-fully-modular-power-supply-cp-9020285-na) | 1 PSU | sürekli güç, ATX sürümü, ölçüler, sertifika ve kablolar | Toplu lisanslı veri bulunmadı; upstream Corsair; ticari veri yeniden kullanım/attribution koşulları doğrulanmadı. | false |
| [Fractal Meshify 3](https://www.fractal-design.com/products/cases/meshify-series/meshify-3/meshify-3-black-solid/), [radyatör kısıtları](https://support.fractal-design.com/support/solutions/articles/4000217816-meshify-3-radiator-support) | 1 kasa modeli | GPU/soğutucu/PSU ölçüleri, radyatör yerleşimine bağlı kısıtlar | Toplu lisanslı veri bulunmadı; upstream Fractal; ticari veri yeniden kullanım/attribution koşulları doğrulanmadı. | false |
| [Noctua NH-D15](https://www.noctua.at/en/products/nh-d15/specifications) | 1 soğutucu | soket listesi, fiziksel ölçüler ve fan bilgileri | Toplu lisanslı veri bulunmadı; upstream Noctua; ticari veri yeniden kullanım/attribution koşulları doğrulanmadı. | false |

Üretici satırları katalog toplamı değildir, incelenen örnek sayısıdır. Bu sayfalardan SQL'e hiçbir özellik veya ürün aktarılmadı.

## 7. Importer ve Dry Run

`--hardware-expansion-dry-run --manifest <dosya> --report <klasör>` yeni CLI modudur. Yalnızca yerel snapshot okur; ağ toplama, import, yayınlama veya migration komutu sunmaz. Mevcut diğer importer modlarının davranışı korunur.

JSON adaptörleri docyx/iBlessi/BuildCores; CSV ve JSON için ayrıca açık exchange formatı vardır. CSV başlığı:

```text
Id,Kind,Brand,Model,Variant,PartNumbersJson,FieldsJson
```

`FieldsJson`, `ExpansionClaim[]` yapısındadır: Field, Value (JSON scalar/list), SourceUrl, ObservedAt. CSV/JSON kendisine doğrulama veya import hakkı veremez; Verified ve VerificationReference indirilen girdilerde kaldırılır. Exchange kaynak tanımı da izin incelemesi tamamlanana kadar engellidir. Kaynak CSV'nin exchange'e dönüştürülmesi explicit mapping ister; docyx ham CSV doğrudan bu adaptörün girişi değildir.

Kimlik normalizasyonu boşluk/büyük harf ve sınırlı marka alias'ları ile yapılır. Tam model, marka, kategori, varyant ve part number çelişkileri korunur; noktalama veya revision suffix'i silinerek eşleşme zorlanmaz. Belirsiz/tekrarlanan kaynak veya SQL kimliği `ReviewRequired`; benzersiz tam kimlik `ExactMatch`; SQL'de tam kimlik bulunmaması `NotFound` olur. Tek başına farklı modele ait ortak part number kesin eşleşme sağlamaz.

Gerçek SQL Dry Run özeti:

| Kaynak | Aday ürün | ExactMatch | ReviewRequired | NotFound |
|---|---:|---:|---:|---:|
| docyx anakart | 4.973 | 0 | 34 | 4.939 |
| docyx PSU | 3.438 | 0 | 1.799 | 1.639 |
| docyx kasa | 6.626 | 0 | 3.864 | 2.762 |
| docyx soğutucu | 2.851 | 0 | 921 | 1.930 |
| iBlessi dört kategori | 43 | 0 | 0 | 43 |
| BuildCores dört kategori | 13.218 | 0 | 2.037 | 11.181 |
| Toplam | 31.149 | 0 | 8.655 | 22.494 |

Yeni kategorilerde mevcut SQL ürün sayısı sıfırdır; ReviewRequired satırları kaynak içi duplicate/kimlik sorunlarını gösterir. Bunlar SQL ürün eşleşmesi değildir. Farklı kaynak ürünleri bu toplamda birleştirilmez. Güvenle gerçek aktarılabilir ürün: **0**; kaydedilen satır: **0**.

`HardwareExpansionImportService.ImportApprovedAsync` gelecekteki onaylı aktarım için altyapıdır; CLI/API'ye bağlanmadı ve gerçek SQL'de çağrılmadı. Ayrı işlem onayı, exact snapshot'a ait kalıcı `SpecificationDataSource` hak kaydı (ImportAllowed + commercial + upstream + permission reference + geçmiş review zamanı), alan doğrulaması ve yeni ürün için incelenmiş kimlik/slug gerekir. Tek serializable transaction, source/product ve source/product/field unique index'leri, çelişkide overwrite reddi ve tekrar çalıştırmada unchanged sonucu vardır. Yeni onaylı ürünler dahi `IsPublished=false` ve benchmarksız oluşturulur. Bu yol yalnızca sentetik SQLite testlerinde çalıştırıldı.

## 8. PC Builder backend

Mevcut version=1, yalnızca ID taşıyan `PcBuildState` ve localStorage anahtarları korunur. Motherboard/Psu/Case/Cooler zaten DTO'da bulunduğundan format değişikliği veya frontend migration gerekmez. Slot dictionary, ShareQuery ve controller query parser bu ID'leri artık destekler. Pozitif ID, tekil slotlarda tekrarlanan parametre reddi, maksimum 26 farklı ID, kategori kontrolü, yayın durumu ve sunucu tarafında yeniden çözümleme korunur.

Ürün çözümlemesi tek, sınırlandırılmış SQL kimlik sorgusudur. Geçersiz/yayınlanmamış/yanlış türde ürün temizlenir ve BuildInvalidItem döner. Production UserBenchmark ürünlerini dışlar; şema okunması açıldığında yeni ürün kaynaklarının iptal edilmiş/eksik ticari ve upstream hakları da katalog/detail/Builder görünürlüğünü engeller. Compatibility facts ayrı toplu kanıt sorgularıyla çözülür.

Mevcut Builder Razor/CSS/JS değişmedi. Yeni kategori ürünleri bulunmadığından search API boş sonuç döndürür. Yeni kategori görsel sayfaları ve frontend seçim deneyiminin tamamlanması diğer geliştiricinin işidir.

## 9. Uyumluluk motoru

`Compatible`, `Incompatible`, `Unknown`, `NotEvaluated` korunur. CPU/anakart soketi, açık BIOS CPU listesi, DDR türü, toplam RAM modülü ve kapasitesi, anakart/kasa form factor, GPU uzunluğu ve diğer fiziksel boyutlar, soğutucu soketi/yüksekliği, PSU form factor/uzunluğu, doğrulanmış güç ve SATA/NVMe bağlantı/port sayısı kontrol edilir. Aynı RAM/diski birden çok seçmek fiziksel adet hesabına ayrı ayrı girer.

Kanıtlar donanım ID'sine bağlanır. Kaynak hakları, alan doğrulaması, HTTPS URL, doğrulama referansı ve geçmiş gözlem zamanı zorunludur; çelişen kanıtlar Unknown üretir. Stage-6'nın doğrulanmış RAM/depolama alanları yeniden kullanılır; eski nullable SQL sütunları otomatik güvenilir sayılmaz. mATX/Micro ATX, ITX/Mini-ITX ve LGA boşluk biçimleri yalnızca açık alias olarak eşleştirilir.

BIOS açıklaması/chipset eşitliği CPU desteği sayılmaz. Boş/eksik BIOS listesi Unknown'dır; kurulu BIOS için doğrulanmış CPU desteği gerekir. RatedPowerWatts, CPU TDP/PBP/MTP veya kaynağın sabit overhead/marj hesabı güç kararına çevrilmez. Güç kontrolü CPU/GPU doğrulanmış maksimumları, PSU sürekli gücü ve **tam bu build için** doğrulanmış diğer yük gerektirir. Mevcut SQL facts provider böyle bir build yükü kanıtı olmadığı için OtherMaximumLoadWatts=null bırakır; güç sonucu Unknown olur.

Bir tek fiziksel kuralın geçmesi bütün sistemi sertifikalandırmaz. Konnektörler, ortak PCIe/SATA hatları, radyatör/GPU koşullu yerleşimi gibi kapsam dışı belirsizlikler nedeniyle genel başarılı build durumu önceki aşamadaki gibi Unknown kalır; doğrulanmış çatışma varsa Incompatible olur.

## 10. Migration ve çalıştırma sınırı

Migration: **`20261011121211_AddHardwareExpansionSpecifications`**. İncelenebilir incremental idempotent SQL: `docs/AddHardwareExpansionSpecifications.sql`. Script önceki `20261011010123_AddHddUsbSpecifications` migration'ından sonraki değişiklikleri içerir; önceki migration'ların ayrı onayla uygulanmış olması önkoşuldur. Migration geçmişi ve eski anakart tablosu adı korunmuştur. Up işlemleri mevcut Hardware/BenchmarkResults/IsPublished verisine dokunmaz.

Yeni şema okunması varsayılan kapalıdır. Ayrı onaylı migration sonrasında `HardwareExpansion:ReadApprovedSchema=true` etkinleştirilebilir. Şimdi açılmadı. Bu koruma eski SQL'de olmayan yeni sütun/tablolara normal katalog ve Builder isteklerinin erişmesini önler. Migration yalnızca üretildi; `database update`, EnsureCreated veya ürün import işlemi gerçek SQL'de çalıştırılmadı.

## 11. Gerçek SQL değişmezliği

Salt okunur CLI mevcut Development User Secrets bağlantısını kullanır; bağlantı veya secret rapora yazılmaz. Yerel `PcBenchmark` hedefi, ApplicationIntent=ReadOnly, no-tracking ve yalnızca tek SELECT kabul eden `SelectOnlyCommandInterceptor` birlikte kullanılır. ApplicationIntent tek başına write yasağı sayılmaz; interceptor non-query ve SELECT dışı komutları reddeder.

Öncesi/sonrası: Hardware **5.289**, BenchmarkResults **5.289**, IsPublished=true **5.289**. Kategoriler: CPU 1.427, GPU 1.146, RAM 91, SSD 1.023, HDD 990, USB 612. Hardware, benchmark, marka/external reference/part number ve mevcut teknik özellik hash'leri aynı. `DatabaseUnchanged=true`, `SavedRows=0`.

Yerel ayrıntılı rapor: `outputs/hardware-stage8/hardware-expansion-dry-run.json`. Ham teknik değerler rapora gömülmez; yalnızca kategori/alan kapsamı, kimlik sonuçları, lisans metadatası ve audit hash'leri bulunur. Manifest `%TEMP%/PcBenchmark-stage8-sources/manifest.json` içindedir.

## 12. Doğrulama

- `dotnet restore PcBenchmark.slnx`: başarılı.
- `dotnet build PcBenchmark.slnx --no-restore`: başarılı; **0 hata, 0 uyarı**.
- `dotnet test PcBenchmark.slnx --no-build --no-restore`: **326 geçti, 0 başarısız, 0 atlanan**. Yeni genişletme testleri, tüm mevcut katalog ve Builder regresyonları dahil.
- Mevcut beş JavaScript test dosyası Node `--test` ile çalıştırıldı: **32 runner testi geçti**; karşılaştırma scriptlerinin kendi doğrulamaları da başarılı. JS testleri veya frontend kaynakları değiştirilmedi.
- `dotnet-ef migrations has-pending-model-changes`: model ile son migration uyumlu.
- `git diff --check`: başarılı.

Yeni testler enum kimlikleri, nullable/JSON/decimal round trip, SQL mapping, eklemeli migration, üç kaynak ve CSV/JSON exchange okuma, model/part number/varyant/duplicate, hak engelleri, Dry Run değişmezliği, idempotent sentetik onboarding, rollback, slot API/paylaşım, kategori/yayın doğrulaması, Production kaynak kısıtları, kanıt zinciri/çatışması, soket/BIOS/DDR/güç/fiziksel kontrolleri kapsar. İlk sandbox koşusundaki Windows Event Log erişim hataları ortam izinleriyle yeniden çalıştırılarak ayrıldı; nihai test koşusu tamamen başarılıdır.

## 13. Diğer geliştiriciyle çakışma

Korunan frontend dosyalarında değişiklik yoktur. Ortak backend dosyalarında (Hardware, DbContext, HardwareCatalog, BuilderController, Core DTO'ları) olağan merge riski vardır; ilgili diff'ler gözden geçirilmelidir. Katalog filtreleme, arama, sıralama ve responsive tasarım kodu değiştirilmedi. Commit/push yapılmadığı için tüm değişiklikler feature branch çalışma ağacında incelenebilir durumdadır.
