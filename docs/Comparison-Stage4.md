# 4. Aşama — CPU/GPU karşılaştırma sistemi

Tarih: 10 Ekim 2026. Branch: `feature/backend`. Başlangıçta çalışma alanı temizdi. Mevcut MVC controller, katalog servisi, karşılaştırıcı, Razor ekranları, localization ve SEO altyapısı genişletildi.

## Gerçek SQL Server doğrulaması

Mevcut Development User Secrets bağlantısıyla başlangıç ve sonuç kontrolleri salt okunur yapıldı:

| Veri | Kayıt sayısı |
|---|---:|
| Yayınlanmış CPU | 1.427 |
| Yayınlanmış GPU | 1.146 |
| Yayınlanmış CPU/GPU toplamı | 2.573 |
| Bütün Hardware kayıtları | 5.289 |
| BenchmarkResults | 5.289 |

**Bu aşamada SQL Server'a veri veya şema yazılmadı.** Yayın durumları, benchmark değerleri ve teknik özellikler değiştirilmedi. Yeni tablo, indeks veya migration oluşturulmadı; mevcut migration'lar değiştirilmedi. EF Core `has-pending-model-changes` sonucu model değişikliği olmadığını doğruladı.

Gerçek SQL Server'a bağlı, dışarıya port açmayan ASP.NET test sunucularında:

- Altı sıralama için CPU/GPU sayfalarının tamamı gezildi. Her sıralamada 1.427 CPU ve 1.146 GPU eksiksiz ve mükerrersiz bulundu.
- Kaynak puanı, Rank ve Samples sıralamaları SQL verileriyle karşılaştırıldı.
- TR/EN CPU ve GPU karşılaştırmaları gerçek marka/model, puan ve parça numaralarıyla render edildi.
- Ters ürün sırasının aynı canonical adresini üretmesi doğrulandı.
- Aynı ürün seçimi 400, CPU/GPU karışık seçim 404 döndürdü.
- Autocomplete sonuçlarının doğru türde ve en fazla 15 ürün olduğu doğrulandı.
- Production'da UserBenchmark araması `[]`, saklanan seçim doğrulaması ve ürünlü karşılaştırma adresleri 404 döndürdü.

Yerel kanıtlar Git dışında tutulur: `import-output/comparison-stage4/http.sql-report.json`, `performance.sql-report.json` ve JavaScript test raporları. SQL/HTTP raporunda `RealSqlServer=true`, `AllChecksPassed=true`.

## Kullanıcı akışı

CPU/GPU katalog kartlarında **Karşılaştır** butonu vardır. En fazla iki farklı, aynı tür ürün seçilebilir. Seçilen ürünlerin adları, türleri ve `1 / 2` veya `2 / 2` sayacı alt çubukta gösterilir. Ürün çıkarılabilir; ikinci farklı ürünle karşılaştırma adresine gidilir.

Seçimler `localStorage` içinde tutulur. Depolama okuma/yazma hataları yakalanır; seçim mevcut sayfada bellekte çalışmaya devam eder. Depolama kapalıysa sayfalar arası kalıcılık sağlanamaz. Saklanan adlar/kimlikler doğrudan katalog verisi olarak kullanılmaz: geri yükleme sırasında sunucunun mevcut görünürlük politikasıyla tekrar doğrulanır.

Karşılaştırma sayfasındaki iki arama alanı marka/model arar. İlk seçenek listesi 15 ürünle sınırlıdır; bütün katalog JavaScript'e yüklenmez. Arama 2–100 karakter, 250 ms debounce ve `AbortController` kullanır. Yanıt sırası ayrıca kontrol edilir; eski yanıt yeni seçimi değiştiremez. Yukarı/aşağı ok, Home/End, Enter ve Escape desteklenir. Bir alan düzenlenince eski slug seçimi temizlenir. İki farklı sonuç seçilmeden gönderme etkinleşmez.

JavaScript kapalı olduğunda sınırlı select listeleri ve sunucu tarafında `q` araması kullanılabilir. Client kontrolleri kullanıcı deneyimi içindir; tür, slug, görünürlük ve farklı ürün koşulları sunucuda tekrar kontrol edilir.

## Endpoint'ler ve HTTP davranışı

Yeni servis veya controller eklenmedi. Mevcut `HardwareController` içinde iki salt okunur endpoint eklendi:

