# PcBenchmark — 7. Aşama: Akıllı PC Toplama Sistemi

11 Ekim 2026. Branch: `feature/backend`. Mevcut solution ve Builder sayfası genişletildi. Yeni proje, hesap/authentication, kalıcı sistem tablosu veya migration eklenmedi. Commit/push yapılmadı. Çalışmaya başlarken git çalışma ağacı temizdi; diğer branch'lere geçilmedi.

## Çalışan kategoriler ve gerçek SQL

| Kategori | Gerçek Hardware sayısı | Builder durumu |
|---|---:|---|
| CPU | 1.427 | Arama, tek seçim, değiştirme, kaldırma |
| GPU | 1.146 | Arama, tek seçim, değiştirme, kaldırma |
| RAM | 91 | En fazla 4 ürün/kit seçimi; aynı üründen birden fazla seçilebilir |
| SSD | 1.023 | En fazla 8 cihaz; kapasite/model kimliği değişmeden korunur |
| HDD | 990 | En fazla 8 cihaz |
| USB | 612 | SQL sayısı doğrulandı; bu Builder sürümüne dahil değil |
| Anakart / PSU / kasa / soğutucu | Builder için ürün seçimi yok | Bilgilendirme; sahte ürün/kimlik oluşturulmaz |

Hardware ve BenchmarkResults toplamları ayrı ayrı 5.289. CPU/GPU/RAM/SSD teknik tablolarında 0 kayıt var. HddSpecifications, UsbSpecifications, SpecificationDataSources, StorageFieldObservations da boş. Bu nedenle ürün modellerinden soket, güç, DDR veya fiziksel ölçü çıkarılmadı.

SQL geçmişinde **çalışmaya başlamadan önce** InitialCreate, AddHardwareCsvImportSupport, AddStorageSpecificationEvidence ve AddHddUsbSpecifications kayıtlıydı. İki 6. aşama migration'ı bu aşamada uygulanmadı; geçmiş korunmuştur. Kesilen önceki turda yalnızca dosya/script okuma işlemi yapılmıştı.

## Arama, seçim ve saklama

Mevcut IHardwareCatalog / HardwareCatalog kullanılır. `/{tr|en}/pc-builder/search?kind=cpu&q=...` yalnızca CPU/GPU/RAM/SSD/HDD kabul eder; sayısal enum ve desteklenmeyen kategoriler 400 alır. Marka/model/part number araması SQL tarafında, maksimum 100 karakter ve 15 sonuçla çalışır. JavaScript 300 ms debounce, AbortController ve yanıt sıra kontrolü kullanır. SQL ürünleri JavaScript'e toplu yüklenmez.

`/{tr|en}/pc-builder/validate` antiforgery korumalı POST'tur. 8 KiB istek limiti, sürüm/liste/ID doğrulaması ve yanlış kategori engeli vardır. Seçimler tek bounded AsNoTracking identity sorgusuyla çözümlenir; ürün başına sorgu çalıştırılmaz. Production kaynağı ve yayın politikası catalog servisinden aynen korunur. Arama, sayfa ve doğrulama yanıtları cache edilmez; mevcut katalog cache ortam izolasyonu değişmez.

`pcbenchmark.build.v1` localStorage kaydı yalnızca sürüm ve ID'leri saklar. Eski/geçersiz JSON, null listeler, aşırı listeler ve hatalı ID türleri reddedilir. Restored ID'ler sunucuda yeniden doğrulanır; bulunmayan, gizli veya yanlış kategorideki ürün kaldırılır ve kullanıcı bilgilendirilir. RAM/SSD/HDD'de tekrar eden ID, ayrı fiziksel cihaz/kit olarak korunur; sıradaki cihaz ayrı değiştirilebilir/kaldırılabilir.

Başarısız sunucu doğrulaması saklanmaz ve paylaşılmaz. Yeniden deneme istenen seçimi korur. localStorage kapalıysa bellek içi seçim ve paylaşım kullanılabilir. Sistem sıfırlama tüm seçimleri temizler.

## Paylaşım ve katalog entegrasyonu

Örnek: `/tr/pc-builder?v=1&cpu=123&gpu=456&ram=789&ssd=101`. Tekrarlanan RAM/SSD/HDD parametreleri desteklenir. Maksimum 22 seçilebilir bileşen ve 2.048 karakter query limiti ile büyüme sınırlıdır; URL yalnızca sürüm ve ürün kimlikleri içerir.

