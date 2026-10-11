# PcBenchmark 5A.2 — iBlessi CPU entegrasyon pilotu

10 Ekim 2026 · `feature/backend` · salt okunur yerel veri seti analizi.

**Net cevap:** Mevcut 1.427 CPU’nun **27’sinde (%1,89)** tam marka/model kimliği eşleşiyor. Bu 27 kaydın **Cores, Threads, BoostClockGhz ve Socket** alanları için toplam **108 potansiyel boş alan** var. **BaseClockGhz: 0; PowerWatts: 0.** Alan değerleri üreticiye karşı doğrulanmadığı ve üçüncü taraf hak zinciri açıklanmadığı için bugün güvenli ve hakları doğrulanmış gerçek SQL importuna uygun kayıt **0**. Bu, CC BY 4.0’ın ticari kullanımı yasakladığı anlamına gelmez.

## Snapshot, lisans ve veri şeması

[Repository](https://github.com/iBlessi/pc-builder-parts) · commit `bf3a2c62b9fd1354c6e4425d35ad0d327d9f6304` · [indirilen JSON](https://raw.githubusercontent.com/iBlessi/pc-builder-parts/bf3a2c62b9fd1354c6e4425d35ad0d327d9f6304/pc-builder-parts.json) · [LICENSE](https://github.com/iBlessi/pc-builder-parts/blob/bf3a2c62b9fd1354c6e4425d35ad0d327d9f6304/LICENSE) · [README](https://github.com/iBlessi/pc-builder-parts/blob/bf3a2c62b9fd1354c6e4425d35ad0d327d9f6304/README.md).

Repository’de ayrı bir JSON Schema dosyası bulunmuyor. `_meta` ve `performance_tiers` nesneleri ile cpu/gpu/motherboard/ram/storage/psu/case dizileri var. Toplam sayı yalnız donanım dizilerindeki satırlardan hesaplandı; metadata/tier nesneleri donanım sayılmadı. CPU adaptörü diğer kategorileri yalnız sayıyor, eşleştirmiyor veya aktarmıyor.

| Kategori | Satır |
|---|---:|
| cpu | 30 |
| gpu | 25 |
| motherboard | 16 |
| ram | 13 |
| storage | 15 |
| psu | 12 |
| case | 15 |
| **Toplam** | **126** |

| CPU markası | Veri setinde | SQL’de kesin eşleşen |
|---|---:|---:|
| AMD | 19 | 18 |
| Intel | 11 | 9 |
| **Toplam** | **30** | **27** |

CPU şeması: id/vendor/model/socket/ram_type/source/last_verified/notes/performance_tier string; cores/threads integer; boost_ghz/tdp_w number; supported_chipsets/use_cases string dizileri. source isteğe bağlı. Üretici parça numarası, temel saat, cache ve PCIe alanları bu CPU snapshot’ında yok. Reader pozitif sayıları, mevcut frekans hassasiyetini ve soket uzunluğunu kontrol eder; yinelenen JSON üyeleri/CPU id’leri, yanlış lisans beyanı, eksik yerel belgeler ve sabit olmayan commit reddedilir. Okuma JSON ile sınırlı, 8 MiB/doküman 64 KiB, en fazla 1.000 CPU.

[CC BY 4.0 hukuk metni](https://creativecommons.org/licenses/by/4.0/legalcode.en) ticari kullanıma izin veren bir lisans olup yalnız lisans verenin yetkili olduğu hakları kapsar. Kaynak adı, copyright/lisans/garanti bildirimi, kaynak bağlantısı ve yapılan değişiklikler korunmalı; yayıncı onayı/endorsement iddia edilmemeli. Uygulamamızın kodu sırf bu veri kullanıldığı için CC BY’a dönüşmez; lisanslı veri üzerindeki haklar ve atıf yükümlülükleri korunur.

README üretici/inceleme kaynakları bildiriyor; bu CPU snapshot’ındaki 24 source adresinin tamamı **Newegg**, 6 CPU’da source yok. Bu çalışmada adresler kimlik/URL olarak incelendi; mağaza veya üretici sayfaları otomatik toplanmadı ve alanların doğrudan üretici doğrulaması yapılmış gibi işaretlenmedi. Genel ürün olgularının her durumda telif korumasında olduğu varsayılmıyor; toplu derleme/veritabanı hakları, metinler ve lisans verme yetkisi ayrıca değerlendirilmelidir.

**İzin gereksinimi:** Gerçek aktarım önermeden önce yayıncıdan CPU satırlarının CC BY kapsamı ve Newegg/diğer kaynaklardan gelen hakların dayanağı açıklanmalı; gerekli üçüncü taraf hakları için uygun hak sahibinden izin alınmalı veya izin gerektirmeyen kullanımın dayanağı belgelenmeli. CC BY’ın kendi izin verdiği haklar için ayrıca ticari ücretli lisans zorunluluğu ileri sürülmüyor. Hak kapsamı açıklanmamış satırların import kapısı kapalı kalıyor.

## Alan doluluğu ve eşleştirme

| CpuSpecifications alanı | JSON alanı | Dolu / 30 | Doluluk | 27 kesin kimlikte potansiyel doldurma | Bağımsız doğrulanmış doldurma |
|---|---|---:|---:|---:|---:|
| Cores | cores | 30 | %100 | 27 | 0 |
| Threads | threads | 30 | %100 | 27 | 0 |
| BaseClockGhz | Yok | 0 | %0 | 0 | 0 |
| BoostClockGhz | boost_ghz | 30 | %100 | 27 | 0 |
| Socket | socket | 30 | %100 | 27 | 0 |
| PowerWatts | tdp_w aynı semantikte değil | 30 ham iddia | %100 ham / %0 uygun | 0 | 0 |

Ek alanlar: ram_type ve supported_chipsets **30/30 (%100)**, last_verified **30/30 (%100)**, source **24/30 (%80)**. MPN, L2/L3 cache ve PCIe **0/30 (%0)**. Diğer dolu metadata alanları id/vendor/model/notes/performance_tier/use_cases; bunlar teknik özellik veya UserBenchmark performans sonucu yerine kullanılmaz.

**Güç:** `_meta.note` ve README, Intel K/KF tdp_w değerlerinin Maximum Turbo Power’a değiştirildiğini, non-K değerlerin değiştirilmediğini söylüyor. AMD satırlarında TDP iddiası bulunuyor. Adapter tdp_w’yi `ReportedPowerWatts` ham iddiası olarak tutuyor; bunu TDP, PBP veya MTP kanıtına çevirmiyor, CpuField güç alanlarına ve PowerWatts’a eklemiyor. Güç türü ve doğruluğu ayrıca doğrulanmadan en makul görünen değer bile atanmaz.

### Kaynağı/alanı doğrulanamayan kayıtlar

Kesin eşleşen 27 CPU’nun 21’inde kaynak URL’si var; 6’sında yok. URL’nin bulunması alan doğrulaması değildir. Kaynak, alan bazında alıntı/ürün kimliği/revizyon vermiyor; **30 CPU’nun tüm teknik iddiaları `Verified=false`**, dolayısıyla dört mevcut alanın 108 potansiyel değeri de doğrulanmamış durumda. RAM türü, soket ve güç iddiaları için de aynı sınırlama geçerli.

| Source olmayan CPU | Kaynak id |
|---|---|
| AMD Ryzen 5 9600X | cpu-r5-9600x |
| AMD Ryzen 7 9700X | cpu-r7-9700x |
| AMD Ryzen 7 9800X3D | cpu-r7-9800x3d |
| AMD Ryzen 9 9900X | cpu-r9-9900x |
| Intel Core i5-14600K | cpu-i5-14600k |
| Intel Core Ultra 7 265K | cpu-cu7-265k |

### Ürün doğrulama tarihleri

| last_verified | CPU |
|---|---:|
| 2026-06-09 | 2 |
| 2026-07-24 | 4 |
| 2026-07-29 | 24 |

Ürün doğrulama iddiaları **09.06–29.07.2026** aralığında; 10 Ekim itibarıyla **73–123 gün** eski. Bunlar yayıncının iddia ettiği tarih, bizim yeniden doğrulama tarihimiz değil. Repository v2.1.1 düzeltmesi 29.09.2026, snapshot commit’i 01.10.2026; son commit tarihi satır doğrulamasının yerine kullanılmadı. Metadata yayımlanma tarihi de ürün bazlı doğrulama kanıtı değildir.

## Gerçek SQL dry-run sonucu

| Durum | SQL CPU sayısı |
|---|---:|
| ExactMatch — veri seti kimliği | 27 |
| ReviewRequired | 14 |
| NotFound — bu snapshot’ta | 1386 |
| **Toplam** | **1.427** |
| Güvenli/lisans hakları doğrulanmış import | **0** |

NotFound burada yalnız bu 30 CPU’luk dataset’e göre bulunamamadır; üreticide veya başka kaynakta yok demek değildir. ExactMatch tam marka/model eşitliğidir; üretici alan doğrulaması değildir. Önceki 5A/5C analizinin gevşek inceleme önerilerinden farklı olarak yeni adaptör aynı marka **ve aynı model ailesi/tier içindeki dört/beş haneli numarayı** yalnız ReviewRequired adayı için kullanır; sonuç 27 kesin/14 inceleme/1.386 bulunamadı. İnceleme sayısındaki fark kesin eşleşme kapsamını değiştirmez.

Mevcut `CpuSpecificationMatcher.ModelKey/BrandKey` kullanıldı; hyphen, bütün sayısal/alfabetik son ekler ve parantez içeriği korunur. K/KF/KS, F, X/X3D/X3D2, Plus ve Dual Edition silinmez. Kaynak desktop scope’u README ve soket alanından gelir. SQL’de bağımsız platform kolonu ve dolu specification yok: platform Unknown olarak raporlanır, masaüstü diye backfill yapılmaz. U/H/HQ/HK/HX/HS/M/Y ve mobil ad göstergeleri desktop kaynağıyla kesin kabul edilmez.

Dataset hiçbir CPU için MPN sağlamıyor; SQL parça numaraları salt okunur alınarak sonuçta saklandı fakat MPN üzerinden bağımsız doğrulama sayılamaz. Gelecekte kaynak MPN getirirse model ve marka eşitliğine ek MPN çatışma kontrolü çalışır; paket/tray farkı kendiliğinden kabul edilmez.

Kesin eşleşemeyen üç kaynak CPU: Ryzen 9 9950X3D2 Dual Edition (SQL Ryzen 9 9950X3D2 ile varyant farkı; inceleme), Core Ultra 5 225 ve Core Ultra 5 225F (SQL’de tam kimlik yok). Core i9-14900HX ve Core i7-14700HX yalnız inceleme adaylarıdır; desktop K/KF verisi bunlara aktarılmaz.

### Örnek 15 kesin CPU kimlik eşleştirmesi

Aşağıdaki sayılar JSON’daki **doğrulanmamış iddialardır**; hiçbiri SQL’e yazılmadı. SQL ve JSON tam model adları bu satırlarda eşittir.

| SQL HardwareId | Marka ve tam model | Cores / Threads | Boost GHz | Socket | Source URL |
|---|---|---:|---:|---|---|
| 2 | Intel Core i9-14900KF | 24 / 32 | 6 | LGA1700 | Newegg |
| 3 | Intel Core i9-14900K | 24 / 32 | 6 | LGA1700 | Newegg |
| 5 | Intel Core i7-14700KF | 20 / 28 | 5.6 | LGA1700 | Newegg |
| 6 | Intel Core i7-14700K | 20 / 28 | 5.6 | LGA1700 | Newegg |
| 7 | AMD Ryzen 7 9850X3D | 8 / 16 | 5.6 | AM5 | Newegg |
| 10 | AMD Ryzen 7 9800X3D | 8 / 16 | 5.2 | AM5 | Eksik |
| 18 | Intel Core i5-14600K | 14 / 20 | 5.3 | LGA1700 | Eksik |
| 23 | Intel Core Ultra 9 285K | 24 / 24 | 5.7 | LGA1851 | Newegg |
| 26 | AMD Ryzen 7 7800X3D | 8 / 16 | 5 | AM5 | Newegg |
| 30 | AMD Ryzen 9 9950X3D | 16 / 32 | 5.7 | AM5 | Newegg |
| 32 | Intel Core Ultra 7 265KF | 20 / 20 | 5.5 | LGA1851 | Newegg |
| 33 | AMD Ryzen 9 9900X3D | 12 / 24 | 5.5 | AM5 | Newegg |
| 34 | Intel Core Ultra 7 265K | 20 / 20 | 5.5 | LGA1851 | Eksik |
| 35 | AMD Ryzen 9 9950X | 16 / 32 | 5.7 | AM5 | Newegg |
| 38 | AMD Ryzen 9 9900X | 12 / 24 | 5.6 | AM5 | Eksik |

İnceleme örnekleri:

| SQL modeli | Kaynak adayları | Neden |
|---|---|---|
| Core i9-14900KS | Core i9-14900K, Core i9-14900KF | Tam model/son ek/varyant farklı; alan önerisi yok |
| Ryzen 9 9950X3D2 | Ryzen 9 9950X3D2 Dual Edition, Ryzen 9 9950X3D, Ryzen 9 9950X | Tam model/son ek/varyant farklı; alan önerisi yok |
| Core i9-14900 | Core i9-14900K, Core i9-14900KF | Tam model/son ek/varyant farklı; alan önerisi yok |
| Core i9-14900F | Core i9-14900K, Core i9-14900KF | Tam model/son ek/varyant farklı; alan önerisi yok |
| Core i5-14600KF | Core i5-14600K | Tam model/son ek/varyant farklı; alan önerisi yok |

## Projedeki uygulama

- `PcBuilderCpuDatasetReader`: yalnız yerel JSON/README/LICENSE okuma, sınırlı şema kontrolü, CPU ayırma, sayım, kaynak/doluluk/tarih ve hash provenance. Ağ istemcisi yok.
- `CpuSpecificationAnalysis.RunDatasetAsync`: mevcut `AuditAsync` ve `CpuSpecificationMatcher.Difference` yeniden kullanılır. Dataset kaydı mevcut üretici kanıtı sözleşmesine çevrilerek PageReadConfirmed/IdentityVerified/Verified bayrakları uydurulmadı. Potansiyel boş alan kararı `UnverifiedPotentialMissingValue`; gerçek import uygunluğu 0.
- Yeni `--cpu-dataset-dry-run` console yolu: yalnız --dataset/--source-commit/--report kabul eder; --import/--publish/--confirm-import reddedilir. İlk argüman zorunluluğu CSV importer ile karışmayı önler.
- SQL context SELECT-only interceptor ve NoTracking ile açılır; ApplicationIntent=ReadOnly ek savunmadır, tek başına salt okunur yetkilendirme garantisi değildir. SaveChanges, ExecuteUpdate/Delete, migration veya publication çağrısı yok.

Ham indirilen dosyalar proje dışında: `C:\Users\egese\AppData\Local\Temp\PcBenchmark-CpuPilot-5A2-20261010`. İndirme manifesti aynı klasörde. Sağlanan commit id yerel reader tarafından format olarak doğrulanır; reader ağdan dosyayı tekrar doğrulamaz. Bu çalışmada dosyalar GitHub’ın o sabit commit URL’lerinden indirildi ve hashleri karşılaştırıldı.

```powershell
dotnet run --project PcBenchmark.Importer --no-build --no-restore -- --cpu-dataset-dry-run `
  --dataset "C:\Users\egese\AppData\Local\Temp\PcBenchmark-CpuPilot-5A2-20261010\pc-builder-parts.json" `
  --source-commit bf3a2c62b9fd1354c6e4425d35ad0d327d9f6304 `
  --report import-output/cpu-dataset-stage5a2
```

## Atıf/provenance önerisi ve uygulanabilir EF Core planı

Mevcut CpuSpecifications altı alanı temel dört iddia için yeterli; cache, bellek/PCIe, güç türü ve provenance için yetersiz. Mevcut model veya migration şeması bu pilotta değiştirilmedi. DTO’lar EF entity değildir.

| Gelecekteki yapı | Alanlar / kısıtlar |
|---|---|
| SpecificationSources | SourceName, Publisher, RepositoryUrl, LicenseIdentifier/LicenseUrl, CopyrightNotice, Attribution, WarrantyNotice, RightsStatus, RightsReviewNote/Date, PermissionScope/Expiry. VerifiedOpenLicense ile WrittenPermission ayrı izin dayanakları olmalı. |
| SpecificationSourceVersions | SourceId, CommitSha, DatasetSha256, LicenseSha256, ReadmeSha256, DownloadedAt, ClaimedDataVerifiedAt, Changes. Kaynak+commit+dosya hash benzersiz; atıf/değişiklik geçmişi korunur. |
| CpuSpecificationObservations | HardwareId, SourceVersionId, SourceProductId, RecordSha256, full brand/model/segment/socket/MPN, FieldKey, RawValue/ParsedValue/Unit, UpstreamUrl, SourceRevision, ClaimedVerifiedAt, VerifiedBy/At, MatchStatus/ValidationStatus, ReviewNote. Alan bazında append-only tarihçe; FK Restrict, fingerprint bazlı idempotency. |
| CPU nullable alanları | L2CacheMb/L3CacheMb decimal(10,3); MemoryTypes ve PcieVersions kontrollü JSON veya ilişkili satırlar; TdpWatts/ProcessorBasePowerWatts/MaximumTurboPowerWatts ayrı nullable metrikler; platform/segment ayrıca. Kaynakta olmayan değerler null kalır; PowerWatts otomatik dönüştürülmez. |

Önerilen kaynak atfı: **TechFuelHQ PC Builder Parts Dataset (CC BY 4.0). https://techfuelhq.com/tools/pc-builder/**. Lisans: https://creativecommons.org/licenses/by/4.0/ . Değişiklik bildirimi: yalnız CPU seçildi; alan adları eşlendi; tam kimlikler karşılaştırıldı; bilinmeyen değerler üretilmedi; tdp_w PowerWatts’a aktarılmadı; SQL’e yazılmadı. Ham README/LICENSE garanti ve önceki düzeltme bildirimleri snapshot yanında korunur. UI/API atfı gerçek yayın aşamasında eklenebilir; bu pilot frontend’i değiştirmez.

Gerçek aktarım ancak sonraki ayrı yetkilendirilmiş aşamada:

1. Hak kapsamı/atıf koşulları belgelenir, uygun satır/alan hashleri ile VerifiedOpenLicense veya uygun yazılı izin kararı alınır. 6 adresi eksik CPU ve mağaza kaynaklı alanlar üreticiye karşı doğrulanır; bu snapshot’taki 27 kimlikten hangilerinin geçeceği yeni dry-run ile sayılır.
2. MPN/desktop-socket ve alanların kendisi doğrulanır. Alan bazında doğrulama olmalı; tek bir hatalı güç/bellek iddiası diğer alanın doğrulandığı anlamına gelmez. Onaylı manifest yalnız Cores, Threads, BoostClockGhz, Socket içerir; BaseClockGhz/PowerWatts eklenmez.
3. Yukarıdaki provenance ve gerekirse cache/PCIe/RAM kolonları için eski InitialCreate/migration dosyalarına dokunmadan **ayrı migration önerisi** ve SQL planı incelenir. Bu pilotta oluşturulmadı ve uygulanmadı.
4. Önce izole staging’de denenir; izinli gerçek importer ancak ayrı onay sonrası, transaction içinde HardwareId/tam kimliği ve o anki nullable hedef alanları yeniden kontrol eder. CpuSpecification kaydı yoksa ilişki oluşturur; mevcut dolu değerleri üzerine yazmaz, çatışmayı incelemeye gönderir. Aynı transaction’da alan gözlemleri ve yalnız onaylı null alanlar kaydedilir; HardwareId PK/FK ve fingerprint benzersizliği tekrar aktarımı idempotent yapar.
5. BenchmarkResults/UserBenchmark, IsPublished, diğer donanım kategorileri ve yayın durumu değiştirilmez. Önce/sonra satır/alan sayıları ve içeriğe dayalı hashler kontrol edilir; başarısız batch rollback olur. Bugünkü command bu yazma adımlarını içermez.

## Doğrulama

Gerçek SQL JSON raporu: `import-output\cpu-dataset-stage5a2\20261010-200756-6130282.cpu-dataset-dry-run.json`.

| Kontrol | Önce | Sonra |
|---|---:|---:|
| Hardware | 5289 | 5289 |
| BenchmarkResults | 5289 | 5289 |
| IsPublished=true | 2573 | 2573 |
| CpuSpecifications | 0 | 0 |
| SavedRows | 0 | 0 |

Hardware SHA-256 (aynı): `A7BDD37A9C3ED2D7030DA9821DC2B4EA03CE510FFCC338F9C0DF161A0C2FE469`.
Benchmark SHA-256 (aynı): `077D091F99EE0FA295453BFEEBB9105A0B4524FF5EB3BB9D036D954795CC632C`.

Dataset SHA-256: `23BA61EDF15D7163411A6F92ABC4A1B21836A3A7C014F44FC1EAA4250303B8CE`.
LICENSE SHA-256: `9BA9550AD48438D0836DDAB3DA480B3B69FFA0AAC7B7878B5A0039E7AB429411`.
README SHA-256: `6FC09177C7096260FEC30F962900F2391BB94BBA3E2439F5CEF0CF73DDA9C659`.

Build: **0 uyarı, 0 hata**. Son solution test koşusu: **141 başarılı / 0 başarısız / 0 atlanan**, önceki 128 teste 13 adaptör testi eklendi. Test sürecinde Windows Event Log erişim gereksinimini kaldırmak için yalnız `Logging__EventLog__LogLevel__Default=None` ayarlandı. Kanıt: `outputs/cpu-dataset-stage5a2-tests/cpu-dataset-stage5a2.trx`; build/test logları `outputs/cpu-dataset-stage5a2-build.log` ve `outputs/cpu-dataset-stage5a2-test.log`. Yeni testler yalnız geçici SQLite/sentetik dosyalar kullanır: CPU dışını aktarmama, kaynak iddialarını doğrulanmış saymama, güç/base-clock üretmeme, lisans/şema/duplicate/tarih/sayı kontrolleri, model son eki, marka, aile, mobil/soket ayrımı, duplicate SQL kimliği ve SELECT dışı yazma reddi.

Gerçek SQL’de INSERT/UPDATE/DELETE, migration, UserBenchmark/IsPublished değişikliği, scraping, Production açma, frontend branch değişikliği, commit veya push yapılmadı.
