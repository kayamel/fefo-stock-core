# FEFO Stock Core

Son kullanma tarihi (SKT) bulunan ürünlerin stok takibini ve satış düşümlerini **FEFO (First-Expired, First-Out)** kuralına göre yöneten, eşzamanlı kasa işlemlerine dayanıklı arka uç (backend) servisidir. .NET 9, ASP.NET Core Web API, EF Core ve SQLite ile geliştirilmiştir.

## Bu Proje Nedir ve Ne İşe Yarar?

Market, eczane ve soğuk zincir dağıtımı gibi raf ömrü kritik işletmelerde aynı barkoda sahip bir ürün depoda farklı son kullanma tarihlerine sahip birden fazla parti (lot) halinde bulunur. Ürünü yalnızca toplam adet üzerinden takip eden yapılar üç temel soruna yol açar:

1. **Miadı Yaklaşan Ürünlerin Rafta Kalması:** Raf ömrü kısa olan parti dururken yeni tarihli partiden çıkış yapılması fire ve maliyet kaybı doğurur.
2. **Süresi Geçmiş Ürün Satışı:** Son kullanma tarihi dolmuş partilerin satışa açık görünmesi mevzuata aykırıdır ve tüketici sağlığını riske atar.
3. **Eşzamanlı Kasa Çakışması (Race Condition):** İki kasanın raftaki son 1 adet ürünü aynı anda satması stoğun eksiye düşmesine yol açar.

**FEFO Stock Core**, bu üç problemi domain ve veritabanı katmanında çözen çekirdek stok motorunu ve REST API uç noktalarını sunar.
## FEFO Nedir? FIFO'dan Farkı Nedir?

* **FIFO (First-In, First-Out — İlk Giren İlk Çıkar):** Ürünün depoya giriş tarihine bakar. Depoya pazartesi giren ürün, çarşamba giren üründen önce çıkar.
* **FEFO (First-Expired, First-Out — Miadı İlk Dolan İlk Çıkar):** Depoya giriş sırasına değil, doğrudan **son kullanma tarihine (SKT)** bakar. Depoya bugün giren ama SKT'si 2 gün sonra dolacak parti, geçen hafta girmiş ama SKT'si 15 gün sonra dolacak partiden önce düşülür.

Bu servis satış anında SKT'si geçmiş partileri otomatik eler (SKT günü dahil satılabilir kabul eder), geçerli partileri en yakın SKT'den başlayarak sıralar ve stok yetersizse hiçbir partide değişiklik yapmadan reddeder.

## Kurulum ve Çalıştırma

İlk çalıştırmada `fefo.db` SQLite dosyası otomatik oluşturulur ve örnek ürün/parti verileri yüklenir:

``bash
dotnet run --project src/FefoStock.Api --urls http://localhost:5080
dotnet test
`` 

## Swagger Demo Senaryosu

Uygulama ayaktayken `http://localhost:5080/swagger` adresinden aşağıdaki senaryoları deneyebilirsin:

| Barkod | Ürün | Başlangıç Partileri (SKT, Adet) |
| :--- | :--- | :--- |
| `8690000000011` | Günlük Süt 1L | -3 gün (10 adet — süresi geçmiş), +2 gün (5 adet), +7 gün (20 adet) |
| `8690000000028` | Süzme Yoğurt 500g | +5 gün (12 adet), +5 gün (8 adet), +15 gün (30 adet) |
| `8690000000035` | Ayran 1L | +30 gün (1 adet — eşzamanlı son ürün testi için) |

## Örnek Senaryo İzi

Aynı ürünün iki partisinde toplam 10 birim varken (Batch-A: SKT'si yakın, Batch-B: SKT'si uzak) aynı anda 7 birimlik iki satış isteği gelir:

| Adım | Batch-A | Batch-B | Toplam | Sonuç |
| :--- | :---: | :---: | :---: | :--- |
| Başlangıç | 6 | 4 | 10 | - |
| 1. İstek (7 birim) | 0 | 3 | 3 | Kabul edilir. FEFO sırasıyla Batch-A'dan 6, Batch-B'den 1 birim düşülür. |
| 2. İstek (7 birim, eşzamanlı) | 0 | 3 | 3 | Yetersiz stok nedeniyle `409 Conflict` ile reddedilir. Bakiyeler değişmez, negatif bakiye oluşmaz. |

## Mimari ve Eşzamanlılık

* **FefoStock.Core:** Dış bağımlılığı olmayan saf domain katmanıdır.
* **FefoStock.Api:** EF Core ve Web API katmanıdır. Parti düşümleri ve `Sale` kaydı tek transaction içinde tamamlanır; `IExceptionHandler` hataları stack trace sızdırmadan `ProblemDetails` formatında döner.
* **Concurrency:** `ProductBatch.Version` alanı EF Core `ConcurrencyToken` olarak tanımlıdır ve veritabanında `Quantity >= 0` `CHECK` kısıtı bulunur. Son 1 ürüne iki kasa aynı anda istek attığında (`Task.WhenAll`) biri `200 OK`, diğeri `DbUpdateConcurrencyException` ile `409 Conflict` alır.