Paylaşılan sistem sunucuda doğrulanır. Paylaşım URL'si localStorage'ın önüne geçer; ilk açılışta mevcut yerel sistemi otomatik üzerine yazmaz. CPU/GPU/RAM/SSD/HDD detaylarına Sistemime Ekle eklendi; sunucuda doğrulanan `add`/`slot` seçimi saklanan sisteme birleştirilir. Yanlış tür güvenli biçimde elenir. Mevcut karşılaştırma butonları korunur.

Canonical query içermez; mevcut SeoService/breadcrumb kullanılır. Builder ve kişisel kombinasyonlar noindex,follow kalır; sitemap kişisel sistemleri içermez. Harici yönlendirme parametresi kabul edilmez. Razor JSON kaçışları ve DOM textContent ile ürün adları HTML olarak çalıştırılmaz. Fiyat, FPS, darboğaz veya toplam puan üretilmez.

## Uyumluluk kuralları ve sınırlar

ICompatibilityService korunup VerifiedCompatibilityService ile genişletildi. Compatible, Incompatible, Unknown, NotEvaluated durumları ve ayrı kontrol sonuçları vardır. VerifiedValue kaynak HTTPS URL'si, doğrulama referansı ve geçerli doğrulama tarihi ister; facts ilgili HardwareId ile aynı olmalıdır. SQL'in legacy nullable teknik kolonları veya belirsiz kaynak alanları otomatik verified fact sayılmaz. Kullanıcı JSON'undan compatibility facts alınmaz.

Hazır domain kontrolleri: CPU/anakart soketi ve model bazlı BIOS desteği; RAM DDR, modül/yuva ve kapasite; CPU/GPU maksimum güç + doğrulanmış diğer yük karşısında PSU sürekli gücü; anakart/kasa form faktörü; GPU uzunluk/yükseklik/slot ve kasa sınırları; soğutucu yüksekliği; SATA/NVMe bağlantı desteği ve bağlantı sayısı. TDP, PBP ve MTP birbirinin yerine geçmez. Depolama kapasitesi veya RAM hızı ürün adından üretilmez.

Gerekli parça seçilmemişse kontrol NotEvaluated; seçili parçaların doğrulanmış alanları eksikse Unknown; kanıtlı çelişki varsa Incompatible. Kanıtlı tek kontrol Compatible olabilir. Tüm sistem, güç konnektörleri/paylaşılan PCIe hatları ve diğer henüz kapsanmayan kurallar nedeniyle yalnızca bu kontroller geçti diye Compatible ilan edilmez.

**Mevcut gerçek SQL ürünleri için aktif güvenilir alan bulunmadığından boş sistem NotEvaluated, parça seçili sistem Unknown'dur.** Uyumluluk fixture'ları yalnızca geçici SQLite/nesne testlerinde kullanılır; gerçek SQL'e yazılmaz. Gelecekte izinli ve alan bazında doğrulanmış teknik kaynak sağlayıcısı BuildSelection.Facts'i beslemelidir.

## TR/EN, responsive yapı ve doğrulama

Mevcut Bootstrap 5, Razor, Vanilla JS ve tema değişkenleri korunur. Dokuz bileşen kartı, seçili ürün listesi, sistem özeti ve uyumluluk kontrol listesi vardır. Mobilde seçim modalı tam ekran, masaüstünde yan özet kullanılır. Standart butonlar klavye ile çalışır; aramadan ArrowDown sonuçlara geçer; Bootstrap modal focus/Escape davranışı kullanılır. Loading, hata, boş sonuç, retry ve aria-live durumları vardır. TR/EN kaynakları tamamlandı.

**Görsel mobil/masaüstü tarayıcı doğrulaması tamamlanamadı.** Uygulama içi tarayıcı kullanılabilir değildi; Computer Use, Windows tarayıcısının geçerli URL'sini güvenilir biçimde belirleyemediği için otomasyonu durdurdu. Bu engel aşılmadı. Responsive markup/CSS ve DOM olayları otomatik test edildi; gerçek viewport/screenshot veya gerçek clipboard kontrolü yapılmış gibi raporlanmaz. Sonraki incelemede mobil/tablet/masaüstü, dark/light ve klavye ile manuel tarayıcı kontrolü yapılmalı.