| Adres | Davranış |
|---|---|
| `/{tr|en}/hardware/{cpu|gpu}/search?q=...` | Normalize edilmiş 2–100 karakter sorgu; SQL filtreleme; en fazla 15 `id/slug/name/kind` sonucu. Geçersiz sorgu 400; katalog kullanılamıyorsa 503. |
| `/{tr|en}/hardware/{cpu|gpu}/selection?slugs=...&slugs=...` | Bir veya iki benzersiz slug için mevcut ortamda görünür ürün doğrulaması. Geçersiz seçim 400; görünmeyen/yanlış tür ürün 404. |

Her iki JSON yanıtı `Cache-Control: no-store` kullanır. Mevcut `/{culture}/compare/{kind}/{left?}/{right?}` rotası korundu. İki geçerli query seçimi paylaşılabilir slug rotasına yönlendirilir. Hatalı slug, bulunmayan veya yayınlanmamış ürün ve yanlış tür 404; aynı ürün 400 döndürür.

## Karşılaştırma içeriği ve ölçüm güvenliği

İki ürün başlık kartında marka, model, tür, varsa parça numarası, detay ve kaynak bağlantısı bulunur. Donanım değiştirme bağlantısı ilgili arama alanına odaklanır.

Mevcut `SpecificationRows` kullanılır. CPU için çekirdek/thread, temel/boost frekans, soket ve güç; GPU için VRAM, veri yolu, bellek tipi ve güç gösterilir. Eksikler **Veri bulunmuyor / No data available** olarak render edilir. Her iki tarafta bilinen farklı teknik değerler vurgulanır; eksiklik performans farkı gibi sunulmaz.

Benchmark kartları her ürün için ayrı kaynak, kaynak puanı, kaynağa özel Rank, Samples, ölçüm türü, senaryo, metodoloji, tarih, birim ve karşılaştırılabilirlik durumunu gösterir. Kaynak ürün URL'si mevcut external reference ilişkisinden alınır. Kaynağı olmayan teknik veriler model adından tahmin edilmez.

Mevcut UserBenchmark ölçümleri `IsComparable=false` olduğundan **kazanan, yüzde farkı veya performans üstünlüğü üretilmez**. Bu kayıtlar için doğrulanmış karşılaştırma tablosu oluşmaz. Rank'ın yalnızca ilgili kaynağa ait olduğu açıkça belirtilir. Bilinmeyen birim, tarih ve metodoloji uydurulmaz.

Gelecekteki doğrulanmış ölçümler için mevcut `BenchmarkComparer` korundu ve kontrolleri güçlendirildi: aynı donanım türü, farklı Hardware kimliği, sonucun doğru Hardware/kategoriye ait olması, `IsComparable=true`, bilinen ölçüm tarihi ve birim, dolu senaryo/metodoloji, aynı kaynak/metrik/senaryo/metodoloji, aynı birim/ölçüm türü ve puan yönü gerekir. Yalnızca bu koşulları sağlayan çiftler mevcut fark tablosuna girebilir; sıfıra bölünmez. Bu aşamada yeni performans grafiği veya FPS verisi eklenmedi.

## Katalog sıralamaları ve performans

Desteklenen `sort` değerleri:

| Değer | Anlamı |
|---|---|
| `az` | Model A–Z; eşitlikte Id artan |
| `za` | Model Z–A; eşitlikte Id azalan |
| `score-desc` | Son uygun kaynak gözleminin puanı azalan; eşitlikte Id artan |
| `score-asc` | Kaynak puanı artan; eksik puanlar sonda; eşitlikte Id artan |
| `rank` | Kaynak sırası artan; eksikler sonda; eşitlikte Id artan |
| `samples` | Örneklem sayısı azalan; eksikler sonda; eşitlikte Id artan |

Sıralama ve sayfalama SQL tarafındadır; kart ve sıralama aynı en son uygun gözlemi kullanır. Mevcut marka filtresinin yapısı ve sayfalama parametreleri korundu. Kaynak sıralamasının farklı metodolojiler arasında kesin performans üstünlüğü ifade etmediği katalogda açıklanır.

Son benchmark kimlikleri SQL'de Hardware bazında bir kez gruplanıp left join ile eşleştirilir. Her ürün için tekrarlanan alt sorgular kaldırıldı. `AsNoTracking`, CancellationToken ve sınırlı projeksiyonlar korundu. Arama sonuçları cache'e eklenmez; mevcut Development/public cache anahtarı izolasyonu korunur.

