# Sprint 7 + 8 — Ön Büro: Check-in/out, Folio, Ödeme, Fatura, Room Rack

## Ne yaptık?
- **Check-in** (`POST /reservations/{id}/check-in`): onaylı rezervasyon, bugün konaklama aralığında, oda atanmış ve **Ready**, misafir kimliği tam, **gerekli depozito ödenmiş**. Rezervasyon → CheckedIn, oda → Occupied (tek SaveChanges = tek transaction).
- **Folio**: konaklama toplamı + ek harcamalar (minibar, restoran...) − ödemeler = bakiye. Harcama sadece içerideki misafire eklenir, vergi otel oranından.
- **Ödeme**: nakit / kart / havale. Bakiyeden fazla tahsilat yok. Sahte POS (`FakePaymentGateway`) referans **FAIL** ise kartı reddeder → `Failed` kaydı tutulur, 400 döner. İade sadece yönetim, iade edilebilir tutarı aşamaz, kısmi iade desteklenir.
- **Check-out**: bakiye tam 0 olmalı. Rezervasyon → CheckedOut, oda → **Dirty**, **housekeeping görevi** (öncelik yüksek) ve **fatura** (`INV-2026-000001`, SQL SEQUENCE) — hepsi tek transaction.
- **Fatura**: gece gece oda satırları + harcamalar, ara toplam/indirim/vergi/genel toplam; yazdırılabilir sayfa.
- **Ön büro ekranı + room rack**: bugün gelecekler, çıkacaklar, içeridekiler; tüm odalar renkli durumlarıyla ve içerideki misafirle.

## Hoca sorarsa
- **Check-in neden tek transaction?** Rezervasyon CheckedIn olup oda Occupied olmazsa oda başka misafire satılabilir. EF Core `SaveChanges` tüm değişiklikleri tek transaction'da yazar; biri başarısızsa hiçbiri yazılmaz.
- **Başarısız ödeme neden kaydediliyor?** Denetim izi: kim, ne zaman, hangi tutarı denedi. Bakiye hesabında sadece Completed ödemeler sayılır.
- **İade neden ayrı satır?** Orijinal tahsilat değiştirilmez (sadece RefundedAmount/durum); para hareketi her zaman yeni kayıt. Muhasebe bu şekilde ister.
- **Fatura numarası neden sequence?** Benzersiz ve artan olmalı; `MAX()+1` eşzamanlı isteklerde çakışır.
- **Kart bilgisi saklıyor musunuz?** Hayır. Sadece referans ve sağlayıcının işlem numarası (PCI-DSS).