- `dotnet restore PcBenchmark.slnx`: başarılı.
- `dotnet build PcBenchmark.slnx --no-restore -p:OutDir=<Temp/PcBenchmark-Stage7-Build>`: 0 hata / 0 uyarı. Mevcut Visual Studio debug DLL kilitlerine dokunmamak için çıktı ayrı temp klasörüne alındı.
- `dotnet test PcBenchmark.Tests --no-build --no-restore -p:OutDir=<aynı klasör>`: **256 başarılı / 0 başarısız / 0 atlanan**. Önceki 218 + yeni 38 test.
- Node: **29 yeni Builder testi**, üç mevcut comparison JS grubu başarılı. Node runner 32/32; eski gruplar kendi içlerinde ayrıca 28 senaryo içerir.
- Gerçek SQL Development HTTP: **25 başarılı kontrol**. TR/EN aramalar/sayfalar, 8 bileşenli multi seçim, paylaşım, seçili ürünlerin detayları ve üç static asset. Doğrulanmış paylaşım örneği `live-sql-http.json` içindedir.
- Önce/sonra tüm Hardware, BenchmarkResults, part number, external reference, eski kolonlar ve migration geçmişi birebir aynı. IsPublished 5.289 olarak korundu. `sql-unchanged.json` hash ve kontrol sonuçlarını taşır. Yeni dört tablo 0 kayıt.

Yalnızca mevcut salt okunur SQL kontrol aracını temp klasöründe derlerken NuGet güvenlik verisi erişimi için NU1900 ve sabit whitelist tablo isimli SELECT için EF1002 uyarısı oluştu. Solution build bu uyarıları üretmedi; bağlantı bilgileri çıktılara yazılmadı.

## Açılacak adresler ve sonraki adımlar

Development test sunucusu `https://localhost:7027/tr/pc-builder` ve `/en/pc-builder` üzerinde açık; HTTP 5127 HTTPS'e yönlenir. Mevcut Visual Studio/site sunucuları durdurulmadı. Sunucunun PID ve logları ignored `outputs/builder-stage7` içindedir.

Sonraki işler: görsel tarayıcı kontrolü; yeniden kullanım hakkı ve alan kanıtı doğrulanmış teknik veri sağlayıcısı; gerçek anakart/PSU/kasa/soğutucu katalogları; BIOS sürümü, konnektörler, PCIe hat paylaşımı ve profil bazlı RAM desteği. Kullanıcı hesabı veya SQL sistem kaydı bu aşamada gerekli değildir.

## Değişen dosyalar

Toplam **22 dosya**: 12 mevcut + 10 yeni. Önceki migration'lar, model snapshot, Hardware/Benchmark modelleri ve CPU/GPU/katalog/compare servis davranışları korunmuştur. Site CSS/JS dosyaları değiştirilmedi; Builder için ayrı asset'ler eklenmiştir.

| Dosya | Durum |
|---|---|
| `.gitignore` | Güncellendi |
| `PcBenchmark.Core/Services/Contracts.cs` | Güncellendi |
| `PcBenchmark.Infrastructure/DependencyInjection.cs` | Güncellendi |
| `PcBenchmark.Infrastructure/Services/HardwareCatalog.cs` | Güncellendi |
| `PcBenchmark.Web/Controllers/BuilderController.cs` | Güncellendi |
| `PcBenchmark.Web/Models/PageModels.cs` | Güncellendi |
| `PcBenchmark.Web/Resources/SharedResource.en.resx` | Güncellendi |
| `PcBenchmark.Web/Resources/SharedResource.resx` | Güncellendi |
| `PcBenchmark.Web/Resources/SharedResource.tr.resx` | Güncellendi |
| `PcBenchmark.Web/Views/Builder/Index.cshtml` | Güncellendi |
| `PcBenchmark.Web/Views/Hardware/Detail.cshtml` | Güncellendi |
| `PcBenchmark.Web/Views/Shared/_Layout.cshtml` | Güncellendi |
| `PcBenchmark.Core/Services/PcBuildContracts.cs` | Yeni |
| `PcBenchmark.Core/Services/VerifiedCompatibilityService.cs` | Yeni |
| `PcBenchmark.Infrastructure/Services/PcBuildService.cs` | Yeni |
| `PcBenchmark.Tests/JavaScript/builder-state.test.cjs` | Yeni |
| `PcBenchmark.Tests/JavaScript/builder-ui.test.cjs` | Yeni |
| `PcBenchmark.Tests/PcBuilderTests.cs` | Yeni |
| `PcBenchmark.Web/wwwroot/css/builder.css` | Yeni |
| `PcBenchmark.Web/wwwroot/js/builder-state.js` | Yeni |
| `PcBenchmark.Web/wwwroot/js/builder.js` | Yeni |
| `docs/Builder-Stage7.md` | Yeni |