24 ürünlük yerel SQL Server ölçümünde CPU Rank sorgusu 1.693 ms'den **89 ms**'ye indi. İyileştirme sonrası ilk CPU sorgusu, bağlantı/EF hazırlığı dahil **1.357 ms**; diğer katalog sorguları **39–93 ms** idi. Bunlar tek yerel ölçümdür, production yük testi değildir.

Mevcut Hardware `(Kind, IsPublished, Model)`, benzersiz Slug ve BenchmarkResult Hardware/kaynak/metrik indeksleri kullanıldı. Bu veri hacminde yeni indeks için gerekçe oluşmadı. Sayfalama için benzersiz sıralama yaklaşımı [EF Core belgelerine](https://learn.microsoft.com/en-us/ef/core/querying/pagination) uygundur; istek iptali [AbortController](https://developer.mozilla.org/en-US/docs/Web/API/AbortController) ile sağlanır.

## SEO, güvenlik ve ortam politikası

- Dinamik title ve iki modelin adını içeren description mevcut `SeoService` üzerinden üretilir.
- Canonical slug'lar ordinal sırayla oluşturulur. Ürün sırası ekran üzerinde korunur; iki ters URL aynı canonical/OG adresini üretir.
- TR/EN alternatif adresleri, Open Graph ve breadcrumb altyapısı korunur.
- Eksik veya doğrulanmamış karşılaştırmalar noindex'tir. UserBenchmark kayıtları Development'da da noindex kalır.
- UserBenchmark kullanım izni doğrulanmadan Production/diğer ortamlarda görünürlük açılmadı. JSON endpoint'leri ve saklanan seçimler de bu politikaya tabidir.
- EF sorguları parametrelidir. Slug uzunluğu/biçimi ve sıralama whitelist ile doğrulanır. Razor encoding korunur; JavaScript ürün adlarını `textContent` ile gösterir. Dış bağlantılar yalnızca HTTPS, `noopener noreferrer` ile render edilir.
- Bağlantı bilgileri kaynak koduna veya test raporlarına yazılmadı.

## Responsive ve erişilebilirlik kontrolünün sınırı

Mevcut tema değişkenlerini kullanan ayrı `comparison.css` eklendi; mevcut `site.css` ve `site.js` değiştirilmedi. Başlık/benchmark kartları Bootstrap ile dar ekranda alt alta gelir. Teknik tablo yatay kaydırılabilir ve klavyeyle odaklanabilir. Mobil alt çubuk iki sütunlu yerleşim kullanır. `ResizeObserver` ile çubuğun gerçek yüksekliği kadar sayfa alt boşluğu ayrılır; resize fallback'i de vardır.

Loading, hata ve boş sonuç durumları; combobox/listbox rolleri, live status, erişilebilir kaldırma etiketleri ve klavye seçim davranışı eklendi. JavaScript DOM olay testleri çubuğun alan ayırma, seçim, kaldırma ve arama davranışlarını doğruladı.

**Gerçek tarayıcıda mobil görsel test tamamlanamadı.** Computer-use aracı, mevcut Windows tarayıcı URL'sini politika denetimi için yeterli güvenle belirleyemediğini bildirip bilgisayar kullanımını durdurdu. Bu nedenle ekran görüntüsü, gerçek mobil viewport veya dark/light görsel kontrolü başarılı olarak raporlanmıyor. Manuel kontrolde 360/390/768 px genişlik, uzun ürün adları, açık klavye, yatay tablo kaydırma ve iki tema denenmelidir. Tarayıcı otomasyonu durdurulduktan sonra UI işlemi yapılmadı.

## Test sonuçları

| Kontrol | Sonuç |
|---|---|
| `dotnet restore PcBenchmark.slnx` | Başarılı |
| `dotnet build PcBenchmark.slnx` | Başarılı; 0 hata / 0 uyarı |
| `dotnet test PcBenchmark.Tests` | **93 başarılı; 0 başarısız; 0 atlanan** |
| JavaScript seçim kuralları | **13 başarılı** |
| JavaScript çubuk DOM olayları | **6 başarılı** |
| JavaScript autocomplete DOM olayları | **9 başarılı** |
| Gerçek SQL Server/HTTP | Tüm kontroller başarılı |
| Gerçek mobil görsel kontrol | Araç engeli nedeniyle tamamlanmadı |

23 yeni xUnit vakası CPU/GPU çiftleri, yanlış tür, aynı ürün, gizli ürün, slug, arama sınırları, selection endpoint'i, altı sıralama/sayfalama, boş benchmark, doğrulanmamış ölçümler, Production ve TR/EN canonical/SEO kontrollerini kapsar. Önceki testler korundu; aynı ürün için beklenen HTTP davranışı 400 olarak güncellendi.

JavaScript testleri standart Node modülleriyle çalışır; uygulamaya npm/framework bağımlılığı eklenmedi. Bu oturumda Node test çalışma ortamında yürütüldü. Node.js kurulu bir ortamda tekrar çalıştırmak için:

```powershell
node PcBenchmark.Tests/JavaScript/comparison-state.test.cjs
node PcBenchmark.Tests/JavaScript/comparison-tray.test.cjs
node PcBenchmark.Tests/JavaScript/comparison-search.test.cjs
```

xUnit TRX çıktısı: `PcBenchmark.Tests/TestResults/comparison-stage4.trx`. DOM testleri gerçek tarayıcı layout testinin yerine geçmez.

## Değiştirilen ve eklenen dosyalar

Değiştirilenler:

- `PcBenchmark.Core/Services/Contracts.cs`: sıralama whitelist'i ve karşılaştırma güvenlik kontrolleri.
- `PcBenchmark.Infrastructure/Services/HardwareCatalog.cs`: SQL sıralama/toplu benchmark eşleştirmesi; detay sorgusunda ilişkili parça numaraları.
- `PcBenchmark.Web/Controllers/HardwareController.cs`: JSON arama/seçim, HTTP doğrulama, canonical ve dinamik description.
- `PcBenchmark.Web/Models/PageModels.cs`: karşılaştırma sütun modeli ve fallback arama bilgisi.
- `PcBenchmark.Web/Views/Hardware/Catalog.cshtml`: kart seçim butonu, sıralama seçenekleri ve bağlantı metinleri.
- `PcBenchmark.Web/Views/Hardware/Compare.cshtml`: mevcut seçici/tablo üzerine autocomplete, kartlar ve güvenli kaynak sunumu.
- `PcBenchmark.Web/Views/Shared/_Layout.cshtml`: yeni karşılaştırma asset/partial bağlantıları.
- `PcBenchmark.Web/Resources/SharedResource.resx`, `.tr.resx`, `.en.resx`: TR/EN metinleri.
- `PcBenchmark.Tests/BenchmarkComparerTests.cs`, `CatalogTests.cs`, `ContentPageTests.cs`: mevcut fixture/HTTP beklentilerini yeni doğrulamalara uyarlama.

Eklenenler:

- `PcBenchmark.Web/Views/Hardware/_ComparisonProduct.cshtml`.
- `PcBenchmark.Web/Views/Hardware/_ComparisonBenchmarks.cshtml`.
- `PcBenchmark.Web/Views/Shared/_CompareTray.cshtml`.
- `PcBenchmark.Web/wwwroot/css/comparison.css`.
- `PcBenchmark.Web/wwwroot/js/comparison-state.js`, `comparison.js`.
- `PcBenchmark.Tests/ComparisonTests.cs`.
- `PcBenchmark.Tests/JavaScript/comparison-state.test.cjs`, `comparison-tray.test.cjs`, `comparison-search.test.cjs`.
- `docs/Comparison-Stage4.md`.

Frontend branch'ine geçilmedi. Katalog marka filtrelemesinin yerleşimi değiştirilmedi; yalnızca istenen sıralama seçenekleri eklendi. Ortak Razor dosyalarında frontend ekibiyle merge sırasında çakışma ihtimali vardır. Commit/push yapılmadı; kaynak CSV'ler ve User Secrets değiştirilmedi.

## Çalıştırma adresleri

Görsel test için açılan yerel sunucu build öncesinde kapatıldı. Yeniden başlatmak için:

```powershell
dotnet run --project PcBenchmark.Web --launch-profile http
```

Mevcut profil Development ortamını kullanır:

- `http://localhost:5102/tr/hardware/cpu`
- `http://localhost:5102/tr/hardware/gpu`
- `http://localhost:5102/tr/compare/cpu`
- `http://localhost:5102/tr/compare/gpu`
- `http://localhost:5102/en/compare/cpu`
- `http://localhost:5102/en/compare/gpu`

Gerçek SQL verileriyle doğrulanan örnek çiftler:

- `/tr/compare/cpu/cpu-intel-core-i9-14900ks/cpu-intel-core-i9-14900kf`
- `/tr/compare/gpu/gpu-amd-rx-7900-xtx/gpu-amd-rx-9070-xt`

TR yerine EN için `/en/` kullanılır. HTTPS tercih edilirse mevcut `https` profilinin adresi `https://localhost:7009`'dur.
