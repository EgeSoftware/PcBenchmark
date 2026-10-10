# PcBenchmark — gerçek SQL Server migration ve import sonucu

10 Ekim 2026, Europe/Istanbul. Kullanıcının açık onayıyla `feature/backend` üzerinde çalışıldı. Gerçek hedef `localhost / PcBenchmark`, Windows Authentication; Development User Secrets içindeki `ConnectionStrings:PcBenchmark` kullanıldı. Bağlantı metni kaynak koda/raporlara yazılmadı.

**Sonuç: migration uygulandı, net 5.289 gerçek donanım ve 5.289 benchmark sonucu kaydedildi; nihai gerçek SQL Server doğrulamaları başarılı.** İlk aktarım 5.291 ürün oluşturdu; sonradan bulunan görünmez Unicode parça numarası çelişkisi nedeniyle yalnızca bu aktarımda oluşturulmuş iki ürün transaction içinde incelemeye ayrıldı. İşlem öncesindeki kayıtlar korunmuş durumda; mevcut tablo silinmedi, DROP DATABASE/TABLE veya veri sıfırlama yapılmadı.

## 1. İşlem öncesi yedek

Migration veya veri yazmasından önce tam yedek alındı:

```text
C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\PcBenchmark-before-csv-20261010-132925-a06f5d59d94f4e7d868b25a79cd07167.bak
```

SQL Server'ın kendi `InstanceDefaultBackupPath` bilgisi kullanıldı; CSV klasörüne dosya yazılmadı. Yedek 10.10.2026 16:29:25'te alındı; boyut 5.005.312 bayt. `BACKUP ... WITH COPY_ONLY, CHECKSUM, NOFORMAT, NOINIT` başarılı; `RESTORE VERIFYONLY ... WITH CHECKSUM` başarılı. msdb kayıtlarında tam yedek (`type=D`), `is_copy_only=true` ve `has_backup_checksums=true` doğrulandı. Mevcut yedek zincirini değiştirmeyen yaklaşım için [Microsoft COPY_ONLY belgesi](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/copy-only-backups-sql-server?view=sql-server-ver15), kullanılan doğrulama için [RESTORE VERIFYONLY belgesi](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-verifyonly-transact-sql?view=sql-server-ver16) kontrol edildi. Test amaçlı database restore yapılmadı.

Kanıt: `import-output/before-migration.sql-verification.json`. Yedek anında mevcut Hardware, Brands, Manufacturers, BenchmarkSources, BenchmarkMetrics, BenchmarkResults ve specification tabloları boştu. Üç import tablosu henüz yoktu; migration geçmişinde yalnızca InitialCreate vardı.

## 2. Migration

Çalıştırıldı ve başarıyla tamamlandı:

```powershell
dotnet ef database update AddHardwareCsvImportSupport --project PcBenchmark.Infrastructure --startup-project PcBenchmark.Web --no-build
```

SQL Server geçmişinde şimdi:

| MigrationId | ProductVersion |
|---|---|
| 20261009234940_InitialCreate | 10.0.12 |
| 20261010131343_AddHardwareCsvImportSupport | 10.0.12 |

Oluşturulan tablolar: **HardwareExternalReferences, HardwarePartNumbers, BenchmarkImportBatches**. BenchmarkResults'a Rank, ObservedAt, IsComparable, ExternalReferenceId ve ImportBatchId eklendi. ManufacturerId, MeasuredAt, SampleCount ve metric Unit için gerekli nullable desteği uygulandı. İndeksler, foreign key'ler ve check constraint değişiklikleri mevcut migration'dan uygulandı. HDD/USB, mevcut Hardware türü üzerinden saklanabildiği için ek tablo/kolon/migration gerekmedi. InitialCreate dosyaları değiştirilmedi. Yeni migration oluşturulmadı; `has-pending-model-changes` kontrolü fark bulmadı.

Kanıt: `import-output/migration-console.log` ve `import-output/after-migration.sql-verification.json`. Kolon/indeks/FK ayrıntıları: [altyapı raporu](CsvImport.md), [SQL scripti](AddHardwareCsvImportSupport.sql).

