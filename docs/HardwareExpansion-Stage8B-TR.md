# PcBenchmark — 8B: migration ve gerçek ürün aktarımı

11 Ekim 2026. Branch: `feature/hardware-expansion`. Hedef: mevcut Development User Secrets bağlantısıyla `localhost / PcBenchmark`. Bağlantı dizesi veya secret bu rapora yazılmadı. Önceki aşamanın çalışma ağacı korundu; checkout/reset/stash, commit veya push yapılmadı.

Migration uygulandı ve dört gerçek Noctua CPU soğutucusu aktarıldı. Anakart, PSU ve kasa için incelenen kaynaklarda yeterli ticari yeniden yayımlama hakkı doğrulanamadığından ürün aktarılmadı. Dört kategorinin backend altyapısı hazırdır; üç kategori henüz boş kalır. Bu rapor 8. aşama raporundaki “migration uygulanmadı / import yapılmadı / şema okuma kapalı” durumunun sonraki, kullanıcı tarafından yetkilendirilmiş güncellemesidir.

## 1. Migration ve yedek

Uygulanan migration: **`20261011121211_AddHardwareExpansionSpecifications`**.

Uygulama öncesinde SQL history ile mevcut EF migration geçmişi karşılaştırıldı. Aşağıdaki dört migration zaten uygulanmıştı; yalnızca hedef migration eksikti:

1. `20261009234940_InitialCreate`
2. `20261010131343_AddHardwareCsvImportSupport`
3. `20261010213429_AddStorageSpecificationEvidence`
4. `20261011010123_AddHddUsbSpecifications`

Migration'ın Up işlemleri ve [üretilmiş SQL scripti](AddHardwareExpansionSpecifications.sql) incelendi. İşlemler yeni tablolar, indeksler ve constraint'ler ile mevcut `MotherboardSpecification` tablosuna dokuz nullable sütun ekler. Up akışında mevcut ürünleri/benchmarkları silen, güncelleyen veya tabloları yeniden oluşturan işlem yoktur. Script SHA256: `65B05E7E111185EACD83830E723F6B22AC88D919CB15683E4065217CE68A26D4`.

Migration öncesinde yeni `COPY_ONLY` ve `CHECKSUM` SQL yedeği oluşturuldu:

```text
C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\PcBenchmark_PreStage8B_20261011-122846_3a3479281bd545319e32cabd723aa29a.bak
```

- SQL Server yedek zamanı: `2026-10-11 15:28:46`.
- Boyut: `17.916.928` byte; backup set UUID: `4a09418d-443a-4795-a9be-a660f00d88a6`.
- `RESTORE VERIFYONLY WITH CHECKSUM`: başarılı.
- Ayrı ve yeni isimli doğrulama veritabanına gerçek restore: başarılı.
- Restore edilen veritabanında `DBCC CHECKDB`: başarılı.
- Restore edilen eski tabloların satır sayıları ve SHA256 hash'leri asıl veritabanıyla aynı.
- Yalnızca bu işlemde oluşturulan geçici restore veritabanı kaldırıldı; `.bak` dosyası saklandı.

Migration uygulanmadan hemen önce yedek ve SQL başlangıç hash'leri tekrar doğrulandı. Uygulama sonrasında `__EFMigrationsHistory` beş kayıt içeriyor; yalnızca hedef migration eklendi. Eski 20 tablonun mevcut sütun/satır hash'leri migration adımında değişmedi. Yeni `PowerSupplySpecifications`, `CaseSpecifications`, `CpuCoolerSpecifications`, `HardwareSpecificationEvidence`, `HardwareSpecificationProductReferences` tabloları ve anakartın toplam 13 sütunu doğrulandı.

Kanıtlar: `outputs/hardware-stage8b/verified-backup.json`, `migration-result.json`, `sql-before.json`.

## 2–5. Aktarılan ürünler ve sayımlar

