# PcBenchmark 5A/5C — CPU/GPU teknik özellik kaynak analizi

10 Ekim 2026 · `feature/backend` · salt okunur analiz.

**Sonuç:** İlk gerçek SQL aktarımına şu anda uygun donanım sayısı **0**. Kimlik eşleşmeleri teknik alanların potansiyelini gösterir; lisans zinciri ve alan doğrulaması tamamlanmış import onayı değildir. İlk pilot için **iBlessi’den 27 CPU kimliği** adaydır; 21’inde satır düzeyinde kaynak adresi vardır. GPU pilotu için bu kaynakta kesin eşleşme yoktur.

## SQL envanteri ve yöntem

SQL Server Development User Secrets üzerinden okundu; bağlantı metni rapora yazılmadı. Ayrı araç `ApplicationIntent=ReadOnly`, `AsNoTracking` ve mevcut `SelectOnlyCommandInterceptor` kullandı. SELECT dışındaki komutları engelleyen araçta SaveChanges, migration veya import çağrısı yoktur. ApplicationIntent tek başına yetkilendirme sınırı değildir; asıl uygulama kısıtı SELECT denetimi ve yazma çağrısı bulunmamasıdır.

| Envanter | Sayı |
|---|---:|
| Hardware / BenchmarkResults | 5.289 / 5.289 |
| CPU / GPU | 1.427 / 1.146 |
| CpuSpecifications / GpuSpecifications | 0 / 0 |
| HardwarePartNumbers | 2.365 |

Her kaynak, SQL’deki 2.573 CPU/GPU kaydının tamamı için ayrı değerlendirildi; toplam 10.292 sonuç satırı üretildi. Sayılar kaynak satırı değil, benzersiz SQL HardwareId sayısıdır. Kaynaklar arasında örtüşme vardır; kesin eşleşme sayıları toplanarak benzersiz donanım sayısı hesaplanamaz.

- **ExactMatch:** aynı tür, marka ve normalize edilmiş tam model; varsa parça numarası uyumu, tek kaynak adayı ve mobil/masaüstü göstergesi uyumu. Normalizasyon yalnızca büyük/küçük harf, marka öneki, boşluk/ayraç ve GPU için GeForce/Radeon adlandırma öneklerini eşitler. K/KF/KS, F, X/X3D/X3D2, Ti/Super/XT/XTX, kapasite, OC, Plus, Founders Edition ve kart serisi sözcükleri korunur.
- **ReviewRequired:** birden çok aday, model/MPN farkı, mobil belirsizliği, yalnızca aile/model numarası benzerliği veya genel GPU ile referans/AIB kart ayrımı. CPU inceleme adayları aynı markayla sınırlandırıldı. GPU aile önerileri farklı kart üreticilerini ayrı adlarıyla tutar; bu satırlardan özellik doldurulmaz.
- **NotFound:** bu yerel snapshot ve aday kurallarıyla eşleşme bulunmadı. Kaynakta bulunmadığının evrensel kanıtı değildir; özellikle CPU içermeyen gpu-specs-kr için CPU sonucu kapsam yokluğudur.

Parça numarası sağlayan tek kaynak BuildCores; 239 kesin eşleşme MPN + marka + tür + tam model ile desteklenir. Parça numarası farklılığı paket/tray farkı olsa bile kendiliğinden kabul edilmedi. Genel AMD/NVIDIA GPU kimliğine belirli bir kartın VRAM, güç, boyut veya saat değerleri taşınmadı. ExactMatch üretici ürün sayfasına karşı bütün teknik değerlerin doğrulandığı anlamına gelmez.

## Kaynak başına sonuç tablosu