## 3. Gerçek CSV aktarımı ve nihai sayılar

Altı gerçek dosya doğrudan `C:\Users\egese\Downloads\` içinden salt okunur okundu. Başlıklar, ayırıcı, encoding, satır sayıları ve SHA-256 değerleri tekrar doğrulandı. Toplam 5.674 veri satırı; UTF-8 uyumlu, BOM yok, ayırıcı virgül. Orijinal dosyalar taşınmadı, kopyalanmadı veya değiştirilmedi; son hashler import öncesi hashlerle aynı.

İlk gerçek aktarım komutu:

```powershell
dotnet run --project PcBenchmark.Importer --no-build -- --import --input "C:\Users\egese\Downloads\" --confirm-import --report import-output\actual-import
```

`--publish` ve `--reviewed-identities` kullanılmadı. 32 Serializable transaction batch'i tamamlandı, 0 başarısız import batch'i. Sayılar ilk Dry Run referansıyla eşleşti: 5.291 yeni ürün, 331 inceleme satırı, 46 geçersiz satır, 6 tekrar. Son SQL kontrolünde bulunan iki ek çelişki düzeltildikten sonra nihai durum:

| Dosya / kategori | CSV satırı | Kaydedilen Hardware | İnceleme satırı | Geçersiz | CSV içi tam tekrar |
|---|---:|---:|---:|---:|---:|
| CPU_UserBenchmarks.csv / CPU | 1.427 | 1.427 | 0 | 0 | 0 |
| GPU_UserBenchmarks.csv / GPU | 1.192 | 1.146 | 41 | 0 | 5 |
| RAM_UserBenchmarks.csv / RAM | 221 | 91 | 129 | 0 | 1 |
| SSD_UserBenchmarks.csv / SSD | 1.158 | 1.023 | 121 | 14 | 0 |
| HDD_UserBenchmarks.csv / HDD | 1.031 | 990 | 30 | 11 | 0 |
| USB_UserBenchmarks.csv / USB | 645 | 612 | 12 | 21 | 0 |
| **Toplam** | **5.674** | **5.289** | **333** | **46** | **6** |

Nihai benzersiz kaynak kimliği adayı 5.434; bunların 5.289'u aktarılmış, 145 kimliği temsil eden 333 satır incelemeye bırakılmıştır. İnceleme/geçersiz satırlar son Hardware/benchmark tablolarında bulunmuyor.

SQL Server'daki son kayıt sayıları:

| Tablo | Kayıt |
|---|---:|
| Hardware | **5.289** |
| Brands | **124** |
| Manufacturers | **0** |
| BenchmarkSources | **1** |
| BenchmarkMetrics | **6** |
| BenchmarkResults | **5.289** |
| HardwareExternalReferences | **5.289** |
| HardwarePartNumbers | **2.365** |
| BenchmarkImportBatches | **32** |
| CpuSpecifications / GpuSpecifications / RamSpecifications / SsdSpecifications | **0 / 0 / 0 / 0** |

Manufacturers=0 bilinçli: CSV yalnızca Brand içeriyor; kart markasından gerçek üretici tahmin edilmedi. Tüm aktarılan Hardware kayıtları **IsPublished=false** ve ManufacturerId=null. CPU çekirdeği/soketi, VRAM, RAM hızı, SSD hızı gibi teknik değerler üretilmedi.

Kaynak **UserBenchmark**, kategoriye özel 6 metrik. Her kabul edilen satırın Rank, Benchmark, Samples ve kaynak ürün URL'si saklandı. Ölçüm tarihi ve birim CSV'den bilinmediği için MeasuredAt=null ve Unit=null; ObservedAt ayrı, IsComparable=false. İçe aktarım tarihi ölçüm tarihi gibi gösterilmedi.

## 4. Unicode kaynak çelişkisi ve yapılan düzeltme

Gerçek SQL Server'ın `Turkish_CI_AS` collation'ı, baştaki görünmez sol-sağ yön işaretini (`U+200E`) göz ardı eder. İlk C# parça anahtarı kontrolü ise bu karakteri ayırt ediyordu. SQL bütünlük kontrolü aşağıdaki kaynak çelişkisini ortaya çıkardı:

| GPU CSV satırı | Model | Parça numarası |
|---|---|---|
| 160 | EVGA RTX 3070 Ti 8GB FTW3 Ultra Gaming | U+200E + 08G-P5-3767-KL |
| 184 | EVGA RTX 3070 8GB FTW3 Ultra Gaming | 08G-P5-3767-KL |

Farklı model/URL'leri aynı fiziksel ürüne zorla bağlamak yerine iki satır incelemeye alındı. Yalnızca bu aktarımda oluşturulan Hardware ID 1582 ve 1604 ile bunların ikişer BenchmarkResult, HardwareExternalReference ve HardwarePartNumber kayıtları Serializable transaction içinde geri alındı. İşlem öncesindeki Hardware sayısının 0 olduğu, hedeflerin gerçek import raporunda `New` olduğu ve kimliklerin teşhis edilen değerlerle eşleştiği işlem öncesinde doğrulandı. İlgili batch ChangedRows sayacı aynı transaction içinde 2 azaltıldı; batch geçmişi korunuyor. Orijinal import logları ve iki kaydın kimliği düzeltme raporlarında saklandı.

PartKey/PartNumberComparer, Unicode Format karakterlerini eşleştirme anahtarından çıkaracak şekilde düzeltildi. Aynı karakterin bulunduğu diğer 22 aktarılmış PN için yalnızca NormalizedValue güncellendi; ham Value ve kaynak CSV değişmedi. Bu iki farklı modeli yeni importta yazmayı engelleyen regresyon testi eklendi. Düzeltme veri modeli değişikliği gerektirmedi.

İnceleme satırlarının 313'ü farklı/eksik PN ilişkileri, 20'si çelişen kaynak/PN eşleştirmeleri nedeniyle bekletildi. Geçersiz satırların 45'inde marka boş; SSD'nin 1.159. satırında Samples=0. Altı tam tekrar donanım/benchmark çoğaltmadı. İnceleme grupları için varsayımsal birleşim yapılmadı.

Kanıtlar:

- `import-output/part-number-diagnostic.sql-verification.json`
- `import-output/unicode-part-quarantine.sql-verification.json`
- `import-output/part-normalization.sql-verification.json`
- `import-output/actual-import/final-import.import-report.jsonl`

## 5. Gerçek SQL Server doğrulaması

Gerçek tablolar üzerinde SELECT ve `DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS` çalıştırıldı. Nihai sonuçlarda aşağıdaki hata sayılarının tamamı **0**:

- Boş/eksik marka ve ilişkisiz Hardware.
- Yinelenen slug, kaynak+kimlik, parça ilişkisi veya observation.
- Kaynak/Hardware/metric kategori/import batch FK eşleşme hatası.
- UserBenchmark kaynağı veya kaynak URL'si hatası.
- Uydurma ölçüm tarihi/birim/teknik özellik/üretici; yanlış yayın durumu.
- Aynı tür/markada farklı donanımlara bağlanmış çelişkili parça numarası.
- Devre dışı veya güvenilmeyen foreign key; check constraint ihlali.

Tüm altı CSV yeniden ayrıştırılarak gerçek SQL kayıtlarıyla karşılaştırıldı: **5.674 satırlık tam rapor, 5.289 benzersiz aktarılmış donanım, 0 değer uyuşmazlığı**. Kabul edilen satırların Hardware ID, marka, tam model, tür, kaynak ürün kimliği, URL, fingerprint, benchmark puanı, Rank, Samples, batch dosya adı/hash ve parça numarası ilişkileri kontrol edildi. Hedefi bulunan 5.294 rapor satırı, 5.289 yeni kayıt ve kabul edilen kayıtlara ait 5 tekrar satırıdır; diğer tekrar inceleme grubunda kaldığı için hedefi yoktur.

Kanıt: `import-output/after-import.sql-verification.json`, `import-output/final-sql-verification-console.log`.

## 6. İkinci import / idempotence

Önce aynı dosyalarla tekrar Dry Run yapıldı: **0 yeni, 0 güncelleme, 5.289 değişmeden kalan kayıt**, 333 inceleme, 46 geçersiz, 6 tekrar; 0 yeni slug çakışması ve 0 yazılan batch.

Ardından aynı gerçek import komutu ikinci kez, ayrı `import-output/repeat-import` rapor klasörüne çalıştırıldı. Gerçek sonuç: **0 yeni Hardware, 0 güncelleme, 0 yazılan batch, 0 başarısız batch**. SQL tablolarının tamamı ikinci import öncesi/sonrası sayım açısından aynı kaldı: benchmark, parça, harici referans veya batch çoğalmadı. İkinci çalıştırma yeni veri yazmadı.

Kanıtlar:

- `import-output/post-import-dry-run/20261010-133559-8176165.import-summary.json`
- `import-output/repeat-import/20261010-133801-9344176.import-summary.json`

## 7. Build, test ve Git

`dotnet restore PcBenchmark.slnx`, `dotnet build PcBenchmark.slnx` ve tüm `PcBenchmark.Tests` testleri çalıştırıldı. Unicode düzeltmesinden sonra tekrar doğrulandı: **restore başarılı; build 0 uyarı/0 hata; 57/57 test geçti, 0 başarısız, 0 atlanan**. Son test komutuna TRX raporu için yalnızca logger seçeneği eklendi. Testler gerçek SQL Server'a test verisi yazmadı.

`git diff --check` başarılı; InitialCreate değişmedi; model/migration farkı yok. `feature/backend` korundu, main'e geçilmedi, commit/push yapılmadı. CSV'ler, yerel import raporları, test çıktıları ve geçici SQL operasyon aracı Git tarafından hariç tutuldu. SQL operasyon aracı yeni bir solution projesi/uygulama endpoint'i değildir; yalnızca yerel yedek ve doğrulama için `import-output` altında tutulur.

Kalıcı kod düzeltmeleri: `UserBenchmarkCsvReader.cs` (PartKey/PartNumberComparer), `HardwareCsvImportService.cs` (parça anahtarlarının tüm eşleştirme adımlarında kullanımı), `CsvImportTests.cs` (görünmez Unicode işareti regresyon testi). Migration/model değişikliği yapılmadı.

## 8. Son durum ve rapor dosyaları

Migration ve gerçek aktarım artık uygulanmış durumda. 5.289 donanım taslak olarak SQL Server'da kayıtlı; yayın için ek işlem yapılmadı. 333 inceleme ve 46 geçersiz satır için insan incelemesi gerekir. Mevcut tablolar ve migration geçmişi korunur. SQL bağlantı/migration hatası oluşmadı; ek doğrulamada ortaya çıkan parça normalizasyon çelişkisi yukarıdaki dar kapsamlı düzeltmeyle giderildi.

Nihai dosyalar:

- `import-output/actual-import/final-import.import-summary.json` — net sonuç, yedek, SQL doğrulaması ve test sayıları.
- `import-output/actual-import/final-import.import-report.jsonl` — tüm 5.674 satırın nihai eşleştirmesi.
- `import-output/review.import-summary.json` — 333 inceleme satırı.
- `import-output/invalid.import-summary.json` — 46 geçersiz satır.
- `import-output/duplicate.import-summary.json` — 6 tekrar satırı.
- `import-output/after-import.sql-verification.json` — gerçek SQL son durumu ve değer kontrolü.
- `PcBenchmark.Tests/TestResults/csv-real-import-final.trx` — son 57 testin sonucu.

İlk import özeti `20261010-133030-6847958.import-summary.json` tarihsel brüt 5.291 yazmayı gösterir; nihai net durum için `final-import.import-summary.json` esas alınmalıdır. Veri düzeltme geçmişi silinmedi veya gizlenmedi.
