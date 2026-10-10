# PcBenchmark — doğrulama sonucu

Tarih: **10 Ekim 2026**, Europe/Istanbul.

## Derleme ve paketler

- SDK: **10.0.401**; hedef framework: **net10.0**.
- ASP.NET Core çalışma zamanı: **10.0.12**.
- EF Core SQL Server / Design / test SQLite paketleri: **10.0.12**.
- NuGet restore başarılı; dört proje ve proje referansları doğrulandı.
- Son solution build: **0 hata, 0 uyarı**.
- Bootstrap **5.3.8**, Bootstrap Icons **1.13.1**, yerel dosyalardan sunuluyor.
- Uygulamada Vue, React, Angular, Blazor ve jQuery kullanılmıyor.

## Testler

**27 test geçti; başarısız veya atlanan test yok.**

- Kaynak, ölçüm, senaryo ve metodoloji eşleşmesi; yüksek/düşük değer yönü; güncel ölçüm seçimi; sıfıra bölme koruması.
- Import ekleme ve yinelenen aktarımda güncelleme; negatif ölçüm, geçersiz örneklem, bilinmeyen donanım, yanlış kategori, tekrar kayıt ve gelecekteki tarih içeren partilerin reddi.
- Veritabanı yapılandırılmadan TR/EN sayfaların render edilmesi.
- İçeriği olmayan sayfaların `noindex` olması; canonical, sitemap ve robots üretimi.
- 404 ve İngilizce hata içeriği; POST anti-forgery zorunluluğu.
- Cookie ile dil tercihi ve harici dönüş adreslerinin reddi.
- Veri içeren detay/karşılaştırma şablonları, kaynak gösterimi, Product/Breadcrumb JSON-LD ve okunabilir karşılaştırma URL’si.
- Boş teknik özelliklerin indekslemeye açılmaması; uyumluluk servisinin gerçek değerlendirme iddiasında bulunmaması.

Test sayıları ve donanım adları yalnızca test fixture’larıdır. Uygulama veritabanına veya arayüzünün başlangıç içeriğine eklenmemiştir.

## Migration

- **InitialCreate** migration, designer ve model snapshot oluşturuldu.
- SQL Server için idempotent **InitialCreate.sql** üretildi.
- Son `has-pending-model-changes`: **model/migration farkı yok**.
- Gerçek SQL Server’a migration uygulanmadı; bağlantı bilgisi sağlanmadı. Persistence testleri yalnızca izole SQLite test veritabanında yapıldı.

## Tarayıcı

- Yerel HTTP sunucusu 200 yanıtıyla açıldı.
- Koyu/açık tema ve tema tercihinin sayfa geçişinde korunması kontrol edildi.
- Dil seçiciyle Türkçe’den İngilizce’ye geçiş doğrulandı.
- Mobil menü açılıp kapanıyor.
- 390 px mobil ve 768 px tablet viewport’larında yatay sayfa taşması bulunmadı.
- Masaüstü arayüzü görsel olarak incelendi.

## MVP sınırları

Gerçek benchmark/FPS başlangıç verisi, gerçek API bağlantısı, CSV ayrıştırıcısı, yönetim paneli, uyumluluk/PSU hesabı, darboğaz veya FPS tahmini eklenmedi. Bunlar için veri modelleri ve servis genişletme noktaları hazırdır. RAM/SSD katalogları bulunur; karşılaştırma ve detay şablonları bu aşamada CPU/GPU içindir.

Gerçek alan adı için `Site:BaseUrl` ve `AllowedHosts`, veri erişimi için `ConnectionStrings:PcBenchmark` yapılandırılmalıdır. Ayarlanmamış alan adında indeksleme kapalıdır.