| Kaynak | Dosyada CPU | Dosyada GPU | Kesin CPU | Kesin GPU | İnceleme CPU / GPU | NotFound CPU / GPU | Gerçek import uygun |
|---|---:|---:|---:|---:|---:|---:|---:|
| docyx | 1.413 | 6.636 | 405 | 1 | 320 / 952 | 702 / 193 | 0 |
| iBlessi | 30 | 25 | 27 | 0 | 3 / 92 | 1397 / 1054 | 0 |
| jaeseok614 | 0 | 1.837 | 0 | 169 | 0 / 889 | 1427 / 88 | 0 |
| buildcores | 789 | 3.865 | 270 | 2 | 159 / 917 | 998 / 227 | 0 |

İnceleme toplamları: docyx **1.272**, iBlessi **95**, gpu-specs-kr **889**, BuildCores **1.076**. Her kaynakta CPU durumları 1.427’ye, GPU durumları 1.146’ya tamamlanır.

## Alanlar, eksikler, lisans ve önerilen yöntem

| Kaynak | Kesin eşleşmelerde mevcut şemaya doldurulabilir alanlar | Eksikler / dikkat | Lisans ve veri kökeni | Güncellik | Önerilen import |
|---|---|---|---|---|---|
| docyx | CPU: Cores 405; BaseClockGhz 405; BoostClockGhz 210. GPU: VramGb 1. | CPU Threads/Socket yok. GPU MemoryBusBits/MemoryType/güç yok. CPU TDP 405 ayrı alana alınmalı. | Repository MIT; PCPartPicker’dan derlenmiş veri. Üçüncü taraf ticari yeniden dağıtım hakkı kanıtlanmadı: **engelli**. | README ve commit: 23.07.2025. Satır doğrulama tarihi yok. | Yerel JSON adaptörü yalnızca analiz; yazılı veri hakları sonrası satır/alan doğrulaması. |
| iBlessi | CPU: Cores, Threads, BoostClockGhz, Socket alanlarının her biri 27. GPU: 0. | BaseClockGhz yok. tdp_w Intel K/KF için MTP, diğer satırlarda farklı güç anlamları taşıyor. GPU ölçüleri belirli AIB ürününden gelebiliyor. | Veri için açık CC BY 4.0, TechFuelHQ atfı gerekli. Üretici, mağaza ve inceleme kaynakları karışık; alt kaynak hakları ayrıca doğrulanmalı: **Production kapalı**. | v2.1.1; düzeltme 29.09.2026, commit 01.10.2026. CPU last_verified tarihleri 09.06–29.07.2026; repository düzeltmesi ürünün yeniden doğrulandığını göstermiyor. | İlk pilot adayı: 27 CPU; önce 21 kaynak adresli satır ve 6 adresi eksik satır için doğrulama, sonra lisans/alan kapısı. |
| gpu-specs-kr | GPU: MemoryBusBits 169; MemoryType 93. CPU: 0. | memory_size_gb tüm 1.837 satırda null: VramGb 0. Karma bellek türleri/range değerleri reddedildi. TDP 158, base 89, boost 22 ayrı nullable alan adayları. | Repository kodunda LICENSE bulunmadı. README veri kökenini Wikipedia CC BY-SA 4.0 olarak belirtiyor. Atıf/revizyon ve türev veritabanı ShareAlike planı eksik: **engelli**. | Dosyada 1.837; README’de eski 1.833 sayısı var. Tüm satır güncellemeleri 04.10.2026. | Kod kopyalamadan yerel JSON adaptörü; önce parse düzeltmesi, sayfa revizyonu/katkı atfı ve CC BY-SA kapsamı. |
| BuildCores | CPU: Cores/Threads/BaseClockGhz/Socket 270, BoostClockGhz 257. GPU: VramGb/MemoryBusBits/MemoryType 2. | Cache, P/E çekirdekleri, bellek/PCIe, iGPU ve kart ayrıntıları mevcut şemada yok. GPU memory_bus 2.550 satırda 0, bir satırda eksik: bilinmeyen, kullanılmaz. | Veri CC BY-NC-SA 4.0; ticari kullanım için ayrı yazılı hak gerekir. Topluluk ve üçüncü taraf içerik hakları ayrıca korunur: **ticari import engelli**. | Sabit commit 10.10.2026; repository tarihi her satırın doğrulandığı tarih değildir. | Yazılı ticari izin sonrası UUID JSON + MPN adaptörü; izin kapsamı dosya/alan/batch bazında saklanmalı. |