| Kategori | Önce | Eklenen | Sonra |
|---|---:|---:|---:|
| Motherboard | 0 | **0** | 0 |
| PowerSupply | 0 | **0** | 0 |
| Case | 0 | **0** | 0 |
| CpuCooler | 0 | **4** | 4 |
| Toplam Hardware | 5.289 | **4** | **5.293** |
| BenchmarkResults | 5.289 | **0** | **5.289** |
| Brands | 124 | **1** | 125 |

Yeni marka `Noctua`; eski marka kayıtları korunmuştur. Aktarılan ürünler:

| Hardware ID | Tam model / üretici ürün kodu | Üretici EAN | Resmî kanıt |
|---:|---|---|---|
| 5292 | NH-D15 G2 | 9010018000405 | [Teknik özellikler](https://www.noctua.at/en/products/nh-d15-g2/specifications) |
| 5293 | NH-U12A | 9010018000160 | [Teknik özellikler](https://www.noctua.at/en/products/nh-u12a/specifications) |
| 5294 | NH-U12S | 4716123314943 | [Teknik özellikler](https://www.noctua.at/en/products/nh-u12s/specifications) |
| 5295 | NH-L9a-AM5 | 9010018000344 | [Teknik özellikler](https://www.noctua.at/en/products/nh-l9a-am5/specifications) |

SQL identity değerlerinde önceden boşluk bulunduğundan en yüksek ID, toplam satır sayısı değildir. Model ve varyanta özgü URL, tam üretici ürün kodu ve EAN kontrol edildi; EAN checksum doğrulandı. G2'nin HBC/LBC varyantları veya chromax.black modelleri bu kayıtlarla birleştirilmedi. Üreticinin tam model/ürün kodu parça kimliği olarak saklandı; ayrı bir sayısal MPN uydurulmadı. EAN `noctua-ean:<EAN>` kaynak ürün kimliğinde ve inceleme belgesinde tutulur.

Yeni ürün kimlikleri `HardwareSpecificationProductReferences` içinde saklanır. Mevcut benchmark kaynaklarına bağlı `HardwareExternalReferences` / `HardwarePartNumbers` kayıtlarına müdahale edilmedi. Yeni benchmark, rank, puan veya benchmark kaynağı oluşturulmadı.

## 6–7. Veri kaynakları ve yeniden kullanım kanıtı

Gerçek import için kullanılan kaynak yalnızca **Noctua'nın kendi resmî ürün teknik metinleridir**. Hak sahibi Noctua / Rascom Computerdistribution Ges.m.b.H. olarak doğrulandı. [Legal information](https://www.noctua.at/en/legal-information) ve [Press & media](https://www.noctua.at/en/press) sayfaları, Noctua'nın kendi oluşturduğu metin ve diğer materyaller için geri alınabilir, ücretsiz, münhasır olmayan kullanım izni yayımlar; kullanım yalnızca ticari olmayan amaçlarla sınırlandırılmamıştır. Bu birinci taraf izin kapsamında yukarıdaki dört ürünün kendi teknik metinlerinin yeniden kullanımı uygun kabul edildi. Üçüncü taraf inceleme/satıcı içeriği aktarılmadı.

İzin incelemesi ve kapsamı [Noctua-Stage8B-RightsReview.json](Noctua-Stage8B-RightsReview.json) dosyasında kayıtlıdır. Dosya SHA256: `0E9E4FF50CD1E455578A881172AACDCC2A2AC2E82EBFDF24AB414B07038ECCD5`. SQL'deki `SpecificationDataSources` kaydı izin URL'sini, review referansını/hash'ini, attribution, review tarihini, revision ve dataset hash'ini saklar. Yalnızca bu gözden geçirilmiş snapshot için `ImportAllowed`, `CommercialReuseVerified`, `UpstreamRightsVerified` true yapıldı.

İzin geri alınabilir. Gelecek kaynak güncellemeleri öncesinde yeniden kontrol edilmelidir. Uygulama her yeni kategori isteğinde SQL hak bayraklarını kontrol eder; hak iptali registry'ye işlendiğinde yeni ürünler gizlenir. Bu kontrol Noctua'nın sitesindeki gelecekteki değişiklikleri kendiliğinden izleyen bir servis değildir.

İncelenen diğer kaynaklar:

| Kaynak | Anakart / PSU / kasa / soğutucu kayıtları | Hak durumu | ImportAllowed |
|---|---|---|---|
| [docyx/pc-part-dataset](https://github.com/docyx/pc-part-dataset) | 4.973 / 3.438 / 6.626 / 2.851 | Repo MIT; PCPartPicker kökenli veri için upstream ticari yeniden dağıtım yetkisi doğrulanmadı. | false |
| [iBlessi/pc-builder-parts](https://github.com/iBlessi/pc-builder-parts) | 16 / 12 / 15 / 0 | Repo CC BY 4.0; yayıncı izni üretici/diğer üçüncü taraf hak zincirini kanıtlamıyor. | false |
| [BuildCores OpenDB](https://github.com/buildcores/buildcores-open-db) | 3.701 / 3.300 / 3.804 / 2.413 | CC BY-NC-SA 4.0; [NOTICE](https://github.com/buildcores/buildcores-open-db/blob/main/NOTICE.md) ve [lisans rehberi](https://github.com/buildcores/buildcores-open-db/blob/main/docs/licensing/README.md) kapsamında gerekli yazılı ticari grant alınmadı. | false |
| [MSI resmî katalog / şartlar](https://www.msi.com/page/website-terms-of-use) | 1 anakart örneği incelendi; katalog toplamı sayılmadı | İçeriğin ticari yeniden yayımlanmasına uygun izin bulunmadı. | false |
| [Corsair resmî katalog / şartlar](https://www.corsair.com/us/en/s/terms-of-use) | 1 PSU örneği incelendi; katalog toplamı sayılmadı | Ticari kullanım için gereken yazılı izin alınmadı. | false |
| [Fractal resmî katalog](https://www.fractal-design.com/products/cases/meshify-series/meshify-3/meshify-3-black-solid/) | 1 kasa örneği incelendi; katalog toplamı sayılmadı | Yeniden kullanım grant'i doğrulanmadı; erişilemeyen şart sayfaları izin sayılmadı. | false |
| [Open Icecat / Open Content License](https://iceclog.com/open-content-license/) | Bu işlemde kategori feed'i alınmadı; sayım yok | Hesap/feed erişimi, sponsor kapsamı ve ilgili lisans yükümlülükleri bu proje için tamamlanmadı. Bu, hizmetin bütün ticari kullanımlara kapalı olduğu anlamına gelmez. | false |
| Noctua resmî teknik metinleri | 0 / 0 / 0 / **4 incelenmiş ürün** | Hak sahibinin kendi kullanım izni, model/alan kanıtları ve attribution doğrulandı. | **true — yalnızca incelenen snapshot** |

Üç repository'nin sayıları 8. aşamada sabitlenen indirilebilir snapshot'lardır; güncel katalog toplamları veya kaynaklar arası tekilleştirilmiş sayılar değildir. Revision ve alan kapsamı [8. aşama raporundadır](HardwareExpansion-Stage8-TR.md). Hiçbir repo lisansı üçüncü taraf veri sahiplerinin izni olarak kabul edilmedi. Noctua'daki dört ürün de bütün kataloğun sayımı değildir.

Üretici sayfaları araştırma aracıyla okunarak manuel incelendi. Doğrudan HTTP arşivleme isteğinin ilk 429 yanıtında duruldu; tekrar, bypass veya crawler çalıştırılmadı. Saklanan hash'ler incelenmiş normalize JSON'un fingerprint'leridir; indirilmiş ham üretici HTML'inin hash'i olarak sunulmaz.

## 8. Teknik özellikler, Dry Run ve import

Dört `CpuCoolerSpecifications` satırı ve **16 doğrulanmış alan / 16 evidence kaydı** oluşturuldu:

| Model | HeightMm | FanSizeMm | FanCount | SupportedSockets |
|---|---:|---:|---:|---|
| NH-D15 G2 | 168 | 140 | 2 | Resmî sayfadaki 10 soket |
| NH-U12A | 158 | 120 | 2 | Resmî sayfadaki 10 soket |
| NH-U12S | 158 | 120 | 1 | Resmî sayfadaki 10 soket |
| NH-L9a-AM5 | 37 | 92 | 1 | AM5 |

İlk üç ürün için kaynakta açıkça listelenen soketler: AM5, AM4, LGA1700, LGA1851, LGA1954, LGA1156, LGA1155, LGA1150, LGA1151, LGA1200. Bunlar mevcut ürün sayfasının gözlemidir; eski kutuların montaj kiti içeriğine ilişkin ek bir varsayım değildir. `CoolerType`, `RadiatorSizeMm`, `NoiseLevelDb` null bırakıldı. Fan gürültüsü bütün soğutucunun gürültüsü sayılmadı; NSPR/TDP'den güç ihtiyacı üretilmedi.

Önce mevcut SQL üzerinde Noctua snapshot Dry Run çalıştırıldı: ExactMatch=0, ReviewRequired=0, NotFound=4, SavedRows=0, DatabaseUnchanged=true. Dört yeni kimlik için ayrı onboarding incelemesi oluşturuldu. Kaynak kaydı ve snapshot digest'i karşılaştırılarak `ImportApprovedAsync` ile transaction içinde aktarım yapıldı. Sonuç: CreatedHardware=4, InsertedEvidence=16. Aynı snapshot yeniden çağrıldığında CreatedHardware=0, InsertedEvidence=0, UnchangedEvidence=16; idempotency doğrulandı.

Yeni ürünler importer'da önce yayımlanmamış olarak oluşturuldu. Sonra yalnızca hakları doğrulanmış bu dört yeni ID yayımlandı; eski kayıtların `IsPublished` değerleri değişmedi. İzin kaydı ve evidence bilgileri detail JSON yanıtında attribution ile sunulur.

Snapshot revision: `noctua-web-snapshot-20261011-7762EB0943CC2DAB`.
Snapshot SHA256: `7762EB0943CC2DAB69DB76EE5E64D7E1E0C97DD6655BBF950C14246C093158A4`.

Kanıtlar: `outputs/hardware-stage8b/approved-noctua-snapshot.json`, `noctua-pre-import-dry-run.json`, `noctua-import-result.json`. Gözden geçirilmiş onboarding kimlikleri normalize snapshot ile hak inceleme belgesinden üretilir.

## 9. PC Builder ve katalog backend

`HardwareExpansion:ReadApprovedSchema=true` migration sonrasında etkinleştirildi. Dört yeni kategori mevcut backend katalog ve seçim servislerinde desteklenir. Gerçek SQL üzerinde dört soğutucunun Production katalog/detail çözümlemesi ve Builder seçimi ayrı ayrı başarılı oldu. Yanlış kategori ID'leri reddedildi; mevcut CPU seçimi regresyon kontrolünden geçti. Eksik CPU/kasa/güç/BIOS kanıtı varsa uyumluluk `Unknown` kalır.

Yeni JSON endpointleri:

- `/{culture}/api/hardware-expansion/{kind}`
- `/{culture}/api/hardware-expansion/{kind}/{slug}`
- `/{culture}/hardware/{kind}/{slug}` — yeni dört türün detay bağlantısı, JSON yanıtı

`kind`: motherboard, psu, case, cooler; culture: tr/en. Liste en fazla 100 ürün döndürür. Detaylar nullable specification, izinli alan kanıtı, kaynak URL, lisans URL ve attribution içerir. Bu endpointler Razor sayfası oluşturmaz.

Gerçek localhost HTTP kontrolü Development ortamında çalıştırıldı: dört kategori 200 verdi (sayılar 0/0/0/4); dört Noctua detay endpointi 200 ve dörder evidence verdi; mevcut `pc-builder/search?kind=cooler&q=Noctua` endpointi dört ürünü döndürdü. Geçici uygulama kontrol sonrası kapatıldı. Production görünürlüğü ayrıca gerçek SQL servis doğrulamasında ve otomatik endpoint testlerinde denetlendi.

Mevcut localStorage ve paylaşım URL sözleşmeleri korunmuştur. Builder'ın Razor/CSS/JavaScript'i değiştirilmediği için frontend'de yeni kategori seçim deneyiminin görünür olması ayrıca diğer geliştiricinin ekranlarına bağlıdır. Backend seçimi doğrulanmış olması, yeni frontend ekranının geliştirildiği anlamına gelmez.

## 10–12. Eski kayıtlar, testler ve toplam

Eski **5.289 Hardware** satırının bütün mevcut sütunları (IsPublished dahil) ve **5.289 BenchmarkResults** satırı işlem öncesi/sonrası PK sıralı hash ile eşleşti. Eski marka, external reference, part number ve diğer tablo satırları da korundu. Yalnızca dört yeni Hardware, bir Noctua marka, bir izinli SpecificationDataSource, dört source product reference, dört cooler specification ve 16 evidence eklendi; migration history/schema değişikliği ayrıca kaydedildi.

- `dotnet restore PcBenchmark.slnx`: başarılı.
- `dotnet build PcBenchmark.slnx --no-restore`: başarılı; 0 hata, 0 uyarı.
- `dotnet test PcBenchmark.slnx --no-restore`: **331 geçti, 0 başarısız, 0 atlanan**. Mevcut katalog ve Builder regresyonları dahil.
- Yeni testler: dört kategori JSON detay/list endpointleri ve attribution; izin iptalinin cache beklemeden görünürlüğü kaldırması; uygun birinci taraf web snapshot revision'ının hak denetimini aşmadan import edilmesi.
- Migration/model uyumu ve `git diff --check`: başarılı.
- Final SQL: Hardware **5.293**, BenchmarkResults **5.289**, CPU soğutucu **4**, diğer üç yeni kategori **0**, evidence **16**, kaynak ürün referansı **4**.

Kanıtlar: `outputs/hardware-stage8b/sql-final.json`, `http-smoke.json`, `noctua-import-result.json`, `outputs/hardware-stage8b-tests/stage8b-full.trx`. İşlem yardımcı konsolu `outputs/hardware-stage8b/operations` içindedir. Yerel operasyon çıktıları `.gitignore` ile hariç tutulur; hak inceleme belgesi ve bu rapor review için çalışma ağacındadır.

## Bu adımda değişen dosyalar ve frontend sınırı

8. aşama değişikliklerine ek olarak:

- `PcBenchmark.Infrastructure/Services/HardwareExpansionImportService.cs`: Git SHA olmayan, gözden geçirilmiş üretici web snapshot revision etiketi kabul edilir; SHA256 ve kalıcı exact rights approval denetimleri korunur.
- `PcBenchmark.Infrastructure/Services/HardwareCatalog.cs`: yalnızca dört yeni kategoride hak iptalinin iki dakikalık cache ile gecikmemesi sağlanır; mevcut altı kategori cache/filtre/arama/sıralama davranışı korunur.
- `PcBenchmark.Web/Controllers/HardwareExpansionController.cs`: yalnızca backend JSON katalog/detail endpointleri.
- `PcBenchmark.Web/appsettings.json`: uygulanmış yeni şemanın okunması etkinleştirilir.
- `PcBenchmark.Tests/HardwareExpansionTests.cs`: yukarıdaki beş ek test vakası.
- `.gitignore`: yerel 8B operasyon/test çıktıları.
- `docs/Noctua-Stage8B-RightsReview.json` ve bu rapor.

**Hiçbir Razor, CSS, JavaScript, wwwroot, navbar/layout veya frontend partial dosyası değiştirilmedi.** Arkadaşınızın frontend değişiklikleri ezilmedi. Ortak backend dosyalarında olağan merge riski bulunabilir; bu dosyaların diff'leri incelenebilir. Commit/push yapılmadı. Üç boş kategori için uygun hak zinciri veya hak sahibinden yazılı izin olmadan import yapılmamalıdır.
