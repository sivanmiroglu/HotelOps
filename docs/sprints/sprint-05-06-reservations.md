# Sprint 5 + 6 — Müsaitlik, Rezervasyon ve Audit Log

## Ne yaptık?
- **Müsaitlik** (`GET /api/v1/availability`): oda tipi başına `satılabilir oda − o geceki aktif rezervasyon`, konaklamadaki gecelerin **minimumu**. Her plan için toplam fiyat; uygun olmayan plan (örn. NRF min 2 gece) nedeniyle listelenir.
- **Rezervasyon**: oluştur (Pending / hemen onayla), güncelle (fiyat yeniden hesaplanır), onayla, iptal (ücret plandan), no-show, oda ata. Oda **tipine** rezerve edilir, oda sonradan atanır.
- **Durum makinesi (Domain)**: Pending→Confirmed/Cancelled, Confirmed→CheckedIn/Cancelled/NoShow, CheckedIn→CheckedOut. Geçersiz geçiş → 409.
- **Fiyat snapshot'ı**: `ReservationNights` tablosunda gece gece fiyat/indirim/vergi. Fiyat planı sonra değişse de rezervasyon tutarı değişmez.
- **Rezervasyon numarası**: SQL Server `SEQUENCE` → `RSV-2027-000001`. Asla tekrar etmez.
- **Audit log**: Oluşturma, güncelleme, onay, iptal, no-show, oda atama, oda durumu değişikliği. Asıl işlemle **aynı SaveChanges** içinde yazılır.
- **MVC**: Rezervasyon listesi, müsaitlik → seç → misafir seç/oluştur → oluştur sihirbazı, detay (aksiyon butonları), düzenleme, misafir konaklama geçmişi, Audit Log ekranı.

## Overbooking nasıl engelleniyor? (en önemli soru)
1. Transaction başlar.
2. `sp_getapplock('inventory:{otel}:{odaTipi}')` ile **isimli kilit** alınır. Aynı oda tipine gelen ikinci istek burada bekler.
3. Kilit alındıktan **sonra** müsaitlik tekrar hesaplanır, yer yoksa 409.
4. Rezervasyon yazılır, commit → kilit bırakılır.

Test: 1 odalı tipe aynı anda 6 istek → tam olarak 1 × 201, 5 × 409.

## Hoca sorarsa
- **Neden C# `lock` değil?** Uygulama birden fazla sunucuda çalışabilir; `lock` sadece tek process'i korur. Kilit veritabanında olmalı.
- **Neden Serializable isolation değil?** Çalışır ama tüm aralığı kilitler ve deadlock üretir. applock sadece ilgili oda tipini sıraya sokar, diğer tipler beklemez.
- **Çıkış günü neden çakışma değil?** Tarih aralıkları yarı açık: `[giriş, çıkış)`. 12'sinde çıkan odaya 12'sinde giriş yapılabilir.
- **İptal ücreti?** Ücretsiz iptal süresi içinde 0, sonrası plan yüzdesi, iade edilemez planda tamamı. No-show: ilk gece (NRF'de tamamı).
- **İndirimi kim yapar?** Sadece Admin/HotelManager (resepsiyon → 403).
- **RowVersion?** Rezervasyonu iki kişi aynı anda düzenlerse ikincisi 409 alır.
