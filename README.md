# FEFO Stock Core

Son kullanma tarihi (SKT) bulunan Ã¼rÃ¼nlerin stok takibini ve satÄ±ÅŸ dÃ¼ÅŸÃ¼mlerini **FEFO (First-Expired, First-Out)** kuralÄ±na gÃ¶re yÃ¶neten, eÅŸzamanlÄ± kasa iÅŸlemlerine dayanÄ±klÄ± arka uÃ§ (backend) servisidir. .NET 9, ASP.NET Core Web API, EF Core ve SQLite ile geliÅŸtirilmiÅŸtir.

## Bu Proje Nedir ve Ne Ä°ÅŸe Yarar?

Market, eczane ve soÄŸuk zincir daÄŸÄ±tÄ±mÄ± gibi raf Ã¶mrÃ¼ kritik iÅŸletmelerde aynÄ± barkoda sahip bir Ã¼rÃ¼n depoda farklÄ± son kullanma tarihlerine sahip birden fazla parti (lot) halinde bulunur. ÃœrÃ¼nÃ¼ yalnÄ±zca toplam adet Ã¼zerinden takip eden yapÄ±lar Ã¼Ã§ temel soruna yol aÃ§ar:

1. **MiadÄ± YaklaÅŸan ÃœrÃ¼nlerin Rafta KalmasÄ±:** Raf Ã¶mrÃ¼ kÄ±sa olan parti dururken yeni tarihli partiden Ã§Ä±kÄ±ÅŸ yapÄ±lmasÄ± fire ve maliyet kaybÄ± doÄŸurur.
2. **SÃ¼resi GeÃ§miÅŸ ÃœrÃ¼n SatÄ±ÅŸÄ±:** Son kullanma tarihi dolmuÅŸ partilerin satÄ±ÅŸa aÃ§Ä±k gÃ¶rÃ¼nmesi mevzuata aykÄ±rÄ±dÄ±r ve tÃ¼ketici saÄŸlÄ±ÄŸÄ±nÄ± riske atar.
3. **EÅŸzamanlÄ± Kasa Ã‡akÄ±ÅŸmasÄ± (Race Condition):** Ä°ki kasanÄ±n raftaki son 1 adet Ã¼rÃ¼nÃ¼ aynÄ± anda satmasÄ± stoÄŸun eksiye dÃ¼ÅŸmesine yol aÃ§ar.

**FEFO Stock Core**, bu Ã¼Ã§ problemi domain ve veritabanÄ± katmanÄ±nda Ã§Ã¶zen Ã§ekirdek stok motorunu ve REST API uÃ§ noktalarÄ±nÄ± sunar.
## FEFO Nedir? FIFO'dan FarkÄ± Nedir?

* **FIFO (First-In, First-Out â€” Ä°lk Giren Ä°lk Ã‡Ä±kar):** ÃœrÃ¼nÃ¼n depoya giriÅŸ tarihine bakar. Depoya pazartesi giren Ã¼rÃ¼n, Ã§arÅŸamba giren Ã¼rÃ¼nden Ã¶nce Ã§Ä±kar.
* **FEFO (First-Expired, First-Out â€” MiadÄ± Ä°lk Dolan Ä°lk Ã‡Ä±kar):** Depoya giriÅŸ sÄ±rasÄ±na deÄŸil, doÄŸrudan **son kullanma tarihine (SKT)** bakar. Depoya bugÃ¼n giren ama SKT'si 2 gÃ¼n sonra dolacak parti, geÃ§en hafta girmiÅŸ ama SKT'si 15 gÃ¼n sonra dolacak partiden Ã¶nce dÃ¼ÅŸÃ¼lÃ¼r.

Bu servis satÄ±ÅŸ anÄ±nda SKT'si geÃ§miÅŸ partileri otomatik eler (SKT gÃ¼nÃ¼ dahil satÄ±labilir kabul eder), geÃ§erli partileri en yakÄ±n SKT'den baÅŸlayarak sÄ±ralar ve stok yetersizse hiÃ§bir partide deÄŸiÅŸiklik yapmadan reddeder.