CPU PowerWatts ve GPU PowerWatts için otomatik doldurma sayısı **0**: TDP, Intel Processor Base Power/Maximum Turbo Power, PPT ve GPU TGP aynı metrik değildir. PowerReportedWatts yalnızca kaynak etiketini koruyan ara gözlemdir; mevcut tabloya aktarılmaz. Tablodaki alan sayıları mevcut alanlar null olduğu için gerçek potansiyel boş alan doldurma sayılarıdır.

### İndirilebilir dosyalar ve alan kapsamı

| Kaynak | Snapshot dosyaları | Alan kapsamı |
|---|---|---|
| docyx | data/json/cpu.json; data/json/video-card.json; data/csv/cpu.csv; data/csv/video-card.csv; JSONL karşılıkları ve dağıtım ZIP dosyaları repository’de mevcut. JSON/CSV/JSONL CPU/GPU dosyaları indirildi; ZIP gerekmiyor. | CPU name, price, core_count, core_clock, boost_clock, microarchitecture, tdp, graphics. GPU name, price, chipset, memory, core_clock, boost_clock, color, length. Kaynak ürün URL/MPN yok; bazı GPU adları yalnız PULSE/OC gibi eksik adlar. Fiyatlar import kapsamına alınmaz. |
| iBlessi | pc-builder-parts.json (CPU 30, GPU 25; diğer kategorilerle toplam 126). | CPU vendor/model, cores/threads, boost_ghz, tdp_w, socket, ram_type, supported_chipsets. GPU vendor/model, vram_gb, tgp_w, length_mm, pcie. last_verified, source, notes/tier alanları var; fiyat yok. notes/tier teknik özellik ve benchmark sayılmaz. |
| gpu-specs-kr | data/gpu_specs.json; data/gpu_specs.csv; data/schema.json. | name/manufacturer, architecture/gpu_chip, release_date/year, memory_size/type/bus/bandwidth/clock, gpu/boost_clock, shaders/TMUs/ROPs, tdp/process_node/transistors/die_size, source_page/url, collected_at/last_updated_at ve normalize alanlar. Bozuk hücreler ve birleşik türler mevcut. |
| BuildCores | open-db/CPU/*.json; open-db/GPU/*.json; schemas/CPU.schema.json ve GPU.schema.json. Resmî tek bir toplu CPU/GPU CSV bulunmadı; sabit commit tar.gz’den yalnız bu JSON dosyaları çıkarıldı. | CPU cores.total/performance/efficiency/threads, P/E clocks, cache, socket, microarchitecture, coreFamily, tdp/ppt, iGPU, ECC/lithography/memory, metadata ve identifiers. GPU chipset/chipset_manufacturer, clock/memory/bus/tdp/interface, boyut/slot, soğutma/bağlantılar, metadata/MPN ve identifiers. |

CSV ve JSON kayıt sayıları bağımsız sayımla eşit bulundu: docyx 1.413/6.636; gpu-specs-kr 1.837. Bunlar dosya satırı sayılarıdır; yinelenen/eksik isimli satırlar dahil edilmiştir. Normalize marka/model anahtar sayıları docyx CPU/GPU 961/3.536, gpu-specs-kr GPU 1.824, BuildCores CPU/GPU 708/3.814; bunlar doğrulanmış benzersiz ürün sayısı olarak kullanılmamalıdır.

### Ticari hakların değerlendirilmesi

Repository’nin açık olması, indirilebilmesi veya kodunun MIT olması kaynak veritabanının haklarını temizlemez. Bu rapor hakların doğrulanmadığı yerde teknik import kapısını kapatır; genel ürün olgularının her durumda telif korumasında olduğu sonucunu çıkarmaz. [CC BY 4.0 hukuk metni](https://creativecommons.org/licenses/by/4.0/legalcode.en), lisans verenin yalnız yetkili olduğu hakları verebildiğini ve atıf/değişiklik bildirimi şartlarını açıklar.

[docyx README](https://github.com/docyx/pc-part-dataset) PCPartPicker kökenini, [MIT dosyası](https://github.com/docyx/pc-part-dataset/blob/main/LICENSE) repository lisansını gösterir. PCPartPicker kullanım koşulları bu çalışmada okunamadı; yasak veya izin varmış gibi sonuç çıkarılmadı. Hak zinciri doğrulanamadığı için gerçek aktarım engellenir.

[iBlessi README](https://github.com/iBlessi/pc-builder-parts) verinin CC BY 4.0 olduğunu ve kaynakların karışık olduğunu bildirir. 55 CPU/GPU satırının 43’ünde source var; 12’sinde yok. Kesin 27 CPU’nun 21’i mağaza URL’sine, 6’sı kaynak adresi olmayan eski satıra dayanıyor. Lisans kapsamı ve üretici/mağaza veritabanı hakları doğrulanmadan bu satırlar Production’a açılmaz. Gerekli atıf: TechFuelHQ PC Builder Parts Dataset (CC BY 4.0), https://techfuelhq.com/tools/pc-builder/ ; uyarlama/değişiklik bilgisi ve lisans bağlantısı korunmalı.

[gpu-specs-kr README](https://github.com/jaeseok614/gpu-specs-kr) Wikipedia kökenini bildiriyor. CC BY-SA ticari kullanımı kategorik olarak yasaklamaz; [hukuk metnindeki](https://creativecommons.org/licenses/by-sa/4.0/legalcode.en) atıf, uyarlama ve veritabanı hükümlerinin bu kullanıma uygulanması değerlendirilmeli. source_url alanlarının tamamı null; source_page başlığı var fakat revizyon/katkı kimliği yok. Sayfa başlığı tek başına tam lisans uyumunu kanıtlamaz. Kod lisansı ayrıca bulunmadığı için crawler/backend kodu kopyalanmadı veya çalıştırılmadı.

[BuildCores NOTICE](https://github.com/buildcores/buildcores-open-db/blob/main/NOTICE.md) mevcut/yeni tüm veri için CC BY-NC-SA kapsamını, [ticari lisans rehberi](https://github.com/buildcores/buildcores-open-db/blob/main/docs/licensing/README.md) yazılı izin yolunu açıklar. BuildCores yalnız sahip olduğu/yetkilendirildiği hakları verebilir. Fotoğraf/logo/manual veya mağaza içerikleri dataset lisansıyla otomatik serbest hale gelmez. Bu çalışmada scraping çalıştırılmadı; yalnız yayınlanmış dosyalar indirildi.

## Şema yeterliliği ve migration önerisi — uygulanmadı

Gerçek INFORMATION_SCHEMA kolonları kodla karşılaştırıldı: CPU altı nullable alan, GPU dört nullable alan; saatlerde decimal(6,3), GPU VramGb ve PowerWatts int. Şema temel özellikler için kısmen yeterli; segment/varyant, güvenilir güç semantiği ve provenance için yetersiz.

| Öneri | Alan / tablo | Neden |
|---|---|---|
| Hardware kimliği | nullable Segment (Unknown/Desktop/Mobile/Workstation/Server), SiliconManufacturerId; kart ManufacturerId ayrı | NVIDIA/AMD silisyum üreticisi ile ASUS/MSI kart üreticisini ve mobil varyantı ayrı tutmak. Segment model numarasından tahmin edilerek backfill edilmemeli. |
| CPU genişletmesi | PerformanceCores/EfficiencyCores; P/E base/boost GHz; Architecture/CodeName; L2CacheMb/L3CacheMb; TdpWatts/ProcessorBasePowerWatts/MaximumTurboPowerWatts/PptWatts; IntegratedGraphicsModel | BuildCores cache/hibrid/iGPU alanlarını ve iBlessi güç semantiğini kayıpsız saklamak. Yeni alanlar nullable; güç/cache decimal(10,3), frekans decimal(6,3). |
| GPU genişletmesi | BaseClockMhz/BoostClockMhz/MemoryClockMhz; MemoryBandwidthGbps; Architecture/GpuChip; TdpWatts/TgpWatts; LengthMm/SlotWidth; BusInterface | MHz/GHz dönüşüm hatalarını, kart güç/soğutma farklarını ve kaynak bilgisini korumak. VramGb int yerine nullable decimal(10,3) veya VramMb int: eski 0,5/1,5 GB GPU kapasitesi kaybolmasın. Bu snapshot’taki KR boşluklarından kapasite türetilmez. |
| Çoklu/hassas değerler | MemoryTypes, PCIe, video/power connectors için ilişkili satırlar veya kontrollü JSON; ReleaseDate + ReleaseDatePrecision | Birden çok alternatif, aralık ve yalnız yıl bilgisi tek scalar’a çevrilmemeli. |
| SpecificationSources | SourceKey/RepoUrl, LicenseIdentifier/Url, UpstreamSources, RightsStatus, Attribution, ReviewedAt, PermissionScope/ExpiresAt | BenchmarkSources’tan ayrı teknik veri lisansı. Varsayılan RightsStatus=Unverified ve import kapalı. |
| SpecificationSourceVersions | SourceId, CommitSha, FilePath, FileSha256, DownloadedAt, DataAsOf, LicenseSha256 | Aynı kaynağın snapshot ve dosya kökenini ayrı tutmak. Unique(SourceId, CommitSha, FilePath, FileSha256). |
| SpecificationObservations | HardwareId, SourceVersionId, ProviderProductId/AdapterRowIndex, MPN, Segment/Variant, FieldKey, RawValue, ParsedValue, Unit, PowerMetricKind, SourceUrl/Page/Revision, ObservedAt, MatchStatus, ValidationStatus, ReviewNote, Fingerprint | Alan bazında tarihçe, çatışma ve lisans zinciri. Unique(SourceVersionId, RecordFingerprint, HardwareId, FieldKey); Hardware/Source FK Restrict. |

Mevcut benchmark tabloları ve verileri korunmalı. Eski migration/snapshot değiştirilmeden ayrı `AddSpecificationProvenanceAndExtendedFields` önerilir; bu çalışmada migration dosyası oluşturulmadı/uygulanmadı. Yeni nullable kolonlar veri tahmini veya backfill yapmamalı. PowerWatts otomatik dönüştürülmemeli. Kimlik ve haklar temiz olsa bile mevcut değer çatışması insan incelemesine gitmeli; onaylı alan gözlemleri sonradan ayrı importer üzerinden null alanları doldurmalı.

## Provenance, doğrulama ve teslimatlar

İndirilen ham veriler proje dışında: `C:\Users\egese\AppData\Local\Temp\PcBenchmark-SourceAudit-20261010`. Her kaynak ayrı klasörde; commit/tree/README/LICENSE, dosya hash manifesti ve normalize analiz ara kayıtları ayrı tutuldu. Ham datasetler repository’ye eklenmedi. `source-register.json` her kaynağın lisans engelini ve import uygun sayısını sıfır olarak saklar. JSON eşleştirmeleri aday başına repository, commit, dosya yolu, indirilebilir URL, dosya/ham satır SHA-256, upstream adres/sayfa, doğrulama tarihi ve lisans bilgisini taşır. Kaynakta ürün kimliği olmayan docyx satırının sourceRecordId değeri adaptör sıra numarasıdır; yayıncının ürün kimliği değildir.

| Kaynak | Sabit commit |
|---|---|
| docyx | `c52a04ca9465c83997ed335f7767b09a2005dd26` |
| iBlessi | `bf3a2c62b9fd1354c6e4425d35ad0d327d9f6304` |
| jaeseok614 | `92ee44a7325388058152fb6ec64b21724029f0b1` |
| buildcores | `3ff68236937d6b08cb38369921cf053c95d3e4fc` |

- `outputs/source-audit/summary.json`: hesaplanan sayılar ve alan dolulukları.
- `outputs/source-audit/*-matches.json`: dört ayrı kaynak için tüm ExactMatch/ReviewRequired/NotFound sonuçları, adaylar ve alan değerleri.
- `outputs/source-audit/matches.csv`: 10.292 satırlık kısa denetim tablosu.
- `outputs/source-audit/source-register.json`: kaynak bazında commit, dosya hashleri ve gerçek import engelleri.
- `outputs/source-audit/database-audit.json`: önce/sonra içerik doğrulaması.

Gerçek SQL Hardware, Cpu/GpuSpecifications, parça numaraları ve benchmark içerikleri analiz öncesi/sonrası aynı. Şema kolon listeleri de aynı.

Hardware SHA-256: `E7BA2F00EE97D7D71F3202D15B28477D86BD94C40AAE4F0AD30F0E806244DD1C`  
BenchmarkResults SHA-256: `077D091F99EE0FA295453BFEEBB9105A0B4524FF5EB3BB9D036D954795CC632C`

Doğrulama: solution build **0 uyarı / 0 hata**. İlk build’de ContentPageTests.FixtureCatalog’ın eski arayüz eksikliği CS0535 vardı; yalnız eksik SearchAsync overload’ı mevcut metoda yönlendirilerek düzeltildi. İlk test koşusu Windows Event Log yazma erişimi yüzünden 24 başarısız/104 başarılı oldu. Yalnız test sürecinde `Logging__EventLog__LogLevel__Default=None` ile tekrar: **128 başarılı, 0 başarısız, 0 atlanan**. Testler gerçek SQL’e yazmadı; mevcut testlerin geçici SQLite fixture yazmaları izole kaldı. Geçici analiz aracının restore aşamasındaki NU1900 ağ uyarısı solution build sonucu değildir.

```powershell
dotnet build PcBenchmark.slnx --no-restore
$env:Logging__EventLog__LogLevel__Default='None'
dotnet test PcBenchmark.slnx --no-build --no-restore --logger "trx;LogFileName=source-audit.trx" --results-directory outputs/source-audit-tests
```

Test kanıtı: `outputs/source-audit-tests/source-audit.trx`; log: `outputs/source-audit-test.log`. Her kaynakta durum toplamları ve JSON/CSV sayımları kontrol edildi. SELECT dışı SQL, migration uygulaması, benchmark değişikliği, scraping, Production açma, commit ve push yapılmadı.

## İlk gerçek aktarım kararı

**Bugün kullanılabilecek hakları ve teknik alanları birlikte doğrulanmış donanım: 0.** İlk kaynak adayı **iBlessi**, kimlik açısından **27 CPU / 0 GPU**. Bunların **21 kaynak adresli CPU** satırı ilk doğrulama sırasına alınabilir; bu sayı import onayı değildir. Alt kaynak ticari hakları, üretici verisine karşı alan doğruluğu, atıf ve güç semantiği tamamlandıktan sonra yalnız bu kapıları geçen HardwareId/alanlar için yeni bir dry-run sayısı çıkarılmalı. BuildCores yazılı ticari izin olmadan, docyx PCPartPicker hak zinciri açıklanmadan, gpu-specs-kr atıf/revizyon/ShareAlike ve parse kusurları çözülmeden gerçek importta kullanılmamalıdır.