## Kurulum ve Ã‡alÄ±ÅŸtÄ±rma

Ä°lk Ã§alÄ±ÅŸtÄ±rmada `fefo.db` SQLite dosyasÄ± otomatik oluÅŸturulur ve Ã¶rnek Ã¼rÃ¼n/parti verileri yÃ¼klenir:

``bash
dotnet run --project src/FefoStock.Api --urls http://localhost:5080
dotnet test
`` 

## Swagger Demo Senaryosu

Uygulama ayaktayken `http://localhost:5080/swagger` adresinden aÅŸaÄŸÄ±daki senaryolarÄ± deneyebilirsin:

| Barkod | ÃœrÃ¼n | BaÅŸlangÄ±Ã§ Partileri (SKT, Adet) |
| :--- | :--- | :--- |
| `8690000000011` | GÃ¼nlÃ¼k SÃ¼t 1L | -3 gÃ¼n (10 adet â€” sÃ¼resi geÃ§miÅŸ), +2 gÃ¼n (5 adet), +7 gÃ¼n (20 adet) |
| `8690000000028` | SÃ¼zme YoÄŸurt 500g | +5 gÃ¼n (12 adet), +5 gÃ¼n (8 adet), +15 gÃ¼n (30 adet) |
| `8690000000035` | Ayran 1L | +30 gÃ¼n (1 adet â€” eÅŸzamanlÄ± son Ã¼rÃ¼n testi iÃ§in) |

## Ã–rnek Senaryo Ä°zi

AynÄ± Ã¼rÃ¼nÃ¼n iki partisinde toplam 10 birim varken (Batch-A: SKT'si yakÄ±n, Batch-B: SKT'si uzak) aynÄ± anda 7 birimlik iki satÄ±ÅŸ isteÄŸi gelir:

| AdÄ±m | Batch-A | Batch-B | Toplam | SonuÃ§ |
| :--- | :---: | :---: | :---: | :--- |
| BaÅŸlangÄ±Ã§ | 6 | 4 | 10 | - |
| 1. Ä°stek (7 birim) | 0 | 3 | 3 | Kabul edilir. FEFO sÄ±rasÄ±yla Batch-A'dan 6, Batch-B'den 1 birim dÃ¼ÅŸÃ¼lÃ¼r. |
| 2. Ä°stek (7 birim, eÅŸzamanlÄ±) | 0 | 3 | 3 | Yetersiz stok nedeniyle `409 Conflict` ile reddedilir. Bakiyeler deÄŸiÅŸmez, negatif bakiye oluÅŸmaz. |

## Mimari ve EÅŸzamanlÄ±lÄ±k

* **FefoStock.Core:** DÄ±ÅŸ baÄŸÄ±mlÄ±lÄ±ÄŸÄ± olmayan saf domain katmanÄ±dÄ±r.
* **FefoStock.Api:** EF Core ve Web API katmanÄ±dÄ±r. Parti dÃ¼ÅŸÃ¼mleri ve `Sale` kaydÄ± tek transaction iÃ§inde tamamlanÄ±r; `IExceptionHandler` hatalarÄ± stack trace sÄ±zdÄ±rmadan `ProblemDetails` formatÄ±nda dÃ¶ner.
* **Concurrency:** `ProductBatch.Version` alanÄ± EF Core `ConcurrencyToken` olarak tanÄ±mlÄ±dÄ±r ve veritabanÄ±nda `Quantity >= 0` `CHECK` kÄ±sÄ±tÄ± bulunur. Son 1 Ã¼rÃ¼ne iki kasa aynÄ± anda istek attÄ±ÄŸÄ±nda (`Task.WhenAll`) biri `200 OK`, diÄŸeri `DbUpdateConcurrencyException` ile `409 Conflict` alÄ±r.
